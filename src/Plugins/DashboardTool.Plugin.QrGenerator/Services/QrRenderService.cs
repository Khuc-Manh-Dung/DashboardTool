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

        byte[] rawPng;
        var ppm = Math.Clamp(options.PixelsPerModule, 4, 40);
        if (options.Style == QrVisualStyle.Square)
        {
            using var pngCode = new PngByteQRCode(qrData);
            rawPng = pngCode.GetGraphic(ppm, darkRgba, lightRgba);
        }
        else
        {
            rawPng = RenderStyledPng(qrData, ppm, darkRgba, lightRgba, options.Style);
        }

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

        string svg;
        var ppm = Math.Clamp(options.PixelsPerModule, 4, 40);
        if (options.Style == QrVisualStyle.Square)
        {
            using var svgCode = new SvgQRCode(qrData);
            svg = svgCode.GetGraphic(ppm, darkHex, lightHex);
        }
        else
        {
            svg = RenderStyledSvg(qrData, ppm, darkHex, lightHex, options.Style);
        }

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

    private static byte[] RenderStyledPng(
        QRCodeData qrData,
        int ppm,
        byte[] darkRgba,
        byte[] lightRgba,
        QrVisualStyle style)
    {
        var matrix = qrData.ModuleMatrix;
        var size = matrix.Count;
        var totalPx = size * ppm;

        var bgBrush = new SolidColorBrush(Color.FromArgb(lightRgba[3], lightRgba[0], lightRgba[1], lightRgba[2]));
        bgBrush.Freeze();

        Brush fgBrush;
        if (style == QrVisualStyle.Gradient)
        {
            var grad = new LinearGradientBrush(
                Color.FromRgb(15, 76, 129),
                Color.FromRgb(107, 33, 168),
                45.0);
            grad.Freeze();
            fgBrush = grad;
        }
        else
        {
            var solid = new SolidColorBrush(Color.FromArgb(darkRgba[3], darkRgba[0], darkRgba[1], darkRgba[2]));
            solid.Freeze();
            fgBrush = solid;
        }

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(bgBrush, null, new Rect(0, 0, totalPx, totalPx));

            if (style == QrVisualStyle.HorizontalBars)
            {
                for (var r = 0; r < size; r++)
                {
                    var c = 0;
                    while (c < size)
                    {
                        if (!matrix[r][c])
                        {
                            c++;
                            continue;
                        }

                        var start = c;
                        while (c < size && matrix[r][c])
                        {
                            c++;
                        }

                        var runLen = c - start;
                        var x = start * ppm;
                        var y = r * ppm;
                        var corner = ppm * 0.42;
                        dc.DrawRoundedRectangle(fgBrush, null,
                            new Rect(x + 0.4, y + 0.4, (runLen * ppm) - 0.8, ppm - 0.8),
                            corner, corner);
                    }
                }
            }
            else
            {
                for (var r = 0; r < size; r++)
                {
                    for (var c = 0; c < size; c++)
                    {
                        if (!matrix[r][c])
                        {
                            continue;
                        }

                        var x = c * ppm;
                        var y = r * ppm;

                        switch (style)
                        {
                            case QrVisualStyle.Dots:
                                dc.DrawEllipse(fgBrush, null,
                                    new Point(x + (ppm / 2.0), y + (ppm / 2.0)),
                                    ppm * 0.44, ppm * 0.44);
                                break;

                            case QrVisualStyle.ClassicEyesDots:
                                if (IsFinderPattern(r, c, size))
                                {
                                    dc.DrawRectangle(fgBrush, null, new Rect(x, y, ppm, ppm));
                                }
                                else
                                {
                                    dc.DrawEllipse(fgBrush, null,
                                        new Point(x + (ppm / 2.0), y + (ppm / 2.0)),
                                        ppm * 0.43, ppm * 0.43);
                                }
                                break;

                            case QrVisualStyle.Diamond:
                                dc.DrawGeometry(fgBrush, null, CreateDiamondGeometry(x, y, ppm));
                                break;

                            case QrVisualStyle.Fluid:
                                DrawFluidModule(dc, fgBrush, matrix, r, c, size, ppm);
                                break;

                            case QrVisualStyle.Gradient:
                            case QrVisualStyle.Rounded:
                            default:
                                var corner = ppm * 0.32;
                                dc.DrawRoundedRectangle(fgBrush, null,
                                    new Rect(x + 0.4, y + 0.4, ppm - 0.8, ppm - 0.8),
                                    corner, corner);
                                break;
                        }
                    }
                }
            }
        }

        var rtb = new RenderTargetBitmap(totalPx, totalPx, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);
        rtb.Freeze();

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        using var ms = new MemoryStream();
        encoder.Save(ms);
        return ms.ToArray();
    }

    private static StreamGeometry CreateDiamondGeometry(double x, double y, double ppm)
    {
        var half = ppm / 2.0;
        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            ctx.BeginFigure(new Point(x + half, y), isFilled: true, isClosed: true);
            ctx.LineTo(new Point(x + ppm, y + half), isStroked: false, isSmoothJoin: false);
            ctx.LineTo(new Point(x + half, y + ppm), isStroked: false, isSmoothJoin: false);
            ctx.LineTo(new Point(x, y + half), isStroked: false, isSmoothJoin: false);
        }
        geom.Freeze();
        return geom;
    }

    private static void DrawFluidModule(
        DrawingContext dc,
        Brush brush,
        System.Collections.IList matrix,
        int r,
        int c,
        int size,
        int ppm)
    {
        bool IsOn(int rr, int cc) =>
            rr >= 0 && rr < size && cc >= 0 && cc < size &&
            ((System.Collections.BitArray)matrix[rr]!)[cc];

        var x = c * ppm;
        var y = r * ppm;
        var half = ppm / 2.0;
        var corner = ppm * 0.36;

        dc.DrawRoundedRectangle(brush, null, new Rect(x, y, ppm, ppm), corner, corner);

        if (IsOn(r - 1, c)) dc.DrawRectangle(brush, null, new Rect(x, y, ppm, half));
        if (IsOn(r + 1, c)) dc.DrawRectangle(brush, null, new Rect(x, y + half, ppm, half));
        if (IsOn(r, c - 1)) dc.DrawRectangle(brush, null, new Rect(x, y, half, ppm));
        if (IsOn(r, c + 1)) dc.DrawRectangle(brush, null, new Rect(x + half, y, half, ppm));
    }

    private static bool IsFinderPattern(int r, int c, int size)
    {
        const int quiet = 4;
        var max = size - quiet - 1;
        bool InTop = r >= quiet && r <= quiet + 6;
        bool InLeft = c >= quiet && c <= quiet + 6;
        bool InRight = c >= max - 6 && c <= max;
        bool InBottom = r >= max - 6 && r <= max;
        return (InTop && InLeft) || (InTop && InRight) || (InBottom && InLeft);
    }

    private static string RenderStyledSvg(
        QRCodeData qrData,
        int ppm,
        string darkHex,
        string lightHex,
        QrVisualStyle style)
    {
        var matrix = qrData.ModuleMatrix;
        var size = matrix.Count;
        var total = size * ppm;
        var sb = new StringBuilder();
        sb.AppendLine($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {total} {total}\" width=\"{total}\" height=\"{total}\">");

        var fillRef = darkHex;
        if (style == QrVisualStyle.Gradient)
        {
            sb.AppendLine("<defs><linearGradient id=\"qrGrad\" x1=\"0%\" y1=\"0%\" x2=\"100%\" y2=\"100%\"><stop offset=\"0%\" stop-color=\"#0F4C81\"/><stop offset=\"100%\" stop-color=\"#6B21A8\"/></linearGradient></defs>");
            fillRef = "url(#qrGrad)";
        }

        sb.AppendLine($"<rect width=\"100%\" height=\"100%\" fill=\"{lightHex}\" />");

        if (style == QrVisualStyle.HorizontalBars)
        {
            for (var r = 0; r < size; r++)
            {
                var c = 0;
                while (c < size)
                {
                    if (!matrix[r][c]) { c++; continue; }
                    var start = c;
                    while (c < size && matrix[r][c]) c++;
                    var w = (c - start) * ppm;
                    var corner = ppm * 0.42;
                    sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                        $"<rect x=\"{start * ppm}\" y=\"{r * ppm}\" width=\"{w}\" height=\"{ppm}\" rx=\"{corner:F2}\" ry=\"{corner:F2}\" fill=\"{fillRef}\" />"));
                }
            }
        }
        else
        {
            for (var r = 0; r < size; r++)
            {
                for (var c = 0; c < size; c++)
                {
                    if (!matrix[r][c]) continue;

                    var x = c * ppm;
                    var y = r * ppm;
                    var half = ppm / 2.0;

                    switch (style)
                    {
                        case QrVisualStyle.Dots:
                            sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                                $"<circle cx=\"{x + half:F2}\" cy=\"{y + half:F2}\" r=\"{ppm * 0.44:F2}\" fill=\"{fillRef}\" />"));
                            break;

                        case QrVisualStyle.ClassicEyesDots:
                            if (IsFinderPattern(r, c, size))
                            {
                                sb.AppendLine($"<rect x=\"{x}\" y=\"{y}\" width=\"{ppm}\" height=\"{ppm}\" fill=\"{fillRef}\" />");
                            }
                            else
                            {
                                sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                                    $"<circle cx=\"{x + half:F2}\" cy=\"{y + half:F2}\" r=\"{ppm * 0.43:F2}\" fill=\"{fillRef}\" />"));
                            }
                            break;

                        case QrVisualStyle.Diamond:
                            sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                                $"<polygon points=\"{x + half:F2},{y:F2} {x + ppm:F2},{y + half:F2} {x + half:F2},{y + ppm:F2} {x:F2},{y + half:F2}\" fill=\"{fillRef}\" />"));
                            break;

                        case QrVisualStyle.Fluid:
                            var fluidCorner = ppm * 0.36;
                            sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                                $"<rect x=\"{x}\" y=\"{y}\" width=\"{ppm}\" height=\"{ppm}\" rx=\"{fluidCorner:F2}\" ry=\"{fluidCorner:F2}\" fill=\"{fillRef}\" />"));
                            if (r > 0 && matrix[r - 1][c]) sb.AppendLine($"<rect x=\"{x}\" y=\"{y}\" width=\"{ppm}\" height=\"{half}\" fill=\"{fillRef}\" />");
                            if (r + 1 < size && matrix[r + 1][c]) sb.AppendLine($"<rect x=\"{x}\" y=\"{y + half}\" width=\"{ppm}\" height=\"{half}\" fill=\"{fillRef}\" />");
                            if (c > 0 && matrix[r][c - 1]) sb.AppendLine($"<rect x=\"{x}\" y=\"{y}\" width=\"{half}\" height=\"{ppm}\" fill=\"{fillRef}\" />");
                            if (c + 1 < size && matrix[r][c + 1]) sb.AppendLine($"<rect x=\"{x + half}\" y=\"{y}\" width=\"{half}\" height=\"{ppm}\" fill=\"{fillRef}\" />");
                            break;

                        default:
                            var corner = ppm * 0.32;
                            sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                                $"<rect x=\"{x}\" y=\"{y}\" width=\"{ppm}\" height=\"{ppm}\" rx=\"{corner:F2}\" ry=\"{corner:F2}\" fill=\"{fillRef}\" />"));
                            break;
                    }
                }
            }
        }

        sb.Append("</svg>");
        return sb.ToString();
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
