using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DashboardTool.Core.Helpers;
using DashboardTool.Plugin.QrGenerator.Models;
using QRCoder;

namespace DashboardTool.Plugin.QrGenerator.Services;

/// <summary>
/// Renders QR codes offline to PNG/SVG using QRCoder, with optional center logo and CSV batch export.
/// </summary>
public sealed class QrRenderService
{
    public static QRCodeGenerator.ECCLevel GetEffectiveEccLevel(QRCodeGenerator.ECCLevel requested, string? logoPath)
    {
        return !string.IsNullOrWhiteSpace(logoPath) && File.Exists(logoPath)
            ? QRCodeGenerator.ECCLevel.H
            : requested;
    }

    public byte[] RenderPngBytes(string payload, QrGenerationOptions options)
    {
        var effectiveEcc = GetEffectiveEccLevel(options.EccLevel, options.LogoPath);
        var darkRgba = ParseRgba(options.ForegroundHex, 0, 0, 0);
        var lightRgba = ParseRgba(options.BackgroundHex, 255, 255, 255);

        using var generator = new QRCodeGenerator();
        using var qrData = generator.CreateQrCode(payload, effectiveEcc, forceUtf8: true);
        using var pngCode = new PngByteQRCode(qrData);

        var rawPng = pngCode.GetGraphic(Math.Clamp(options.PixelsPerModule, 4, 40), darkRgba, lightRgba);

        if (string.IsNullOrWhiteSpace(options.LogoPath) || !File.Exists(options.LogoPath))
        {
            return rawPng;
        }

        return OverlayCenterLogoOnPng(rawPng, options.LogoPath, lightRgba);
    }

    public string RenderSvg(string payload, QrGenerationOptions options)
    {
        var effectiveEcc = GetEffectiveEccLevel(options.EccLevel, options.LogoPath);
        var darkHex = NormalizeHex(options.ForegroundHex, "#000000");
        var lightHex = NormalizeHex(options.BackgroundHex, "#FFFFFF");

        using var generator = new QRCodeGenerator();
        using var qrData = generator.CreateQrCode(payload, effectiveEcc, forceUtf8: true);
        using var svgCode = new SvgQRCode(qrData);

        var svg = svgCode.GetGraphic(
            Math.Clamp(options.PixelsPerModule, 4, 40),
            darkHex,
            lightHex);

        if (!string.IsNullOrWhiteSpace(options.LogoPath) && File.Exists(options.LogoPath))
        {
            svg = EmbedLogoInSvg(svg, options.LogoPath, lightHex);
        }

        return svg;
    }

    public BitmapSource BytesToBitmapSource(byte[] pngBytes)
    {
        using var ms = new MemoryStream(pngBytes);
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = ms;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    public async Task<IReadOnlyList<string>> GenerateBatchFromCsvAsync(
        string csvPath,
        string outputDirectory,
        QrGenerationOptions options,
        IProgress<(int Completed, int Total, string CurrentName)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(csvPath))
        {
            throw new FileNotFoundException("Không tìm thấy tệp CSV.", csvPath);
        }

        var rows = await Task.Run(() => ParseCsvRows(csvPath), cancellationToken);
        Directory.CreateDirectory(outputDirectory);

        var createdFiles = new List<string>();
        var total = rows.Count;

        for (var i = 0; i < total; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (fileName, content) = rows[i];

            var safeName = SanitizeFileName(fileName);
            var desiredPath = Path.Combine(outputDirectory, $"{safeName}.png");
            var uniquePath = FilePathHelper.GetUniqueFilePath(desiredPath);

            var pngBytes = await Task.Run(() => RenderPngBytes(content, options), cancellationToken);
            await File.WriteAllBytesAsync(uniquePath, pngBytes, cancellationToken);

            createdFiles.Add(uniquePath);
            progress?.Report((i + 1, total, safeName));
        }

        return createdFiles;
    }

    public static IReadOnlyList<(string FileName, string Content)> ParseCsvRows(string csvPath)
    {
        var lines = File.ReadAllLines(csvPath, Encoding.UTF8);
        var rows = new List<(string FileName, string Content)>();
        var index = 1;

        foreach (var rawLine in lines)
        {
            if (string.IsNullOrWhiteSpace(rawLine))
            {
                continue;
            }

            var fields = ParseCsvLine(rawLine);
            if (fields.Count == 0)
            {
                continue;
            }

            if (rows.Count == 0 && index == 1 && IsHeaderRow(fields))
            {
                continue;
            }

            if (fields.Count == 1)
            {
                var content = fields[0].Trim();
                if (!string.IsNullOrEmpty(content))
                {
                    rows.Add(($"qr_{index}", content));
                    index++;
                }
            }
            else
            {
                var name = string.IsNullOrWhiteSpace(fields[0]) ? $"qr_{index}" : fields[0].Trim();
                var content = fields[1].Trim();
                if (!string.IsNullOrEmpty(content))
                {
                    rows.Add((name, content));
                    index++;
                }
            }
        }

        return rows;
    }

    private static bool IsHeaderRow(IReadOnlyList<string> fields)
    {
        var first = fields[0].Trim().ToLowerInvariant();
        if (fields.Count == 1)
        {
            return first is "content" or "text" or "data" or "nội dung";
        }

        var second = fields[1].Trim().ToLowerInvariant();
        return first is "filename" or "file" or "name" or "tên" or "ten" &&
               second is "content" or "text" or "data" or "nội dung" or "noi dung";
    }

    private static List<string> ParseCsvLine(string line)
    {
        var result = new List<string>();
        var sb = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (ch == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    sb.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (ch == ',' && !inQuotes)
            {
                result.Add(sb.ToString());
                sb.Clear();
            }
            else
            {
                sb.Append(ch);
            }
        }

        result.Add(sb.ToString());
        return result;
    }

    private static byte[] OverlayCenterLogoOnPng(byte[] qrPngBytes, string logoPath, byte[] backgroundRgba)
    {
        var qrImage = new BitmapImage();
        using (var ms = new MemoryStream(qrPngBytes))
        {
            qrImage.BeginInit();
            qrImage.CacheOption = BitmapCacheOption.OnLoad;
            qrImage.StreamSource = ms;
            qrImage.EndInit();
            qrImage.Freeze();
        }

        var logoImage = new BitmapImage();
        logoImage.BeginInit();
        logoImage.CacheOption = BitmapCacheOption.OnLoad;
        logoImage.UriSource = new Uri(Path.GetFullPath(logoPath));
        logoImage.EndInit();
        logoImage.Freeze();

        var width = qrImage.PixelWidth;
        var height = qrImage.PixelHeight;

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawImage(qrImage, new Rect(0, 0, width, height));

            var logoBoxSize = width * 0.22;
            var padding = logoBoxSize * 0.12;
            var boxX = (width - logoBoxSize) / 2.0;
            var boxY = (height - logoBoxSize) / 2.0;

            var bgBrush = new SolidColorBrush(Color.FromArgb(
                backgroundRgba[3], backgroundRgba[0], backgroundRgba[1], backgroundRgba[2]));
            bgBrush.Freeze();

            dc.DrawRoundedRectangle(bgBrush, null, new Rect(boxX, boxY, logoBoxSize, logoBoxSize), 8, 8);
            dc.DrawImage(logoImage, new Rect(
                boxX + padding,
                boxY + padding,
                logoBoxSize - (padding * 2),
                logoBoxSize - (padding * 2)));
        }

        var renderTarget = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        renderTarget.Render(visual);
        renderTarget.Freeze();

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(renderTarget));
        using var outMs = new MemoryStream();
        encoder.Save(outMs);
        return outMs.ToArray();
    }

    private static string EmbedLogoInSvg(string svg, string logoPath, string backgroundHex)
    {
        var ext = Path.GetExtension(logoPath).ToLowerInvariant();
        var mime = ext switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".svg" => "image/svg+xml",
            _ => "image/png"
        };

        var base64 = Convert.ToBase64String(File.ReadAllBytes(logoPath));
        var closeTagIdx = svg.LastIndexOf("</svg>", StringComparison.OrdinalIgnoreCase);
        if (closeTagIdx < 0)
        {
            return svg;
        }

        var overlay =
            $"<rect x=\"39%\" y=\"39%\" width=\"22%\" height=\"22%\" rx=\"2%\" fill=\"{backgroundHex}\" />" +
            $"<image x=\"41%\" y=\"41%\" width=\"18%\" height=\"18%\" href=\"data:{mime};base64,{base64}\" preserveAspectRatio=\"xMidYMid meet\" />";

        return svg.Insert(closeTagIdx, overlay);
    }

    private static byte[] ParseRgba(string hex, byte defaultR, byte defaultG, byte defaultB)
    {
        return ColorContrastHelper.TryParseHexColor(hex, out var r, out var g, out var b)
            ? [r, g, b, 255]
            : [defaultR, defaultG, defaultB, 255];
    }

    private static string NormalizeHex(string? hex, string fallback)
    {
        return ColorContrastHelper.TryParseHexColor(hex, out var r, out var g, out var b)
            ? string.Create(CultureInfo.InvariantCulture, $"#{r:X2}{g:X2}{b:X2}")
            : fallback;
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var clean = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
        return string.IsNullOrWhiteSpace(clean) ? "qr_item" : clean;
    }
}
