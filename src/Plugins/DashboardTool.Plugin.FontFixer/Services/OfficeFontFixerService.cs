using System.IO;
using System.Runtime.InteropServices;
using DashboardTool.Core.Helpers;
using DashboardTool.VietnameseEncoding;
using DashboardTool.VietnameseEncoding.Models;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using S = DocumentFormat.OpenXml.Spreadsheet;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace DashboardTool.Plugin.FontFixer.Services;

public sealed record OfficeFixResult(
    string OutputPath,
    int ChangedItemCount,
    int UpdatedFontCount,
    int LostCharCount,
    string? WarningMessage);

/// <summary>
/// Converts legacy Vietnamese text inside .docx (Word) and .xlsx (Excel) files to Unicode NFC
/// using DocumentFormat.OpenXml without requiring Microsoft Office and without overwriting the source file.
/// </summary>
public sealed class OfficeFontFixerService
{
    private readonly VietnameseEncodingConverter _converter = new();

    public Task<OfficeFixResult> ConvertFileAsync(
        string inputPath,
        VietnameseEncodingType sourceEncoding,
        bool convertToUpperCase,
        string? outputPath = null,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(inputPath))
        {
            throw new FileNotFoundException("Không tìm thấy tệp nguồn.", inputPath);
        }

        var ext = Path.GetExtension(inputPath).ToLowerInvariant();
        if (ext is not (".docx" or ".xlsx" or ".doc" or ".xls"))
        {
            throw new NotSupportedException("Chỉ hỗ trợ tệp Word (.docx, .doc) và Excel (.xlsx, .xls).");
        }

        return RunOnStaThreadAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            var desiredOutput = string.IsNullOrWhiteSpace(outputPath)
                ? BuildDefaultOutputPath(inputPath)
                : outputPath;

            var uniqueOutput = FilePathHelper.GetUniqueFilePath(desiredOutput);
            var outDir = Path.GetDirectoryName(uniqueOutput);
            if (!string.IsNullOrEmpty(outDir))
            {
                Directory.CreateDirectory(outDir);
            }

            if (ext == ".doc")
            {
                ConvertDocToDocxViaWordCom(inputPath, uniqueOutput);
                return ConvertDocx(uniqueOutput, sourceEncoding, convertToUpperCase, cancellationToken);
            }

            if (ext == ".xls")
            {
                ConvertXlsToXlsxViaExcelCom(inputPath, uniqueOutput);
                return ConvertXlsx(uniqueOutput, sourceEncoding, convertToUpperCase, cancellationToken);
            }

            File.Copy(inputPath, uniqueOutput, overwrite: false);

            return ext == ".docx"
                ? ConvertDocx(uniqueOutput, sourceEncoding, convertToUpperCase, cancellationToken)
                : ConvertXlsx(uniqueOutput, sourceEncoding, convertToUpperCase, cancellationToken);
        }, cancellationToken);
    }

    public static string BuildDefaultOutputPath(string inputPath)
    {
        var dir = Path.GetDirectoryName(inputPath) ?? Environment.CurrentDirectory;
        var name = Path.GetFileNameWithoutExtension(inputPath);
        var ext = Path.GetExtension(inputPath).ToLowerInvariant() switch
        {
            ".doc" => ".docx",
            ".xls" => ".xlsx",
            var other => other
        };
        return Path.Combine(dir, $"{name}-unicode{ext}");
    }

    private static Task<T> RunOnStaThreadAsync<T>(Func<T> action, CancellationToken cancellationToken)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                tcs.SetResult(action());
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        return tcs.Task;
    }

    private static void ConvertDocToDocxViaWordCom(string inputDocPath, string outputDocxPath)
    {
        var wordType = Type.GetTypeFromProgID("Word.Application");
        if (wordType is null)
        {
            throw new InvalidOperationException(
                "Tệp .doc cũ cần Microsoft Word để chuyển tạm sang .docx trước khi sửa font. " +
                "Máy hiện chưa cài Microsoft Word — vui lòng mở tệp bằng LibreOffice, OnlyOffice hoặc Google Docs rồi lưu sang .docx và thử lại.");
        }

        object? wordApp = null;
        object? documents = null;
        object? doc = null;
        try
        {
            wordApp = Activator.CreateInstance(wordType)
                ?? throw new InvalidOperationException("Không thể khởi tạo Microsoft Word.");
            dynamic app = wordApp;
            app.Visible = false;
            app.DisplayAlerts = 0; // wdAlertsNone

            documents = app.Documents;
            doc = ((dynamic)documents).Open(Path.GetFullPath(inputDocPath), ReadOnly: true, Visible: false);
            // 16 = wdFormatXMLDocument (.docx)
            ((dynamic)doc).SaveAs2(Path.GetFullPath(outputDocxPath), FileFormat: 16);
        }
        finally
        {
            if (doc is not null)
            {
                try { ((dynamic)doc).Close(SaveChanges: false); } catch { }
                Marshal.FinalReleaseComObject(doc);
            }
            if (documents is not null)
            {
                Marshal.FinalReleaseComObject(documents);
            }
            if (wordApp is not null)
            {
                try { ((dynamic)wordApp).Quit(SaveChanges: false); } catch { }
                Marshal.FinalReleaseComObject(wordApp);
            }
        }
    }

    private static void ConvertXlsToXlsxViaExcelCom(string inputXlsPath, string outputXlsxPath)
    {
        var excelType = Type.GetTypeFromProgID("Excel.Application");
        if (excelType is null)
        {
            throw new InvalidOperationException(
                "Tệp .xls cũ cần Microsoft Excel để chuyển tạm sang .xlsx trước khi sửa font. " +
                "Máy hiện chưa cài Microsoft Excel — vui lòng mở tệp bằng LibreOffice, OnlyOffice hoặc Google Docs rồi lưu sang .xlsx và thử lại.");
        }

        object? excelApp = null;
        object? workbooks = null;
        object? wb = null;
        try
        {
            excelApp = Activator.CreateInstance(excelType)
                ?? throw new InvalidOperationException("Không thể khởi tạo Microsoft Excel.");
            dynamic app = excelApp;
            app.Visible = false;
            app.DisplayAlerts = false;

            workbooks = app.Workbooks;
            wb = ((dynamic)workbooks).Open(Path.GetFullPath(inputXlsPath), ReadOnly: true);
            // 51 = xlOpenXMLWorkbook (.xlsx)
            ((dynamic)wb).SaveAs(Path.GetFullPath(outputXlsxPath), FileFormat: 51);
        }
        finally
        {
            if (wb is not null)
            {
                try { ((dynamic)wb).Close(SaveChanges: false); } catch { }
                Marshal.FinalReleaseComObject(wb);
            }
            if (workbooks is not null)
            {
                Marshal.FinalReleaseComObject(workbooks);
            }
            if (excelApp is not null)
            {
                try { ((dynamic)excelApp).Quit(); } catch { }
                Marshal.FinalReleaseComObject(excelApp);
            }
        }
    }

    private OfficeFixResult ConvertDocx(
        string docxPath,
        VietnameseEncodingType sourceEncoding,
        bool convertToUpperCase,
        CancellationToken cancellationToken)
    {
        var changedCount = 0;
        var updatedFontCount = 0;
        var lostCharCount = 0;

        using var wordDoc = WordprocessingDocument.Open(docxPath, isEditable: true);
        var mainPart = wordDoc.MainDocumentPart;
        if (mainPart is not null)
        {
            if (mainPart.Document?.Body is { } body)
            {
                var stats = ProcessWordContainer(body, sourceEncoding, convertToUpperCase, cancellationToken);
                changedCount += stats.Changed;
                updatedFontCount += stats.FontsUpdated;
                lostCharCount += stats.Lost;
            }

            foreach (var headerPart in mainPart.HeaderParts)
            {
                if (headerPart.Header is { } header)
                {
                    var stats = ProcessWordContainer(header, sourceEncoding, convertToUpperCase, cancellationToken);
                    changedCount += stats.Changed;
                    updatedFontCount += stats.FontsUpdated;
                    lostCharCount += stats.Lost;
                    header.Save();
                }
            }

            foreach (var footerPart in mainPart.FooterParts)
            {
                if (footerPart.Footer is { } footer)
                {
                    var stats = ProcessWordContainer(footer, sourceEncoding, convertToUpperCase, cancellationToken);
                    changedCount += stats.Changed;
                    updatedFontCount += stats.FontsUpdated;
                    lostCharCount += stats.Lost;
                    footer.Save();
                }
            }

            if (mainPart.FootnotesPart?.Footnotes is { } footnotes)
            {
                var stats = ProcessWordContainer(footnotes, sourceEncoding, convertToUpperCase, cancellationToken);
                changedCount += stats.Changed;
                updatedFontCount += stats.FontsUpdated;
                lostCharCount += stats.Lost;
                footnotes.Save();
            }

            if (mainPart.EndnotesPart?.Endnotes is { } endnotes)
            {
                var stats = ProcessWordContainer(endnotes, sourceEncoding, convertToUpperCase, cancellationToken);
                changedCount += stats.Changed;
                updatedFontCount += stats.FontsUpdated;
                lostCharCount += stats.Lost;
                endnotes.Save();
            }

            if (mainPart.StyleDefinitionsPart?.Styles is { } styles)
            {
                foreach (var rFonts in styles.Descendants<W.RunFonts>())
                {
                    if (TryReplaceWordRunFonts(rFonts, out _))
                    {
                        updatedFontCount++;
                    }
                }
                styles.Save();
            }

            mainPart.Document?.Save();
        }

        string? warning = lostCharCount > 0
            ? $"Phát hiện {lostCharCount} ký tự bị mất ('?' hoặc '') trong tệp nguồn. Công cụ giữ nguyên và không tự đoán."
            : null;

        return new OfficeFixResult(docxPath, changedCount, updatedFontCount, lostCharCount, warning);
    }

    private (int Changed, int FontsUpdated, int Lost) ProcessWordContainer(
        OpenXmlElement container,
        VietnameseEncodingType sourceEncoding,
        bool convertToUpperCase,
        CancellationToken cancellationToken)
    {
        var changed = 0;
        var fontsUpdated = 0;
        var lost = 0;

        foreach (var run in container.Descendants<W.Run>())
        {
            cancellationToken.ThrowIfCancellationRequested();

            var effectiveEncoding = sourceEncoding;
            var forceUpper = convertToUpperCase;
            var rFonts = run.RunProperties?.RunFonts;
            if (rFonts is not null)
            {
                var rawFontName = rFonts.Ascii?.Value ?? rFonts.HighAnsi?.Value ?? rFonts.ComplexScript?.Value;
                if (IsTcvn3UppercaseFont(rawFontName))
                {
                    forceUpper = true;
                    if (effectiveEncoding == VietnameseEncodingType.AutoDetect)
                    {
                        effectiveEncoding = VietnameseEncodingType.Tcvn3;
                    }
                }
                else if (effectiveEncoding == VietnameseEncodingType.AutoDetect)
                {
                    if (IsTcvn3Font(rawFontName))
                    {
                        effectiveEncoding = VietnameseEncodingType.Tcvn3;
                    }
                    else if (IsVniFont(rawFontName))
                    {
                        effectiveEncoding = VietnameseEncodingType.VniWindows;
                    }
                }

                if (TryReplaceWordRunFonts(rFonts, out _))
                {
                    fontsUpdated++;
                }
            }

            foreach (var textEl in run.Elements<W.Text>())
            {
                var raw = textEl.Text;
                if (string.IsNullOrEmpty(raw))
                {
                    continue;
                }

                var result = _converter.Convert(raw, effectiveEncoding, forceUpper);
                lost += result.LostCharCount;

                if (result.Changed)
                {
                    textEl.Text = result.OutputText;
                    textEl.Space = SpaceProcessingModeValues.Preserve;
                    changed++;
                }
            }
        }

        return (changed, fontsUpdated, lost);
    }

    private OfficeFixResult ConvertXlsx(
        string xlsxPath,
        VietnameseEncodingType sourceEncoding,
        bool convertToUpperCase,
        CancellationToken cancellationToken)
    {
        var changedCount = 0;
        var updatedFontCount = 0;
        var lostCharCount = 0;

        using var spreadsheet = SpreadsheetDocument.Open(xlsxPath, isEditable: true);
        var wbPart = spreadsheet.WorkbookPart;
        if (wbPart is not null)
        {
            // Build lookup from FontIndex -> (IsLegacyTcvn3, IsTcvn3Upper, IsVni)
            var fontHints = new List<(bool IsTcvn3, bool IsTcvn3Upper, bool IsVni)>();
            if (wbPart.WorkbookStylesPart?.Stylesheet is { } stylesheet)
            {
                if (stylesheet.Fonts is { } fonts)
                {
                    foreach (var font in fonts.Elements<S.Font>())
                    {
                        var name = font.FontName?.Val?.Value;
                        fontHints.Add((IsTcvn3Font(name), IsTcvn3UppercaseFont(name), IsVniFont(name)));

                        if (TryMapLegacyFontToUnicode(name, out var mappedName))
                        {
                            font.FontName!.Val = mappedName;
                            updatedFontCount++;
                        }
                    }
                }
                stylesheet.Save();
            }

            // Detect per-shared-string font hints from cells referencing each SharedStringIndex
            var sharedStringHints = new Dictionary<int, (bool IsTcvn3, bool IsTcvn3Upper, bool IsVni)>();
            var cellFormats = wbPart.WorkbookStylesPart?.Stylesheet?.CellFormats?.Elements<S.CellFormat>().ToList();

            foreach (var wsPart in wbPart.WorksheetParts)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (wsPart.Worksheet is null)
                {
                    continue;
                }

                var sheetModified = false;
                foreach (var cell in wsPart.Worksheet.Descendants<S.Cell>())
                {
                    var cellFontHint = ResolveCellFontHint(cell, cellFormats, fontHints);

                    if (cell.DataType?.Value == S.CellValues.SharedString &&
                        int.TryParse(cell.CellValue?.Text, out var ssIndex))
                    {
                        if (!sharedStringHints.ContainsKey(ssIndex) &&
                            (cellFontHint.IsTcvn3 || cellFontHint.IsVni))
                        {
                            sharedStringHints[ssIndex] = cellFontHint;
                        }
                    }
                    else if (cell.DataType?.Value == S.CellValues.InlineString &&
                             cell.CellFormula is null &&
                             cell.InlineString is { } inlineString)
                    {
                        var effectiveEncoding = ResolveEffectiveEncoding(sourceEncoding, cellFontHint);
                        var forceUpper = convertToUpperCase || cellFontHint.IsTcvn3Upper;

                        foreach (var t in inlineString.Descendants<S.Text>())
                        {
                            if (string.IsNullOrEmpty(t.Text))
                            {
                                continue;
                            }

                            var result = _converter.Convert(t.Text, effectiveEncoding, forceUpper);
                            lostCharCount += result.LostCharCount;
                            if (result.Changed)
                            {
                                t.Text = result.OutputText;
                                changedCount++;
                                sheetModified = true;
                            }
                        }
                    }
                }

                if (sheetModified)
                {
                    wsPart.Worksheet.Save();
                }
            }

            if (wbPart.SharedStringTablePart?.SharedStringTable is { } sst)
            {
                var items = sst.Elements<S.SharedStringItem>().ToList();
                for (var i = 0; i < items.Count; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    sharedStringHints.TryGetValue(i, out var hint);
                    var effectiveEncoding = ResolveEffectiveEncoding(sourceEncoding, hint);
                    var forceUpper = convertToUpperCase || hint.IsTcvn3Upper;

                    foreach (var t in items[i].Descendants<S.Text>())
                    {
                        if (string.IsNullOrEmpty(t.Text))
                        {
                            continue;
                        }

                        var result = _converter.Convert(t.Text, effectiveEncoding, forceUpper);
                        lostCharCount += result.LostCharCount;
                        if (result.Changed)
                        {
                            t.Text = result.OutputText;
                            changedCount++;
                        }
                    }
                }

                sst.Save();
            }

            wbPart.Workbook?.Save();
        }

        string? warning = lostCharCount > 0
            ? $"Phát hiện {lostCharCount} ký tự bị mất ('?' hoặc '') trong tệp Excel nguồn. Công cụ giữ nguyên và không tự đoán."
            : null;

        return new OfficeFixResult(xlsxPath, changedCount, updatedFontCount, lostCharCount, warning);
    }

    private static (bool IsTcvn3, bool IsTcvn3Upper, bool IsVni) ResolveCellFontHint(
        S.Cell cell,
        List<S.CellFormat>? cellFormats,
        List<(bool IsTcvn3, bool IsTcvn3Upper, bool IsVni)> fontHints)
    {
        if (cellFormats is null || cell.StyleIndex is null)
        {
            return (false, false, false);
        }

        var styleIdx = (int)cell.StyleIndex.Value;
        if ((uint)styleIdx >= (uint)cellFormats.Count)
        {
            return (false, false, false);
        }

        var fontId = cellFormats[styleIdx].FontId;
        if (fontId is null)
        {
            return (false, false, false);
        }

        var idx = (int)fontId.Value;
        return (uint)idx < (uint)fontHints.Count ? fontHints[idx] : (false, false, false);
    }

    private static VietnameseEncodingType ResolveEffectiveEncoding(
        VietnameseEncodingType requested,
        (bool IsTcvn3, bool IsTcvn3Upper, bool IsVni) hint)
    {
        if (requested != VietnameseEncodingType.AutoDetect)
        {
            return requested;
        }

        if (hint.IsTcvn3)
        {
            return VietnameseEncodingType.Tcvn3;
        }

        if (hint.IsVni)
        {
            return VietnameseEncodingType.VniWindows;
        }

        return VietnameseEncodingType.AutoDetect;
    }

    private static bool TryReplaceWordRunFonts(W.RunFonts rFonts, out string? replacement)
    {
        replacement = null;
        var changed = false;

        if (TryMapLegacyFontToUnicode(rFonts.Ascii?.Value, out var ascii))
        {
            rFonts.Ascii = ascii;
            replacement = ascii;
            changed = true;
        }
        if (TryMapLegacyFontToUnicode(rFonts.HighAnsi?.Value, out var highAnsi))
        {
            rFonts.HighAnsi = highAnsi;
            replacement ??= highAnsi;
            changed = true;
        }
        if (TryMapLegacyFontToUnicode(rFonts.ComplexScript?.Value, out var cs))
        {
            rFonts.ComplexScript = cs;
            replacement ??= cs;
            changed = true;
        }

        return changed;
    }

    private static bool IsTcvn3Font(string? fontName) =>
        !string.IsNullOrWhiteSpace(fontName) &&
        fontName.TrimStart().StartsWith(".Vn", StringComparison.OrdinalIgnoreCase);

    private static bool IsTcvn3UppercaseFont(string? fontName)
    {
        if (!IsTcvn3Font(fontName))
        {
            return false;
        }

        var trimmed = fontName!.Trim();
        return trimmed.EndsWith("H", StringComparison.Ordinal) ||
               trimmed.EndsWith("HB", StringComparison.OrdinalIgnoreCase) ||
               trimmed.EndsWith("HI", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsVniFont(string? fontName) =>
        !string.IsNullOrWhiteSpace(fontName) &&
        fontName.TrimStart().StartsWith("VNI-", StringComparison.OrdinalIgnoreCase);

    private static bool TryMapLegacyFontToUnicode(string? fontName, out string unicodeFont)
    {
        unicodeFont = string.Empty;
        if (!IsTcvn3Font(fontName) && !IsVniFont(fontName))
        {
            return false;
        }

        var name = fontName!.Trim();
        var isSans =
            name.Contains("Arial", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Helve", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Avant", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Tahoma", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Verdana", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Calibri", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Aptos", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Revue", StringComparison.OrdinalIgnoreCase);

        unicodeFont = isSans ? "Arial" : "Times New Roman";
        return true;
    }
}
