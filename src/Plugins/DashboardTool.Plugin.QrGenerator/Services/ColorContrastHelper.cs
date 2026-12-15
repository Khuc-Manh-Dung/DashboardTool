using System.Globalization;

namespace DashboardTool.Plugin.QrGenerator.Services;

/// <summary>
/// Evaluates foreground/background color contrast to warn when a QR code may be hard to scan.
/// </summary>
public static class ColorContrastHelper
{
    public static bool TryParseHexColor(string? hex, out byte r, out byte g, out byte b)
    {
        r = g = b = 0;
        if (string.IsNullOrWhiteSpace(hex))
        {
            return false;
        }

        var clean = hex.Trim().TrimStart('#');
        if (clean.Length == 8)
        {
            clean = clean[2..];
        }

        if (clean.Length != 6)
        {
            return false;
        }

        return byte.TryParse(clean[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out r) &&
               byte.TryParse(clean[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out g) &&
               byte.TryParse(clean[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b);
    }

    public static double CalculateRelativeLuminance(byte r, byte g, byte b)
    {
        static double Linearize(byte channel)
        {
            var sRgb = channel / 255.0;
            return sRgb <= 0.03928
                ? sRgb / 12.92
                : Math.Pow((sRgb + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Linearize(r)) +
               (0.7152 * Linearize(g)) +
               (0.0722 * Linearize(b));
    }

    public static double CalculateContrastRatio(string foregroundHex, string backgroundHex)
    {
        if (!TryParseHexColor(foregroundHex, out var fr, out var fg, out var fb) ||
            !TryParseHexColor(backgroundHex, out var br, out var bg, out var bb))
        {
            return 21.0;
        }

        var l1 = CalculateRelativeLuminance(fr, fg, fb);
        var l2 = CalculateRelativeLuminance(br, bg, bb);

        var lighter = Math.Max(l1, l2);
        var darker = Math.Min(l1, l2);
        return (lighter + 0.05) / (darker + 0.05);
    }

    public static string? GetScanContrastWarning(string foregroundHex, string backgroundHex)
    {
        if (!TryParseHexColor(foregroundHex, out var fr, out var fg, out var fb) ||
            !TryParseHexColor(backgroundHex, out var br, out var bg, out var bb))
        {
            return "Mã màu hex không hợp lệ (ví dụ đúng: #000000).";
        }

        var fgLum = CalculateRelativeLuminance(fr, fg, fb);
        var bgLum = CalculateRelativeLuminance(br, bg, bb);
        var ratio = CalculateContrastRatio(foregroundHex, backgroundHex);

        if (ratio < 3.0)
        {
            return $"Độ tương phản quá thấp ({ratio:F1}:1). Màu mã QR quá nhạt hoặc quá gần màu nền, camera sẽ rất khó quét.";
        }

        if (fgLum > 0.45 && fgLum >= bgLum)
        {
            return "Màu mã QR sáng hơn màu nền (đảo màu). Nhiều ứng dụng quét QR có thể không nhận diện được.";
        }

        return null;
    }
}
