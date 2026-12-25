using System.IO;
using DashboardTool.Core.Helpers;
using DashboardTool.Core.Services;
using DashboardTool.Plugin.PdfTools.Interfaces;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Graphics;

namespace DashboardTool.Plugin.PdfTools.Services;

/// <summary>
/// Offline PDF-to-Word converter using PdfPig + DocumentFormat.OpenXml (no Microsoft Word required).
/// Extracts real vector table grids (both stroked lines and thin filled Word-style border rectangles)
/// with merged-cell detection, preserves original page dimensions, and reconstructs aligned text
/// and borderless multi-column signature/header blocks from word coordinates.
/// </summary>
public sealed class PdfPigPdfToWordConverter : IPdfToWordConverter
{
    private const double PtToTwips = 20.0;

    private sealed record LineSegment(double Pos, double Start, double End);

    private sealed record VectorTableGrid(
        double Left,
        double Right,
        double Bottom,
        double Top,
        IReadOnlyList<double> RowBoundsDesc, // top-to-bottom (descending PDF Y)
        IReadOnlyList<double> ColBoundsAsc,  // left-to-right (ascending PDF X)
        bool[,] HasVerticalDivider);

    private sealed record PdfCell(List<Word> Words, string Text, double Left, double Right);

    private sealed record PdfVisualRow(
        List<PdfCell> Cells,
        double CenterY,
        double TopY,
        double BottomY,
        double AvgHeight,
        bool HasLargeGap);

    public string ProviderName => AppLanguageManager.T(
        "Offline (PdfPig + OpenXml - Word not required)",
        "Offline (PdfPig + OpenXml - không cần Word)");

    public bool IsAvailable => true;
    public string UnavailableReason => string.Empty;

    public Task<string> ConvertToWordAsync(
        string pdfPath,
        string? outputDocxPath = null,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(pdfPath))
        {
            throw new FileNotFoundException("Không tìm thấy tệp PDF nguồn.", pdfPath);
        }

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

            using var pdf = PdfDocument.Open(pdfPath);
            using var wordDoc = WordprocessingDocument.Create(uniqueOutput, WordprocessingDocumentType.Document);

            var mainPart = wordDoc.AddMainDocumentPart();
            mainPart.Document = new Document();
            var body = mainPart.Document.AppendChild(new Body());

            var pageIndex = 0;
            var docWidthPt = 595.0;
            var docHeightPt = 842.0;
            var docIsLandscape = false;

            foreach (var page in pdf.GetPages())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (pageIndex == 0)
                {
                    docWidthPt = Math.Max(100.0, page.Width);
                    docHeightPt = Math.Max(100.0, page.Height);
                    docIsLandscape = docWidthPt > docHeightPt;
                }
                else
                {
                    body.AppendChild(new Paragraph(new Run(new Break { Type = BreakValues.Page })));
                }

                var marginTwips = docWidthPt < 460 ? 480 : 720; // Tighter margin on A5 forms
                var contentWidthTwips = Math.Max(2000, (int)Math.Round(page.Width * PtToTwips) - (marginTwips * 2));
                ReconstructPage(body, page, contentWidthTwips);
                pageIndex++;
            }

            var marginFinal = docWidthPt < 460 ? 480 : 720;
            body.AppendChild(new SectionProperties(
                new DocumentFormat.OpenXml.Wordprocessing.PageSize
                {
                    Width = (UInt32Value)(uint)Math.Round(docWidthPt * PtToTwips),
                    Height = (UInt32Value)(uint)Math.Round(docHeightPt * PtToTwips),
                    Orient = docIsLandscape ? PageOrientationValues.Landscape : PageOrientationValues.Portrait
                },
                new PageMargin
                {
                    Top = marginFinal,
                    Bottom = marginFinal,
                    Left = (UInt32Value)(uint)marginFinal,
                    Right = (UInt32Value)(uint)marginFinal
                }));

            mainPart.Document.Save();
            return uniqueOutput;
        }, cancellationToken);
    }

    private static void ReconstructPage(Body body, Page page, int contentWidthTwips)
    {
        var words = page.GetWords()
            .Where(w => !string.IsNullOrWhiteSpace(w.Text))
            .ToList();

        if (words.Count == 0)
        {
            body.AppendChild(new Paragraph());
            return;
        }

        var tables = DetectVectorTables(page);
        var usedWords = new HashSet<Word>();

        // Emit page bands top-to-bottom interleaved with vector tables
        var orderedTables = tables.OrderByDescending(t => t.Top).ToList();
        var bandTop = double.PositiveInfinity;

        foreach (var table in orderedTables)
        {
            var bandWords = words
                .Where(w =>
                {
                    if (usedWords.Contains(w)) return false;
                    var cy = (w.BoundingBox.Top + w.BoundingBox.Bottom) * 0.5;
                    return cy > table.Top + 1.0 && cy <= bandTop;
                })
                .ToList();

            foreach (var w in bandWords) usedWords.Add(w);
            AppendTextRegion(body, bandWords, page.Width, contentWidthTwips);

            var tableWords = words
                .Where(w =>
                {
                    if (usedWords.Contains(w)) return false;
                    var cx = (w.BoundingBox.Left + w.BoundingBox.Right) * 0.5;
                    var cy = (w.BoundingBox.Top + w.BoundingBox.Bottom) * 0.5;
                    return cx >= table.Left - 3.0 && cx <= table.Right + 3.0
                        && cy >= table.Bottom - 2.0 && cy <= table.Top + 2.0;
                })
                .ToList();

            foreach (var w in tableWords) usedWords.Add(w);
            AppendVectorTable(body, table, tableWords, contentWidthTwips);

            bandTop = table.Bottom - 2.0;
        }

        var remainingWords = words.Where(w => !usedWords.Contains(w)).ToList();
        AppendTextRegion(body, remainingWords, page.Width, contentWidthTwips);
    }

    private static List<VectorTableGrid> DetectVectorTables(Page page)
    {
        var hSegs = new List<LineSegment>();
        var vSegs = new List<LineSegment>();

        foreach (var path in page.Paths)
        {
            if (!path.IsStroked && !path.IsFilled)
            {
                continue;
            }

            foreach (var subpath in path)
            {
                var r = GetSubpathBounds(subpath);
                if (!r.HasValue)
                {
                    continue;
                }

                var rect = r.Value;
                var w = rect.Width;
                var h = rect.Height;

                // Skip full-page outer frame rectangles
                if (w > page.Width * 0.94 && h > page.Height * 0.94)
                {
                    continue;
                }

                // Horizontal thin line or thin filled rectangle
                if (w >= 25.0 && h <= 3.5)
                {
                    hSegs.Add(new LineSegment((rect.Top + rect.Bottom) * 0.5, rect.Left, rect.Right));
                }
                // Vertical thin line or thin filled rectangle
                else if (h >= 10.0 && w <= 3.5)
                {
                    vSegs.Add(new LineSegment((rect.Left + rect.Right) * 0.5, rect.Bottom, rect.Top));
                }
                // Box rectangle (e.g., shaded table header row): contribute its 4 edges
                else if (w >= 40.0 && h >= 10.0 && path.IsStroked)
                {
                    hSegs.Add(new LineSegment(rect.Top, rect.Left, rect.Right));
                    hSegs.Add(new LineSegment(rect.Bottom, rect.Left, rect.Right));
                    vSegs.Add(new LineSegment(rect.Left, rect.Bottom, rect.Top));
                    vSegs.Add(new LineSegment(rect.Right, rect.Bottom, rect.Top));
                }
            }
        }

        if (hSegs.Count < 3 || vSegs.Count < 3)
        {
            return [];
        }

        var hClusters = ClusterSegments(hSegs, posTol: 2.5, gapTol: 15.0)
            .Where(s => (s.End - s.Start) >= page.Width * 0.25)
            .OrderByDescending(s => s.Pos)
            .ToList();

        var vClusters = ClusterSegments(vSegs, posTol: 2.5, gapTol: 15.0)
            .Where(s => (s.End - s.Start) >= 12.0)
            .OrderBy(s => s.Pos)
            .ToList();

        // Keep only vertical lines that intersect at least 2 horizontal lines
        var tableV = vClusters
            .Where(v => hClusters.Count(h => v.Pos >= h.Start - 4 && v.Pos <= h.End + 4 && h.Pos >= v.Start - 4 && h.Pos <= v.End + 4) >= 2)
            .ToList();

        if (tableV.Count < 3)
        {
            return [];
        }

        var left = tableV[0].Pos;
        var right = tableV[^1].Pos;
        var vMin = tableV.Min(v => v.Start);
        var vMax = tableV.Max(v => v.End);

        var tableH = hClusters
            .Where(h => h.Pos >= vMin - 4 && h.Pos <= vMax + 4
                && (h.End - h.Start) >= (right - left) * 0.65)
            .OrderByDescending(h => h.Pos)
            .ToList();

        if (tableH.Count < 3)
        {
            return [];
        }

        var rowBoundsDesc = tableH.Select(h => h.Pos).ToList();
        var colBoundsAsc = tableV.Select(v => v.Pos).ToList();
        var rowCount = rowBoundsDesc.Count - 1;
        var colCount = colBoundsAsc.Count - 1;

        var hasVerticalDivider = new bool[rowCount, Math.Max(0, colCount - 1)];
        for (var r = 0; r < rowCount; r++)
        {
            var topY = rowBoundsDesc[r];
            var botY = rowBoundsDesc[r + 1];
            var rowH = Math.Max(1.0, topY - botY);

            for (var c = 1; c < colCount; c++)
            {
                var divX = colBoundsAsc[c];
                // Check if ANY original vertical segment covers >= 65% of this row at divX
                var covered = vSegs
                    .Where(v => Math.Abs(v.Pos - divX) <= 3.0)
                    .Sum(v => Math.Max(0.0, Math.Min(v.End, topY) - Math.Max(v.Start, botY)));

                hasVerticalDivider[r, c - 1] = (covered / rowH) >= 0.60;
            }
        }

        return
        [
            new VectorTableGrid(
                Left: colBoundsAsc[0],
                Right: colBoundsAsc[^1],
                Bottom: rowBoundsDesc[^1],
                Top: rowBoundsDesc[0],
                RowBoundsDesc: rowBoundsDesc,
                ColBoundsAsc: colBoundsAsc,
                HasVerticalDivider: hasVerticalDivider)
        ];
    }

    private static PdfRectangle? GetSubpathBounds(PdfSubpath subpath)
    {
        double minX = double.PositiveInfinity, minY = double.PositiveInfinity;
        double maxX = double.NegativeInfinity, maxY = double.NegativeInfinity;
        var found = false;

        foreach (var cmd in subpath.Commands)
        {
            var rect = cmd.GetBoundingRectangle();
            if (!rect.HasValue)
            {
                continue;
            }

            var b = rect.Value;
            if (b.Left < minX) minX = b.Left;
            if (b.Right > maxX) maxX = b.Right;
            if (b.Bottom < minY) minY = b.Bottom;
            if (b.Top > maxY) maxY = b.Top;
            found = true;
        }

        return found ? new PdfRectangle(minX, minY, maxX, maxY) : null;
    }

    private static List<LineSegment> ClusterSegments(List<LineSegment> segments, double posTol, double gapTol)
    {
        if (segments.Count == 0)
        {
            return [];
        }

        var ordered = segments.OrderBy(s => s.Pos).ToList();
        var groups = new List<List<LineSegment>>();

        foreach (var seg in ordered)
        {
            var target = groups.LastOrDefault(g => Math.Abs(seg.Pos - g[0].Pos) <= posTol);
            if (target is null)
            {
                groups.Add([seg]);
            }
            else
            {
                target.Add(seg);
            }
        }

        var result = new List<LineSegment>(groups.Count);
        foreach (var g in groups)
        {
            var avgPos = g.Average(s => s.Pos);
            var byStart = g.OrderBy(s => s.Start).ToList();
            var merged = new List<(double Start, double End)>();

            foreach (var s in byStart)
            {
                if (merged.Count == 0 || s.Start > merged[^1].End + gapTol)
                {
                    merged.Add((s.Start, s.End));
                }
                else
                {
                    merged[^1] = (merged[^1].Start, Math.Max(merged[^1].End, s.End));
                }
            }

            var best = merged.OrderByDescending(m => m.End - m.Start).First();
            result.Add(new LineSegment(avgPos, best.Start, best.End));
        }

        return result;
    }

    private static void AppendVectorTable(
        Body body,
        VectorTableGrid grid,
        List<Word> tableWords,
        int contentWidthTwips)
    {
        var gridWidthPt = Math.Max(1.0, grid.Right - grid.Left);
        var rowCount = grid.RowBoundsDesc.Count - 1;
        var colCount = grid.ColBoundsAsc.Count - 1;

        var tbl = new Table(
            new TableProperties(
                new TableWidth { Width = contentWidthTwips.ToString(), Type = TableWidthUnitValues.Dxa },
                new TableBorders(
                    new TopBorder { Val = BorderValues.Single, Size = 4, Color = "333333" },
                    new BottomBorder { Val = BorderValues.Single, Size = 4, Color = "333333" },
                    new LeftBorder { Val = BorderValues.Single, Size = 4, Color = "333333" },
                    new RightBorder { Val = BorderValues.Single, Size = 4, Color = "333333" },
                    new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4, Color = "555555" },
                    new InsideVerticalBorder { Val = BorderValues.Single, Size = 4, Color = "555555" }),
                new TableCellMarginDefault(
                    new TopMargin { Width = "45", Type = TableWidthUnitValues.Dxa },
                    new BottomMargin { Width = "45", Type = TableWidthUnitValues.Dxa },
                    new LeftMargin { Width = "75", Type = TableWidthUnitValues.Dxa },
                    new RightMargin { Width = "75", Type = TableWidthUnitValues.Dxa })));

        for (var r = 0; r < rowCount; r++)
        {
            var topY = grid.RowBoundsDesc[r];
            var botY = grid.RowBoundsDesc[r + 1];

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

            foreach (var (sCol, eCol) in spans)
            {
                var spanCount = eCol - sCol;
                var leftX = grid.ColBoundsAsc[sCol];
                var rightX = grid.ColBoundsAsc[eCol];
                var colWidthTwips = Math.Max(360, (int)Math.Round((rightX - leftX) / gridWidthPt * contentWidthTwips));

                var tcPr = new TableCellProperties(
                    new TableCellWidth { Width = colWidthTwips.ToString(), Type = TableWidthUnitValues.Dxa },
                    new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center });
                if (spanCount > 1)
                {
                    tcPr.AppendChild(new GridSpan { Val = spanCount });
                }

                var cellWords = tableWords
                    .Where(w =>
                    {
                        var cx = (w.BoundingBox.Left + w.BoundingBox.Right) * 0.5;
                        var cy = (w.BoundingBox.Top + w.BoundingBox.Bottom) * 0.5;
                        return cx >= leftX - 2.0 && cx <= rightX + 2.0 && cy >= botY - 1.5 && cy <= topY + 1.5;
                    })
                    .ToList();

                var cell = new TableCell(tcPr);
                var lines = GroupWordsIntoWordLines(cellWords);

                if (lines.Count == 0)
                {
                    cell.AppendChild(new Paragraph(new ParagraphProperties(new SpacingBetweenLines { Before = "15", After = "15" })));
                }
                else
                {
                    var firstText = string.Join(" ", lines[0].Select(w => w.Text));
                    var isNumericRight = lines.Count == 1
                        && sCol >= colCount - 2
                        && firstText.All(ch => char.IsDigit(ch) || ch is '.' or ',' or ' ' or 'đ' or 'd' or '%');

                    var justify = r == 0
                        ? JustificationValues.Center
                        : (isMergedRow && spanCount > 1
                            ? JustificationValues.Right
                            : (isNumericRight
                                ? JustificationValues.Right
                                : (sCol == 0 ? JustificationValues.Center : JustificationValues.Left)));

                    foreach (var lineWords in lines)
                    {
                        var pPr = new ParagraphProperties(
                            new Justification { Val = justify },
                            new SpacingBetweenLines { Before = "15", After = "15" });
                        var para = new Paragraph(pPr);
                        AppendStyledRuns(para, lineWords, 20, forceBold: r == 0);
                        cell.AppendChild(para);
                    }
                }

                tr.AppendChild(cell);
            }

            tbl.AppendChild(tr);
        }

        body.AppendChild(tbl);
    }

    private static List<List<Word>> GroupWordsIntoWordLines(List<Word> words)
    {
        if (words.Count == 0)
        {
            return [];
        }

        var sorted = words
            .OrderByDescending(w => (w.BoundingBox.Top + w.BoundingBox.Bottom) * 0.5)
            .ThenBy(w => w.BoundingBox.Left)
            .ToList();

        var groups = new List<List<Word>>();
        foreach (var word in sorted)
        {
            var cy = (word.BoundingBox.Top + word.BoundingBox.Bottom) * 0.5;
            var h = Math.Max(4.0, word.BoundingBox.Height);
            var target = groups.FirstOrDefault(g =>
            {
                var gcy = g.Average(w => (w.BoundingBox.Top + w.BoundingBox.Bottom) * 0.5);
                var gh = g.Average(w => Math.Max(4.0, w.BoundingBox.Height));
                return Math.Abs(cy - gcy) <= Math.Max(3.5, Math.Max(h, gh) * 0.55);
            });

            if (target is null)
            {
                groups.Add([word]);
            }
            else
            {
                target.Add(word);
            }
        }

        return groups
            .OrderByDescending(g => g.Average(w => (w.BoundingBox.Top + w.BoundingBox.Bottom) * 0.5))
            .Select(g => g.OrderBy(w => w.BoundingBox.Left).ToList())
            .Where(g => g.Count > 0)
            .ToList();
    }

    private static (bool IsBold, bool IsItalic) DetectWordStyle(Word word)
    {
        if (word.Letters.Count == 0)
        {
            return (false, false);
        }

        var fontName = word.Letters[0].FontName ?? string.Empty;
        var isBold = fontName.Contains("Bold", StringComparison.OrdinalIgnoreCase)
            || fontName.Contains("Black", StringComparison.OrdinalIgnoreCase)
            || fontName.Contains("Heavy", StringComparison.OrdinalIgnoreCase)
            || fontName.Contains("SemiBold", StringComparison.OrdinalIgnoreCase)
            || fontName.Contains("Demi", StringComparison.OrdinalIgnoreCase)
            || fontName.EndsWith("-B", StringComparison.OrdinalIgnoreCase)
            || fontName.EndsWith(",Bold", StringComparison.OrdinalIgnoreCase)
            || fontName.Contains("-BI", StringComparison.OrdinalIgnoreCase)
            || fontName.Contains("BoldItalic", StringComparison.OrdinalIgnoreCase);

        var isItalic = fontName.Contains("Italic", StringComparison.OrdinalIgnoreCase)
            || fontName.Contains("Oblique", StringComparison.OrdinalIgnoreCase)
            || fontName.EndsWith("-I", StringComparison.OrdinalIgnoreCase)
            || fontName.Contains("-BI", StringComparison.OrdinalIgnoreCase);

        return (isBold, isItalic);
    }

    private static void AppendStyledRuns(Paragraph paragraph, List<Word> words, int fontSizeHalfPt, bool forceBold = false)
    {
        if (words.Count == 0)
        {
            return;
        }

        var ordered = words.OrderBy(w => w.BoundingBox.Left).ToList();
        var (curBold, curItalic) = DetectWordStyle(ordered[0]);
        if (forceBold) curBold = true;
        var buffer = ordered[0].Text;

        void Flush()
        {
            if (string.IsNullOrEmpty(buffer)) return;
            var rPr = new RunProperties(
                new RunFonts { Ascii = "Times New Roman", HighAnsi = "Times New Roman", ComplexScript = "Times New Roman" },
                new FontSize { Val = fontSizeHalfPt.ToString() });
            if (curBold) rPr.AppendChild(new Bold());
            if (curItalic) rPr.AppendChild(new Italic());
            paragraph.AppendChild(new Run(rPr, new Text(buffer) { Space = SpaceProcessingModeValues.Preserve }));
        }

        for (var i = 1; i < ordered.Count; i++)
        {
            var (nextBold, nextItalic) = DetectWordStyle(ordered[i]);
            if (forceBold) nextBold = true;
            if (nextBold == curBold && nextItalic == curItalic)
            {
                buffer += " " + ordered[i].Text;
            }
            else
            {
                buffer += " ";
                Flush();
                curBold = nextBold;
                curItalic = nextItalic;
                buffer = ordered[i].Text;
            }
        }

        Flush();
    }

    private static void AppendTextRegion(Body body, List<Word> words, double pageWidth, int contentWidthTwips)
    {
        if (words.Count == 0)
        {
            return;
        }

        var sorted = words
            .OrderByDescending(w => (w.BoundingBox.Top + w.BoundingBox.Bottom) * 0.5)
            .ThenBy(w => w.BoundingBox.Left)
            .ToList();

        var lineGroups = new List<List<Word>>();
        foreach (var word in sorted)
        {
            var wordCenterY = (word.BoundingBox.Top + word.BoundingBox.Bottom) * 0.5;
            var wordHeight = Math.Max(4.0, word.BoundingBox.Height);

            var target = lineGroups.FirstOrDefault(line =>
            {
                var lineCenterY = line.Average(w => (w.BoundingBox.Top + w.BoundingBox.Bottom) * 0.5);
                var lineHeight = line.Average(w => Math.Max(4.0, w.BoundingBox.Height));
                var tolerance = Math.Max(3.5, Math.Max(lineHeight, wordHeight) * 0.55);
                return Math.Abs(wordCenterY - lineCenterY) <= tolerance;
            });

            if (target is null)
            {
                lineGroups.Add([word]);
            }
            else
            {
                target.Add(word);
            }
        }

        lineGroups = lineGroups
            .OrderByDescending(g => g.Average(w => (w.BoundingBox.Top + w.BoundingBox.Bottom) * 0.5))
            .ToList();

        var visualRows = new List<PdfVisualRow>(lineGroups.Count);
        foreach (var line in lineGroups)
        {
            var orderedWords = line.OrderBy(w => w.BoundingBox.Left).ToList();
            var avgHeight = orderedWords.Average(w => Math.Max(6.0, w.BoundingBox.Height));
            var columnGapThreshold = Math.Max(14.0, avgHeight * 1.45);

            var cells = new List<PdfCell>();
            var currentWords = new List<Word> { orderedWords[0] };
            var currentText = orderedWords[0].Text;
            var cellLeft = orderedWords[0].BoundingBox.Left;
            var cellRight = orderedWords[0].BoundingBox.Right;
            var hasLargeGap = false;

            for (var i = 1; i < orderedWords.Count; i++)
            {
                var prev = orderedWords[i - 1];
                var curr = orderedWords[i];
                var gap = curr.BoundingBox.Left - prev.BoundingBox.Right;

                if (gap > columnGapThreshold)
                {
                    hasLargeGap = true;
                    cells.Add(new PdfCell(currentWords, currentText.Trim(), cellLeft, cellRight));
                    currentWords = [curr];
                    currentText = curr.Text;
                    cellLeft = curr.BoundingBox.Left;
                    cellRight = curr.BoundingBox.Right;
                }
                else
                {
                    currentWords.Add(curr);
                    currentText += " " + curr.Text;
                    cellRight = Math.Max(cellRight, curr.BoundingBox.Right);
                }
            }

            cells.Add(new PdfCell(currentWords, currentText.Trim(), cellLeft, cellRight));

            var centerY = orderedWords.Average(w => (w.BoundingBox.Top + w.BoundingBox.Bottom) * 0.5);
            var topY = orderedWords.Max(w => w.BoundingBox.Top);
            var bottomY = orderedWords.Min(w => w.BoundingBox.Bottom);
            visualRows.Add(new PdfVisualRow(cells, centerY, topY, bottomY, avgHeight, hasLargeGap));
        }

        var usableMinX = words.Min(w => w.BoundingBox.Left);
        var usableMaxX = words.Max(w => w.BoundingBox.Right);
        var usableSpanX = Math.Max(pageWidth * 0.55, usableMaxX - usableMinX);

        var iRow = 0;
        double? prevRowBottomY = null;
        while (iRow < visualRows.Count)
        {
            var row = visualRows[iRow];
            if (row.HasLargeGap && row.Cells.Count >= 2)
            {
                var block = new List<PdfVisualRow> { row };
                var j = iRow + 1;
                while (j < visualRows.Count)
                {
                    var next = visualRows[j];
                    var verticalGap = block[^1].BottomY - next.TopY;
                    if (next.HasLargeGap && next.Cells.Count >= 2 && verticalGap < Math.Max(30.0, next.AvgHeight * 3.2))
                    {
                        block.Add(next);
                        j++;
                    }
                    else
                    {
                        break;
                    }
                }

                AppendBorderlessBlock(body, block, usableMinX, usableSpanX, contentWidthTwips);
                prevRowBottomY = block[^1].BottomY;
                iRow = j;
            }
            else
            {
                var text = row.Cells[0].Text;
                var fontSizeHalfPt = Math.Clamp((int)Math.Round(row.AvgHeight * 1.9), 18, 36);
                var cellWidth = row.Cells[0].Right - row.Cells[0].Left;
                var cellCenterX = (row.Cells[0].Left + row.Cells[0].Right) * 0.5;
                var pageCenterX = pageWidth * 0.5;

                var justify = JustificationValues.Left;
                if (row.Cells[0].Left > pageWidth * 0.58)
                {
                    justify = JustificationValues.Right;
                }
                else if (Math.Abs(cellCenterX - pageCenterX) < pageWidth * 0.08 && cellWidth < usableSpanX * 0.72)
                {
                    justify = JustificationValues.Center;
                }

                var beforeTwips = 20;
                if (prevRowBottomY.HasValue)
                {
                    var gapPt = prevRowBottomY.Value - row.TopY;
                    beforeTwips = gapPt > 2.0 ? Math.Clamp((int)Math.Round((gapPt - 2.0) * 14.0), 20, 420) : 10;
                }

                var pPr = new ParagraphProperties(
                    new Justification { Val = justify },
                    new SpacingBetweenLines { Before = beforeTwips.ToString(), After = "30" });
                var para = new Paragraph(pPr);
                AppendStyledRuns(para, row.Cells[0].Words, fontSizeHalfPt);
                body.AppendChild(para);
                prevRowBottomY = row.BottomY;
                iRow++;
            }
        }
    }

    private static void AppendBorderlessBlock(
        Body body,
        List<PdfVisualRow> rows,
        double usableMinX,
        double usableSpanX,
        int contentWidthTwips)
    {
        var maxCols = rows.Max(r => r.Cells.Count);
        var templateRow = rows.OrderByDescending(r => r.Cells.Count).First();
        var colCenters = templateRow.Cells.Select(c => (c.Left + c.Right) * 0.5).ToList();
        var colStarts = new List<double>(maxCols);
        for (var c = 0; c < maxCols; c++)
        {
            colStarts.Add(c == 0 ? usableMinX : (colCenters[c - 1] + colCenters[c]) * 0.5);
        }

        var colWidthTwips = new int[maxCols];
        var totalComputed = 0;
        for (var c = 0; c < maxCols; c++)
        {
            var startX = colStarts[c];
            var endX = c + 1 < maxCols ? colStarts[c + 1] : usableMinX + usableSpanX;
            var w = Math.Max(420, (int)Math.Round(Math.Max(1.0, endX - startX) / usableSpanX * contentWidthTwips));
            colWidthTwips[c] = w;
            totalComputed += w;
        }
        if (totalComputed > 0 && maxCols > 0)
        {
            colWidthTwips[^1] = Math.Max(420, colWidthTwips[^1] + (contentWidthTwips - totalComputed));
        }

        var tbl = new Table(
            new TableProperties(
                new TableWidth { Width = contentWidthTwips.ToString(), Type = TableWidthUnitValues.Dxa },
                new TableBorders(
                    new TopBorder { Val = BorderValues.None },
                    new BottomBorder { Val = BorderValues.None },
                    new LeftBorder { Val = BorderValues.None },
                    new RightBorder { Val = BorderValues.None },
                    new InsideHorizontalBorder { Val = BorderValues.None },
                    new InsideVerticalBorder { Val = BorderValues.None }),
                new TableCellMarginDefault(
                    new TopMargin { Width = "25", Type = TableWidthUnitValues.Dxa },
                    new BottomMargin { Width = "25", Type = TableWidthUnitValues.Dxa },
                    new LeftMargin { Width = "50", Type = TableWidthUnitValues.Dxa },
                    new RightMargin { Width = "50", Type = TableWidthUnitValues.Dxa })));

        foreach (var row in rows)
        {
            var tr = new TableRow();
            var fontSizeHalfPt = Math.Clamp((int)Math.Round(row.AvgHeight * 1.9), 18, 28);
            var buckets = Enumerable.Range(0, maxCols).Select(_ => new List<Word>()).ToArray();

            foreach (var cell in row.Cells)
            {
                var cellCenter = (cell.Left + cell.Right) * 0.5;
                var bestCol = 0;
                var bestDist = double.MaxValue;
                for (var c = 0; c < maxCols; c++)
                {
                    var dist = Math.Abs(cellCenter - colCenters[c]);
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        bestCol = c;
                    }
                }

                buckets[bestCol].AddRange(cell.Words);
            }

            for (var c = 0; c < maxCols; c++)
            {
                var justify = maxCols >= 4 ? JustificationValues.Center : JustificationValues.Left;
                var tcPr = new TableCellProperties(
                    new TableCellWidth { Width = colWidthTwips[c].ToString(), Type = TableWidthUnitValues.Dxa },
                    new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Top });
                var pPr = new ParagraphProperties(
                    new Justification { Val = justify },
                    new SpacingBetweenLines { Before = "10", After = "15" });
                var para = new Paragraph(pPr);
                AppendStyledRuns(para, buckets[c], fontSizeHalfPt);
                tr.AppendChild(new TableCell(tcPr, para));
            }

            tbl.AppendChild(tr);
        }

        body.AppendChild(tbl);
    }
}
