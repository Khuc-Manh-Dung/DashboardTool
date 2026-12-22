using System.Globalization;
using System.Text;
using DashboardTool.VietnameseEncoding.Internal;
using DashboardTool.VietnameseEncoding.Models;
using DashboardTool.VietnameseEncoding.Tables;

namespace DashboardTool.VietnameseEncoding;

/// <summary>
/// Converts Vietnamese text from TCVN3 (ABC), VNI Windows, Unicode NFD,
/// or UTF-8 misread as Windows-1252 into precomposed Unicode (NFC).
/// Zero UI dependencies.
/// </summary>
public sealed class VietnameseEncodingConverter
{
    private static readonly CultureInfo VietnameseCulture = CultureInfo.GetCultureInfo("vi-VN");
    private static readonly SinglePassReplacer Tcvn3Replacer = new(EncodingTables.Tcvn3ToUnicode);
    private static readonly SinglePassReplacer VniReplacer = new(EncodingTables.VniToUnicode);
    private static readonly Encoding Cp1252;
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    static VietnameseEncodingConverter()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Cp1252 = Encoding.GetEncoding(1252, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
    }

    public ConversionResult Convert(
        string input,
        VietnameseEncodingType sourceEncoding = VietnameseEncodingType.AutoDetect,
        bool convertToUpperCase = false)
    {
        if (string.IsNullOrEmpty(input))
        {
            return new ConversionResult(
                OutputText: string.Empty,
                DetectedEncoding: VietnameseEncodingType.UnicodeComposed,
                AppliedEncoding: VietnameseEncodingType.UnicodeComposed,
                Changed: false,
                LostCharCount: 0,
                WarningMessage: null);
        }

        var detected = VietnameseEncodingDetector.Detect(input);
        var applied = sourceEncoding == VietnameseEncodingType.AutoDetect ? detected : sourceEncoding;

        var converted = applied switch
        {
            VietnameseEncodingType.UnicodeComposed => input,
            VietnameseEncodingType.UnicodeDecomposed => input.Normalize(NormalizationForm.FormC),
            VietnameseEncodingType.Tcvn3 => Tcvn3Replacer.Replace(input).Normalize(NormalizationForm.FormC),
            VietnameseEncodingType.VniWindows => VniReplacer.Replace(input).Normalize(NormalizationForm.FormC),
            VietnameseEncodingType.Utf8AsWindows1252 => FixUtf8AsWindows1252(input),
            _ => input
        };

        if (convertToUpperCase)
        {
            converted = converted.ToUpper(VietnameseCulture);
        }

        var lostCharCount = CountLostChars(input);
        var warningParts = new List<string>();

        if (lostCharCount > 0)
        {
            warningParts.Add(
                $"Phát hiện {lostCharCount} ký tự bị mất ('?' hoặc '') trong văn bản nguồn. Công cụ giữ nguyên và không tự đoán.");
        }

        if (applied == VietnameseEncodingType.Tcvn3 && !convertToUpperCase)
        {
            warningParts.Add(
                "Lưu ý: Bảng mã TCVN3 (ABC) chỉ có mã riêng cho 7 chữ hoa (Ă, Â, Ê, Ô, Ơ, Ư, Đ). Nếu văn bản gốc dùng font hoa (.VnXXXH), hãy bật tùy chọn \"Chuyển thành chữ HOA\".");
        }

        var warning = warningParts.Count > 0 ? string.Join(Environment.NewLine, warningParts) : null;
        var changed = !string.Equals(input, converted, StringComparison.Ordinal);

        return new ConversionResult(
            OutputText: converted,
            DetectedEncoding: detected,
            AppliedEncoding: applied,
            Changed: changed,
            LostCharCount: lostCharCount,
            WarningMessage: warning);
    }

    public Task<ConversionResult> ConvertAsync(
        string input,
        VietnameseEncodingType sourceEncoding = VietnameseEncodingType.AutoDetect,
        bool convertToUpperCase = false,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Convert(input, sourceEncoding, convertToUpperCase);
        }, cancellationToken);
    }

    /// <summary>
    /// Decodes text where UTF-8 bytes were mistakenly interpreted as Windows-1252 (CP1252).
    /// Performs a single-pass segment conversion so mixed valid text is preserved safely.
    /// </summary>
    public static string FixUtf8AsWindows1252(string input)
    {
        return TryFixUtf8AsWindows1252(input, out var output) ? output : input;
    }

    public static bool TryFixUtf8AsWindows1252(string input, out string output)
    {
        if (string.IsNullOrEmpty(input))
        {
            output = input;
            return false;
        }

        try
        {
            var bytes = Cp1252.GetBytes(input);
            output = StrictUtf8.GetString(bytes);
            return true;
        }
        catch
        {
            // Fallback: try decoding contiguous CP1252-compatible segments so valid segments survive
            var sb = new StringBuilder(input.Length);
            var changed = false;
            var i = 0;

            while (i < input.Length)
            {
                if (!CanEncodeCp1252(input[i]))
                {
                    sb.Append(input[i]);
                    i++;
                    continue;
                }

                var start = i;
                while (i < input.Length && CanEncodeCp1252(input[i]))
                {
                    i++;
                }

                var segment = input[start..i];
                try
                {
                    var bytes = Cp1252.GetBytes(segment);
                    var decoded = StrictUtf8.GetString(bytes);
                    sb.Append(decoded);
                    if (!string.Equals(decoded, segment, StringComparison.Ordinal))
                    {
                        changed = true;
                    }
                }
                catch
                {
                    sb.Append(segment);
                }
            }

            output = changed ? sb.ToString() : input;
            return changed;
        }
    }

    private static bool CanEncodeCp1252(char ch)
    {
        try
        {
            _ = Cp1252.GetByteCount(new ReadOnlySpan<char>(in ch));
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static int CountLostChars(string input)
    {
        var count = 0;
        foreach (var ch in input)
        {
            if (ch is '?' or '\uFFFD')
            {
                count++;
            }
        }

        return count;
    }
}
