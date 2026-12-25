using System.IO;
using System.Text;
using DashboardTool.Core.Helpers;
using DashboardTool.Plugin.PdfTools.Interfaces;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using PDFtoImage;
using SkiaSharp;
using Tesseract;
using UglyToad.PdfPig;

namespace DashboardTool.Plugin.PdfTools.Services;

/// <summary>
/// Offline OCR PDF-to-Word converter for scanned/image PDFs using PDFtoImage + Tesseract (vie+eng)
/// with 400 DPI rendering, auto-deskew, stamp ink suppression, 3px-band table grid detection,
/// orphan-word recovery, and 2D layout reconstruction.
/// </summary>
public sealed class OcrPdfToWordConverter : IPdfToWordConverter
{
    private const int RenderDpi = 400;
    private const int MarginTwips = 792; // 0.55 inch
    private const int A4ShortTwips = 11906;
    private const int A4LongTwips = 16838;

    private sealed record OcrWordBox(string Text, int X1, int Y1, int X2, int Y2)
    {
        public int Height => Math.Max(1, Y2 - Y1);
        public double CenterX => (X1 + X2) * 0.5;
        public double CenterY => (Y1 + Y2) * 0.5;
    }

    private sealed record DetectedTableGrid(
        int Left,
        int Top,
        int Right,
        int Bottom,
        IReadOnlyList<int> RowBoundsY,
        IReadOnlyList<int> ColBoundsX,
        bool[,] HasVerticalDivider);

    private sealed record LayoutSegment(string Text, int X1, int X2, int Y1, int Y2, int AvgHeight);
    private sealed record LayoutRow(List<LayoutSegment> Segments, int MinY1, int MaxY2, int AvgHeight);

    public string ProviderName => "Offline OCR Tiếng Việt (Tesseract)";
    public bool IsAvailable => ResolveTessdataPath() is not null;
    public string UnavailableReason => "Không tìm thấy thư mục tessdata (vie.traineddata).";

    public static string? ResolveTessdataPath()
    {
        var pluginDir = Path.GetDirectoryName(typeof(OcrPdfToWordConverter).Assembly.Location) ?? string.Empty;
        string[] candidates =
        [
            Path.Combine(pluginDir, "tessdata"),
            Path.Combine(AppContext.BaseDirectory, "tessdata")
        ];

        foreach (var dir in candidates)
        {
            if (Directory.Exists(dir) && File.Exists(Path.Combine(dir, "vie.traineddata")))
            {
                return dir;
            }
        }

        return null;
    }

    public static bool IsScannedPdf(string pdfPath)
    {
        if (!File.Exists(pdfPath))
        {
            return false;
        }

        try
        {
            using var pdf = PdfDocument.Open(pdfPath);
            var pages = pdf.GetPages().ToList();
            if (pages.Count == 0)
            {
                return false;
            }

            long totalNonWhitespaceChars = 0;
            var hasAnyImage = false;
            var scannedImagePages = 0;

            foreach (var page in pages)
            {
                var text = page.Text ?? string.Empty;
                var pageChars = text.Count(c => !char.IsWhiteSpace(c));
                totalNonWhitespaceChars += pageChars;

                var pageArea = Math.Max(1.0, page.Width * page.Height);
                var images = page.GetImages().ToList();
                if (images.Count > 0)
                {
                    hasAnyImage = true;
                    var maxImageRatio = images.Max(img =>
                        Math.Max(0.0, img.BoundingBox.Width * img.BoundingBox.Height) / pageArea);

                    // Treat a page as scanned if a large image covers >= 35% of the page
                    // and the embedded text layer is sparse (e.g., digital signature or stamp overlay).
                    if (maxImageRatio >= 0.35 && pageChars < 400)
                    {
                        scannedImagePages++;
                    }
                }
            }

            if (scannedImagePages > 0)
            {
                return true;
            }

            var avgCharsPerPage = (double)totalNonWhitespaceChars / pages.Count;
            return avgCharsPerPage < 25 || (hasAnyImage && avgCharsPerPage < 50);
        }
        catch
        {
            return false;
        }
    }

    public Task<string> ConvertToWordAsync(
        string pdfPath,
        string? outputDocxPath = null,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(pdfPath))
        {
            throw new FileNotFoundException("Không tìm thấy tệp PDF nguồn.", pdfPath);
        }

        var tessdataPath = ResolveTessdataPath()
            ?? throw new DirectoryNotFoundException("Không tìm thấy dữ liệu OCR tiếng Việt (tessdata/vie.traineddata).");

        return Task.Run(() =>
        {
            var desiredOutput = string.IsNullOrWhiteSpace(outputDocxPath)
                ? Path.Combine(
                    Path.GetDirectoryName(pdfPath) ?? Environment.CurrentDirectory,
                    Path.GetFileNameWithoutExtension(pdfPath) + ".docx")
                : outputDocxPath;

            var uniqueOutput = FilePathHelper.GetUniqueFilePath(desiredOutput);
            var outDir = Path.GetDirectoryName(uniqueOutput);
            if (!string.IsNullOrEmpty(outDir))
            {
                Directory.CreateDirectory(outDir);
            }

            var language = File.Exists(Path.Combine(tessdataPath, "eng.traineddata")) ? "vie+eng" : "vie";
            using var engine = new TesseractEngine(tessdataPath, language, EngineMode.LstmOnly);
            engine.SetVariable("preserve_interword_spaces", "1");

            var pdfBytes = File.ReadAllBytes(pdfPath);
            using var wordDoc = WordprocessingDocument.Create(uniqueOutput, WordprocessingDocumentType.Document);
            var mainPart = wordDoc.AddMainDocumentPart();
            mainPart.Document = new Document();
            var body = mainPart.Document.AppendChild(new Body());

            var renderedPages = 0;
            var isAnyLandscape = false;

            foreach (var bitmap in Conversion.ToImages(pdfBytes, options: new RenderOptions(Dpi: RenderDpi)))
            {
                using (bitmap)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var pageWidthPx = Math.Max(1, bitmap.Width);
                    var isLandscape = bitmap.Width > bitmap.Height;
                    isAnyLandscape = isAnyLandscape || isLandscape;
                    var pageWidthTwips = isLandscape ? A4LongTwips : A4ShortTwips;

                    var (pngBytes, deskewedBitmap, tables) = PreprocessDeskewAndDetectTables(bitmap);
                    using (deskewedBitmap)
                    {
                        List<OcrWordBox> wordBoxes;
                        using (var pix = Pix.LoadFromMemory(pngBytes))
                        using (var ocrPage = engine.Process(pix, PageSegMode.Auto))
                        {
                            wordBoxes = ExtractWordBoxes(ocrPage);
                        }

                        if (wordBoxes.Count == 0 && tables.Count == 0)
                        {
                            continue;
                        }

                        if (renderedPages > 0)
                        {
                            body.AppendChild(new Paragraph(new Run(new Break { Type = BreakValues.Page })));
                        }

                        AppendPageWithTables(body, engine, deskewedBitmap, wordBoxes, tables, pageWidthPx, pageWidthTwips);
                        renderedPages++;
                    }
                }
            }

            body.AppendChild(new SectionProperties(
                new PageSize
                {
                    Width = (UInt32Value)(uint)(isAnyLandscape ? A4LongTwips : A4ShortTwips),
                    Height = (UInt32Value)(uint)(isAnyLandscape ? A4ShortTwips : A4LongTwips),
                    Orient = isAnyLandscape ? PageOrientationValues.Landscape : PageOrientationValues.Portrait
                },
                new PageMargin
                {
                    Top = MarginTwips,
                    Bottom = MarginTwips,
                    Left = MarginTwips,
                    Right = MarginTwips
                }));

            mainPart.Document.Save();
            return uniqueOutput;
        }, cancellationToken);
    }

    private static (byte[] PngBytes, SKBitmap DeskewedBitmap, List<DetectedTableGrid> Tables) PreprocessDeskewAndDetectTables(SKBitmap source)
    {
        var width = source.Width;
        var height = source.Height;

        using var cleanGray = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque);
        using (var canvas = new SKCanvas(cleanGray))
        {
            canvas.Clear(SKColors.White);
            canvas.DrawBitmap(source, 0, 0);
        }

        // Step 1: Suppress vivid red stamp ink only; preserve blue hyperlinks/text as clean grayscale
        var cleanPixels = cleanGray.GetPixelSpan();
        for (var i = 0; i < cleanPixels.Length; i += 4)
        {
            var b = cleanPixels[i];
            var g = cleanPixels[i + 1];
            var r = cleanPixels[i + 2];

            var isVividRedStamp = r > 150 && r - g > 55 && r - b > 55;
            if (isVividRedStamp)
            {
                cleanPixels[i] = 255;
                cleanPixels[i + 1] = 255;
                cleanPixels[i + 2] = 255;
                cleanPixels[i + 3] = 255;
                continue;
            }

            var lum = (byte)(0.299 * r + 0.587 * g + 0.114 * b);
            cleanPixels[i] = lum;
            cleanPixels[i + 1] = lum;
            cleanPixels[i + 2] = lum;
            cleanPixels[i + 3] = 255;
        }

        // Step 2: Estimate scan skew (-2.5°..+2.5°, 0.2° step) and deskew with sharp Mitchell resampling
        var skewAngle = EstimateSkewAngle(cleanGray);
        // NOTE: ownership of 'deskewed' is transferred to the caller (it is OCR-cropped per table cell later)
        var deskewed = Math.Abs(skewAngle) >= 0.12f
            ? RotateBitmapSharp(cleanGray, -skewAngle)
            : cleanGray.Copy();

        var pixels = deskewed.GetPixelSpan();
        var lumGrid = new byte[width * height];
        for (var p = 0; p < width * height; p++)
        {
            lumGrid[p] = pixels[p * 4];
        }

        // Step 3: 5-pixel-band line detection (catches thin gray/anti-aliased 1px table borders after rotation)
        const byte darkThreshold = 228;
        var minHLineLen = Math.Max(240, (int)(width * 0.14));
        var minVLineLen = Math.Max(140, (int)(height * 0.035));

        var hSegments = new List<(int Y, int X1, int X2)>();
        for (var y = 10; y < height - 10; y++)
        {
            var r0 = (y - 2) * width;
            var r1 = (y - 1) * width;
            var r2 = y * width;
            var r3 = (y + 1) * width;
            var r4 = (y + 2) * width;
            var runStart = -1;
            var gapCount = 0;

            for (var x = 0; x < width; x++)
            {
                var bandMin = Math.Min(lumGrid[r2 + x],
                    Math.Min(Math.Min(lumGrid[r1 + x], lumGrid[r3 + x]),
                             Math.Min(lumGrid[r0 + x], lumGrid[r4 + x])));
                if (bandMin < darkThreshold)
                {
                    if (runStart < 0)
                    {
                        runStart = x;
                    }
                    gapCount = 0;
                }
                else if (runStart >= 0)
                {
                    gapCount++;
                    if (gapCount > 10)
                    {
                        var len = (x - gapCount) - runStart;
                        if (len >= minHLineLen)
                        {
                            hSegments.Add((y, runStart, x - gapCount));
                        }
                        runStart = -1;
                        gapCount = 0;
                    }
                }
            }

            if (runStart >= 0 && (width - runStart) >= minHLineLen)
            {
                hSegments.Add((y, runStart, width - 1));
            }
        }

        var vSegments = new List<(int X, int Y1, int Y2)>();
        for (var x = 10; x < width - 10; x++)
        {
            var runStart = -1;
            var gapCount = 0;

            for (var y = 0; y < height; y++)
            {
                var rowOffset = y * width;
                var bandMin = Math.Min(lumGrid[rowOffset + x],
                    Math.Min(Math.Min(lumGrid[rowOffset + x - 1], lumGrid[rowOffset + x + 1]),
                             Math.Min(lumGrid[rowOffset + x - 2], lumGrid[rowOffset + x + 2])));
                if (bandMin < darkThreshold)
                {
                    if (runStart < 0)
                    {
                        runStart = y;
                    }
                    gapCount = 0;
                }
                else if (runStart >= 0)
                {
                    gapCount++;
                    if (gapCount > 10)
                    {
                        var len = (y - gapCount) - runStart;
                        if (len >= minVLineLen)
                        {
                            vSegments.Add((x, runStart, y - gapCount));
                        }
                        runStart = -1;
                        gapCount = 0;
                    }
                }
            }

            if (runStart >= 0 && (height - runStart) >= minVLineLen)
            {
                vSegments.Add((x, runStart, height - 1));
            }
        }

        var tables = BuildTableGrids(lumGrid, width, height, hSegments, vSegments);

        // Erase ONLY detected table grid lines inside table regions so non-table underlines/text remain untouched
        if (tables.Count > 0)
        {
            foreach (var (y, x1, x2) in hSegments)
            {
                for (var dy = -3; dy <= 3; dy++)
                {
                    var py = y + dy;
                    if (py < 0 || py >= height)
                    {
                        continue;
                    }
                    var rowOffset = py * width;
                    for (var x = Math.Max(0, x1 - 2); x <= Math.Min(width - 1, x2 + 2); x++)
                    {
                        var idx = (rowOffset + x) * 4;
                        pixels[idx] = 255;
                        pixels[idx + 1] = 255;
                        pixels[idx + 2] = 255;
                    }
                }
            }

            foreach (var (x, y1, y2) in vSegments)
            {
                for (var dx = -3; dx <= 3; dx++)
                {
                    var px = x + dx;
                    if (px < 0 || px >= width)
                    {
                        continue;
                    }
                    for (var y = Math.Max(0, y1 - 2); y <= Math.Min(height - 1, y2 + 2); y++)
                    {
                        var idx = (y * width + px) * 4;
                        pixels[idx] = 255;
                        pixels[idx + 1] = 255;
                        pixels[idx + 2] = 255;
                    }
                }
            }
        }

        using var image = SKImage.FromBitmap(deskewed);
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        return (encoded.ToArray(), deskewed, tables);
    }

    private static float EstimateSkewAngle(SKBitmap grayBitmap)
    {
        // Full-resolution projection-profile search. Down-sampling blurs 3-4px table borders/ink out of the
        // threshold (previous bug: real skew -0.85° was estimated as -0.1° and deskew was skipped).
        var width = grayBitmap.Width;
        var height = grayBitmap.Height;
        var span = grayBitmap.GetPixelSpan();

        var xs = new List<int>(262144);
        var ys = new List<int>(262144);
        for (var y = 0; y < height; y++)
        {
            var rowOffset = y * width;
            for (var x = 0; x < width; x += 2)
            {
                if (span[(rowOffset + x) * 4] < 170)
                {
                    xs.Add(x);
                    ys.Add(y);
                }
            }
        }

        if (xs.Count < 400)
        {
            return 0f;
        }

        var cx = width * 0.5;
        var cy = height * 0.5;
        var rowBins = new int[height];

        double ScoreAt(float angle)
        {
            Array.Clear(rowBins);
            var rad = -angle * Math.PI / 180.0;
            var sin = Math.Sin(rad);
            var cos = Math.Cos(rad);
            for (var i = 0; i < xs.Count; i++)
            {
                var ry = (int)Math.Round((xs[i] - cx) * sin + (ys[i] - cy) * cos + cy);
                if ((uint)ry < (uint)height)
                {
                    rowBins[ry]++;
                }
            }

            double score = 0;
            for (var r = 0; r < height; r++)
            {
                var v = rowBins[r];
                score += (double)v * v;
            }
            return score;
        }

        var bestAngle = 0f;
        var bestScore = double.MinValue;
        for (var angle = -3.0f; angle <= 3.001f; angle += 0.1f)
        {
            var score = ScoreAt(angle);
            if (score > bestScore)
            {
                bestScore = score;
                bestAngle = angle;
            }
        }

        // Fine pass around the coarse optimum
        var coarse = bestAngle;
        for (var angle = coarse - 0.1f; angle <= coarse + 0.1001f; angle += 0.02f)
        {
            var score = ScoreAt(angle);
            if (score > bestScore)
            {
                bestScore = score;
                bestAngle = angle;
            }
        }

        return bestAngle;
    }
    private static SKBitmap RotateBitmapSharp(SKBitmap source, float degrees)
    {
        var rotated = new SKBitmap(source.Width, source.Height, SKColorType.Bgra8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(rotated);
        canvas.Clear(SKColors.White);
        canvas.Translate(source.Width * 0.5f, source.Height * 0.5f);
        canvas.RotateDegrees(degrees);
        canvas.Translate(-source.Width * 0.5f, -source.Height * 0.5f);
        using var image = SKImage.FromBitmap(source);
        using var paint = new SKPaint { IsAntialias = true };
        canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKCubicResampler.Mitchell), paint);
        return rotated;
    }

    private static List<DetectedTableGrid> BuildTableGrids(
        byte[] lumGrid,
        int width,
        int height,
        List<(int Y, int X1, int X2)> hSegments,
        List<(int X, int Y1, int Y2)> vSegments)
    {
        if (hSegments.Count == 0 || vSegments.Count == 0)
        {
            return [];
        }

        // Collapse adjacent 3px-band detections and stitch colinear fragments (handles slight residual skew or faint scan gaps)
        var hLines = ClusterNumbers(hSegments.Select(h => h.Y).ToList(), tolerance: 18)
            .Select(y =>
            {
                var matching = hSegments.Where(h => Math.Abs(h.Y - y) <= 18).OrderBy(h => h.X1).ToList();
                var merged = new List<(int X1, int X2)>();
                foreach (var m in matching)
                {
                    if (merged.Count == 0 || m.X1 > merged[^1].X2 + 60)
                    {
                        merged.Add((m.X1, m.X2));
                    }
                    else
                    {
                        merged[^1] = (merged[^1].X1, Math.Max(merged[^1].X2, m.X2));
                    }
                }
                var best = merged.OrderByDescending(m => m.X2 - m.X1).First();
                return (Y: y, best.X1, best.X2);
            })
            .ToList();

        var vLines = ClusterNumbers(vSegments.Select(v => v.X).ToList(), tolerance: 18)
            .Select(x =>
            {
                var matching = vSegments.Where(v => Math.Abs(v.X - x) <= 18).OrderBy(v => v.Y1).ToList();
                var merged = new List<(int Y1, int Y2)>();
                foreach (var m in matching)
                {
                    if (merged.Count == 0 || m.Y1 > merged[^1].Y2 + 60)
                    {
                        merged.Add((m.Y1, m.Y2));
                    }
                    else
                    {
                        merged[^1] = (merged[^1].Y1, Math.Max(merged[^1].Y2, m.Y2));
                    }
                }
                var best = merged.OrderByDescending(m => m.Y2 - m.Y1).First();
                return (X: x, best.Y1, best.Y2);
            })
            .ToList();

        // Keep ONLY lines that intersect at least 2 perpendicular lines (ignores standalone underlines)
        var tableVLines = vLines
            .Where(v => hLines.Count(h => v.X >= h.X1 - 24 && v.X <= h.X2 + 24 && h.Y >= v.Y1 - 24 && h.Y <= v.Y2 + 24) >= 2)
            .ToList();

        if (tableVLines.Count < 3)
        {
            return [];
        }

        var left = tableVLines[0].X;
        var right = tableVLines[^1].X;
        var top = tableVLines.Min(v => v.Y1);
        var bottom = tableVLines.Max(v => v.Y2);

        var tableHLines = hLines
            .Where(h => h.Y >= top - 30 && h.Y <= bottom + 30 &&
                        (h.X2 - h.X1) >= (right - left) * 0.65 &&
                        tableVLines.Count(v => v.X >= h.X1 - 30 && v.X <= h.X2 + 30 && h.Y >= v.Y1 - 30 && h.Y <= v.Y2 + 30) >= 2)
            .ToList();

        if (tableHLines.Count < 3)
        {
            return [];
        }

        var rowBounds = tableHLines.Select(h => h.Y).OrderBy(y => y).ToList();
        var colBounds = tableVLines.Select(v => v.X).OrderBy(x => x).ToList();

        // Compute per-row vertical divider presence from the original pre-erasure lumGrid
        var rowCount = rowBounds.Count - 1;
        var colCount = colBounds.Count - 1;
        var hasVerticalDivider = new bool[rowCount, Math.Max(0, colCount - 1)];
        for (var r = 0; r < rowCount; r++)
        {
            for (var c = 1; c < colCount; c++)
            {
                hasVerticalDivider[r, c - 1] = HasVerticalDividerInLumGrid(
                    lumGrid, width, height, colBounds[c], rowBounds[r], rowBounds[r + 1]);
            }
        }

        return [new DetectedTableGrid(colBounds[0], rowBounds[0], colBounds[^1], rowBounds[^1], rowBounds, colBounds, hasVerticalDivider)];
    }

    private static List<int> ClusterNumbers(List<int> values, int tolerance)
    {
        if (values.Count == 0)
        {
            return [];
        }

        values.Sort();
        var clusters = new List<int>();
        var sum = values[0];
        var count = 1;
        var anchor = values[0];

        for (var i = 1; i < values.Count; i++)
        {
            if (values[i] - anchor <= tolerance)
            {
                sum += values[i];
                count++;
                anchor = values[i];
            }
            else
            {
                clusters.Add((int)Math.Round((double)sum / count));
                sum = values[i];
                count = 1;
                anchor = values[i];
            }
        }

        clusters.Add((int)Math.Round((double)sum / count));
        return clusters;
    }

    private static List<OcrWordBox> ExtractWordBoxes(Page ocrPage)
    {
        var words = new List<OcrWordBox>();
        using var iter = ocrPage.GetIterator();
        iter.Begin();

        do
        {
            var rawText = iter.GetText(PageIteratorLevel.Word);
            if (string.IsNullOrWhiteSpace(rawText))
            {
                continue;
            }

            var text = rawText.Trim();
            if (text is "|" or "¦" or "__" or "___" or "||")
            {
                continue;
            }

            if (!iter.TryGetBoundingBox(PageIteratorLevel.Word, out var rect))
            {
                continue;
            }

            words.Add(new OcrWordBox(text, rect.X1, rect.Y1, rect.X2, rect.Y2));
        }
        while (iter.Next(PageIteratorLevel.Word));

        return words;
    }

    private static void AppendPageWithTables(
        Body body,
        TesseractEngine engine,
        SKBitmap deskewedBitmap,
        List<OcrWordBox> wordBoxes,
        List<DetectedTableGrid> tables,
        int pageWidthPx,
        int pageWidthTwips)
    {
        if (tables.Count == 0)
        {
            var rows = BuildLayoutRows(wordBoxes, pageWidthPx);
            AppendRowsToDocument(body, rows, pageWidthPx, pageWidthTwips);
            return;
        }

        var table = tables[0];
        var aboveWords = new List<OcrWordBox>();
        var belowWords = new List<OcrWordBox>();

        foreach (var w in wordBoxes)
        {
            if (w.CenterY < table.Top - 8)
            {
                aboveWords.Add(w);
            }
            else if (w.CenterY > table.Bottom + 8)
            {
                belowWords.Add(w);
            }
        }

        var minContentX = wordBoxes.Count > 0 ? wordBoxes.Min(w => w.X1) : table.Left;
        var maxContentX = wordBoxes.Count > 0 ? wordBoxes.Max(w => w.X2) : table.Right;
        var detectedContentWidthPx = Math.Max(pageWidthPx * 0.65, maxContentX - minContentX);

        var aboveRows = BuildLayoutRows(aboveWords, pageWidthPx);
        if (aboveRows.Count > 0)
        {
            AppendRowsToDocument(body, aboveRows, pageWidthPx, pageWidthTwips, minContentX, maxContentX, detectedContentWidthPx);
        }

        AppendDetectedWordTable(body, engine, deskewedBitmap, table, pageWidthTwips);

        var belowRows = BuildLayoutRows(belowWords, pageWidthPx);
        if (belowRows.Count > 0)
        {
            AppendRowsToDocument(body, belowRows, pageWidthPx, pageWidthTwips, minContentX, maxContentX, detectedContentWidthPx);
        }
    }

    private static void AppendDetectedWordTable(
        Body body,
        TesseractEngine engine,
        SKBitmap deskewedBitmap,
        DetectedTableGrid grid,
        int pageWidthTwips)
    {
        var contentWidthTwips = pageWidthTwips - (MarginTwips * 2);
        var gridWidthPx = Math.Max(1.0, grid.Right - grid.Left);

        var tbl = new Table(
            new TableProperties(
                new TableWidth { Width = contentWidthTwips.ToString(), Type = TableWidthUnitValues.Dxa },
                new TableBorders(
                    new TopBorder { Val = BorderValues.Single, Size = 4 },
                    new BottomBorder { Val = BorderValues.Single, Size = 4 },
                    new LeftBorder { Val = BorderValues.Single, Size = 4 },
                    new RightBorder { Val = BorderValues.Single, Size = 4 },
                    new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4 },
                    new InsideVerticalBorder { Val = BorderValues.Single, Size = 4 }),
                new TableCellMarginDefault(
                    new TopMargin { Width = "55", Type = TableWidthUnitValues.Dxa },
                    new BottomMargin { Width = "55", Type = TableWidthUnitValues.Dxa },
                    new LeftMargin { Width = "85", Type = TableWidthUnitValues.Dxa },
                    new RightMargin { Width = "85", Type = TableWidthUnitValues.Dxa })));

        var rowCount = grid.RowBoundsY.Count - 1;
        var colCount = grid.ColBoundsX.Count - 1;

        for (var r = 0; r < rowCount; r++)
        {
            var y1 = grid.RowBoundsY[r];
            var y2 = grid.RowBoundsY[r + 1];

            // Build horizontal cell spans for this row from the precomputed pre-erasure divider map
            var spans = new List<(int StartCol, int EndCol)>();
            var spanStart = 0;
            for (var c = 1; c < colCount; c++)
            {
                if (grid.HasVerticalDivider[r, c - 1])
                {
                    spans.Add((spanStart, c));
                    spanStart = c;
                }
            }
            spans.Add((spanStart, colCount));

            var isMergedRow = spans.Count < colCount;
            var tr = new TableRow();

            foreach (var (startCol, endCol) in spans)
            {
                var spanCount = endCol - startCol;
                var x1 = grid.ColBoundsX[startCol];
                var x2 = grid.ColBoundsX[endCol];
                var colWidthTwips = Math.Max(360, (int)Math.Round((x2 - x1) / gridWidthPx * contentWidthTwips));

                var tcPr = new TableCellProperties(
                    new TableCellWidth { Width = colWidthTwips.ToString(), Type = TableWidthUnitValues.Dxa },
                    new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center });
                if (spanCount > 1)
                {
                    tcPr.AppendChild(new GridSpan { Val = spanCount });
                }

                var cell = new TableCell(tcPr);
                // Safe inset (12px) prevents table border ink from leaking into OCR as '|', ']', or 's'
                var inset = Math.Min(12, Math.Max(4, Math.Min(x2 - x1, y2 - y1) / 8));
                var lines = OcrCroppedRegion(engine, deskewedBitmap, x1 + inset, y1 + inset, x2 - inset, y2 - inset);
                if (lines.Count == 0)
                {
                    cell.AppendChild(new Paragraph(new ParagraphProperties(new SpacingBetweenLines { Before = "20", After = "20" })));
                }
                else
                {
                    var justify = isMergedRow && spanCount > 1
                        ? JustificationValues.Right
                        : (r == 0 || startCol == 0 || endCol >= colCount - 2
                            ? JustificationValues.Center
                            : JustificationValues.Left);

                    foreach (var line in lines)
                    {
                        var pPr = new ParagraphProperties(
                            new Justification { Val = justify },
                            new SpacingBetweenLines { Before = "20", After = "20" });
                        var rPr = new RunProperties(
                            new RunFonts { Ascii = "Times New Roman", HighAnsi = "Times New Roman", ComplexScript = "Times New Roman" },
                            new FontSize { Val = "20" });
                        if (r == 0 || isMergedRow)
                        {
                            rPr.AppendChild(new Bold());
                        }

                        cell.AppendChild(new Paragraph(
                            pPr,
                            new Run(rPr, new Text(line) { Space = SpaceProcessingModeValues.Preserve })));
                    }
                }

                tr.AppendChild(cell);
            }

            tbl.AppendChild(tr);
        }

        body.AppendChild(tbl);
    }

    private static bool HasVerticalDividerInLumGrid(
        byte[] lumGrid,
        int width,
        int height,
        int divX,
        int rowTopY,
        int rowBottomY)
    {
        var yStart = Math.Clamp(rowTopY + 14, 0, height - 1);
        var yEnd = Math.Clamp(rowBottomY - 14, yStart, height - 1);
        var spanY = yEnd - yStart + 1;
        if (spanY < 10)
        {
            return true;
        }

        var xStart = Math.Clamp(divX - 10, 0, width - 1);
        var xEnd = Math.Clamp(divX + 10, xStart, width - 1);
        var hitRows = 0;

        for (var y = yStart; y <= yEnd; y++)
        {
            var rowOffset = y * width;
            for (var x = xStart; x <= xEnd; x++)
            {
                if (lumGrid[rowOffset + x] < 228)
                {
                    hitRows++;
                    break;
                }
            }
        }

        return (double)hitRows / spanY >= 0.65;
    }

    private static List<string> OcrCroppedRegion(TesseractEngine engine, SKBitmap source, int x1, int y1, int x2, int y2)
    {
        var left = Math.Clamp(x1, 0, source.Width - 1);
        var top = Math.Clamp(y1, 0, source.Height - 1);
        var right = Math.Clamp(x2, left + 1, source.Width);
        var bottom = Math.Clamp(y2, top + 1, source.Height);
        var w = right - left;
        var h = bottom - top;
        if (w < 8 || h < 8)
        {
            return [];
        }

        // Add 16px white padding around cropped cell so Tesseract never clips edge characters
        const int pad = 16;
        using var padded = new SKBitmap(w + pad * 2, h + pad * 2, SKColorType.Bgra8888, SKAlphaType.Opaque);
        using (var canvas = new SKCanvas(padded))
        {
            canvas.Clear(SKColors.White);
            canvas.DrawBitmap(source, new SKRect(left, top, right, bottom), new SKRect(pad, pad, pad + w, pad + h));
        }

        using var image = SKImage.FromBitmap(padded);
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        using var pix = Pix.LoadFromMemory(encoded.ToArray());
        using var page = engine.Process(pix, PageSegMode.SingleBlock);

        var text = page.GetText() ?? string.Empty;
        return text
            .Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrEmpty(l))
            .ToList();
    }

    private static List<LayoutRow> BuildLayoutRows(List<OcrWordBox> words, int pageWidthPx)
    {
        if (words.Count == 0)
        {
            return [];
        }

        var minContentX = words.Min(w => w.X1);
        var maxContentX = words.Max(w => w.X2);
        var contentSpanX = Math.Max(pageWidthPx * 0.6, maxContentX - minContentX);

        var sortedByY = words.OrderBy(w => w.CenterY).ThenBy(w => w.X1).ToList();
        var wordLines = new List<List<OcrWordBox>>();

        foreach (var word in sortedByY)
        {
            var targetLine = wordLines.LastOrDefault(line =>
            {
                var lineCenterY = line.Average(w => w.CenterY);
                var lineHeight = line.Average(w => w.Height);
                var tolerance = Math.Max(16.0, Math.Max(lineHeight, word.Height) * 0.65);
                return Math.Abs(word.CenterY - lineCenterY) <= tolerance;
            });

            if (targetLine is null)
            {
                wordLines.Add([word]);
            }
            else
            {
                targetLine.Add(word);
            }
        }

        // Recover orphan right-margin trailing words (from justified lines with slight residual baseline drop)
        for (var i = 1; i < wordLines.Count; i++)
        {
            var curr = wordLines[i];
            if (curr.Count <= 2)
            {
                var currMinX = curr.Min(w => w.X1);
                var currMaxX = curr.Max(w => w.X2);
                var currWidth = currMaxX - currMinX;
                var prev = wordLines[i - 1];
                var prevMaxX = prev.Max(w => w.X2);
                var prevCenterY = prev.Average(w => w.CenterY);
                var currCenterY = curr.Average(w => w.CenterY);
                var avgH = prev.Average(w => w.Height);

                if (currMinX > minContentX + contentSpanX * 0.65
                    && currWidth < contentSpanX * 0.22
                    && prevMaxX > minContentX + contentSpanX * 0.45
                    && currMinX >= prevMaxX - 15
                    && (currCenterY - prevCenterY) <= avgH * 1.15)
                {
                    prev.AddRange(curr);
                    wordLines.RemoveAt(i);
                    i--;
                }
            }
        }

        var rows = new List<LayoutRow>();
        foreach (var lineWords in wordLines)
        {
            lineWords.Sort((a, b) => a.X1.CompareTo(b.X1));
            var avgHeight = (int)Math.Max(20, lineWords.Average(w => w.Height));
            var tabGapThreshold = Math.Max(95, (int)(avgHeight * 2.6));

            var segments = new List<LayoutSegment>();
            var segText = new StringBuilder();
            var segX1 = lineWords[0].X1;
            var segX2 = lineWords[0].X2;
            var segY1 = lineWords[0].Y1;
            var segY2 = lineWords[0].Y2;

            for (var i = 0; i < lineWords.Count; i++)
            {
                var w = lineWords[i];
                if (i == 0)
                {
                    segText.Append(w.Text);
                    continue;
                }

                var prev = lineWords[i - 1];
                var gap = w.X1 - prev.X2;

                if (gap > tabGapThreshold)
                {
                    segments.Add(new LayoutSegment(segText.ToString(), segX1, segX2, segY1, segY2, avgHeight));
                    segText.Clear();
                    segText.Append(w.Text);
                    segX1 = w.X1;
                    segX2 = w.X2;
                    segY1 = w.Y1;
                    segY2 = w.Y2;
                }
                else
                {
                    segText.Append(' ').Append(w.Text);
                    segX2 = Math.Max(segX2, w.X2);
                    segY1 = Math.Min(segY1, w.Y1);
                    segY2 = Math.Max(segY2, w.Y2);
                }
            }

            if (segText.Length > 0)
            {
                segments.Add(new LayoutSegment(segText.ToString(), segX1, segX2, segY1, segY2, avgHeight));
            }

            if (segments.Count > 0)
            {
                rows.Add(new LayoutRow(
                    segments,
                    segments.Min(s => s.Y1),
                    segments.Max(s => s.Y2),
                    avgHeight));
            }
        }

        return rows;
    }

    private static void AppendRowsToDocument(
        Body body,
        List<LayoutRow> rows,
        int pageWidthPx,
        int pageWidthTwips,
        int? overrideMinX = null,
        int? overrideMaxX = null,
        double? overrideContentWidthPx = null)
    {
        if (rows.Count == 0)
        {
            return;
        }

        var contentWidthTwips = pageWidthTwips - (MarginTwips * 2);
        var minContentX = overrideMinX ?? rows.Min(r => r.Segments[0].X1);
        var maxContentX = overrideMaxX ?? rows.Max(r => r.Segments[^1].X2);
        var detectedContentWidthPx = overrideContentWidthPx ?? Math.Max(pageWidthPx * 0.65, maxContentX - minContentX);

        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var gapTwips = 36;
            if (i > 0)
            {
                var pixelGap = Math.Max(0, row.MinY1 - rows[i - 1].MaxY2);
                var extraPixels = Math.Max(0, pixelGap - (int)(row.AvgHeight * 0.35));
                gapTwips = Math.Clamp((int)(extraPixels * 1440.0 / RenderDpi), 24, 300);
            }

            var pPr = new ParagraphProperties(
                new SpacingBetweenLines
                {
                    Before = gapTwips.ToString(),
                    After = "16",
                    Line = "235",
                    LineRule = LineSpacingRuleValues.Auto
                });

            var isSingleSegment = row.Segments.Count == 1;
            var firstSeg = row.Segments[0];
            var rowCenterX = (firstSeg.X1 + firstSeg.X2) * 0.5;
            var pageCenterX = pageWidthPx * 0.5;

            var isCentered = isSingleSegment
                && Math.Abs(rowCenterX - pageCenterX) <= pageWidthPx * 0.08
                && firstSeg.X1 > minContentX + pageWidthPx * 0.10
                && firstSeg.X2 < maxContentX - pageWidthPx * 0.10;

            if (isCentered)
            {
                pPr.AppendChild(new Justification { Val = JustificationValues.Center });
            }
            else
            {
                var indentPx = Math.Max(0, firstSeg.X1 - minContentX);
                if (indentPx > 50)
                {
                    var indentTwips = Math.Clamp((int)(indentPx / detectedContentWidthPx * contentWidthTwips), 0, contentWidthTwips - 1440);
                    pPr.AppendChild(new Indentation { Left = indentTwips.ToString() });
                }

                if (row.Segments.Count > 1)
                {
                    var tabs = new Tabs();
                    for (var s = 1; s < row.Segments.Count; s++)
                    {
                        var relX = Math.Max(0, row.Segments[s].X1 - minContentX);
                        var tabPosTwips = Math.Clamp((int)(relX / detectedContentWidthPx * contentWidthTwips), 360, contentWidthTwips - 360);
                        tabs.AppendChild(new TabStop { Val = TabStopValues.Left, Position = tabPosTwips });
                    }
                    pPr.AppendChild(tabs);
                }
            }

            var paragraph = new Paragraph(pPr);
            var isSectionHeader = isSingleSegment
                && firstSeg.Text.Length <= 55
                && (firstSeg.Text.EndsWith(':') || firstSeg.Text == firstSeg.Text.ToUpperInvariant());

            for (var s = 0; s < row.Segments.Count; s++)
            {
                if (s > 0)
                {
                    paragraph.AppendChild(new Run(new TabChar()));
                }

                var rPr = new RunProperties(
                    new RunFonts { Ascii = "Times New Roman", HighAnsi = "Times New Roman", ComplexScript = "Times New Roman" },
                    new FontSize { Val = "21" });

                if ((isCentered && firstSeg.Text == firstSeg.Text.ToUpperInvariant()) || isSectionHeader)
                {
                    rPr.AppendChild(new Bold());
                }

                paragraph.AppendChild(new Run(
                    rPr,
                    new Text(row.Segments[s].Text) { Space = SpaceProcessingModeValues.Preserve }));
            }

            body.AppendChild(paragraph);
        }
    }
}
