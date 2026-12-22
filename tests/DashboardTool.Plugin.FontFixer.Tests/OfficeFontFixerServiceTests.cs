using System.IO;
using DashboardTool.Plugin.FontFixer.Services;
using DashboardTool.VietnameseEncoding.Models;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using S = DocumentFormat.OpenXml.Spreadsheet;
using W = DocumentFormat.OpenXml.Wordprocessing;
using Xunit;

namespace DashboardTool.Plugin.FontFixer.Tests;

public sealed class OfficeFontFixerServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly OfficeFontFixerService _service = new();

    public OfficeFontFixerServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"FontFixerTests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch
        {
            // Ignore temp cleanup failure
        }
    }

    [Fact]
    public async Task ConvertDocx_Tcvn3AndUppercaseFont_ConvertsTextUpdatesFontAndPreservesSource()
    {
        var inputPath = Path.Combine(_tempDir, "sample.docx");
        const string tcvnLower = "Vi\u00D6t Nam";     // "Việt Nam"
        const string tcvnUpper = "c\u00E9ng h\u00DFa"; // "cộng hòa" under .VnTimeH -> "CỘNG HÒA"

        using (var doc = WordprocessingDocument.Create(inputPath, WordprocessingDocumentType.Document))
        {
            var mainPart = doc.AddMainDocumentPart();
            mainPart.Document = new W.Document(new W.Body(
                new W.Paragraph(
                    new W.Run(
                        new W.RunProperties(new W.RunFonts { Ascii = ".VnTime", HighAnsi = ".VnTime" }),
                        new W.Text(tcvnLower))),
                new W.Paragraph(
                    new W.Run(
                        new W.RunProperties(new W.RunFonts { Ascii = ".VnTimeH", HighAnsi = ".VnTimeH" }),
                        new W.Text(tcvnUpper)))));
            mainPart.Document.Save();
        }

        var result = await _service.ConvertFileAsync(inputPath, VietnameseEncodingType.AutoDetect, convertToUpperCase: false);

        Assert.NotEqual(inputPath, result.OutputPath);
        Assert.True(File.Exists(result.OutputPath));
        Assert.Equal(2, result.ChangedItemCount);
        Assert.True(result.UpdatedFontCount >= 2);

        // Verify original file untouched
        using (var original = WordprocessingDocument.Open(inputPath, false))
        {
            var texts = original.MainDocumentPart!.Document!.Body!.Descendants<W.Text>().Select(t => t.Text).ToList();
            Assert.Equal([tcvnLower, tcvnUpper], texts);
        }

        // Verify converted output file
        using (var converted = WordprocessingDocument.Open(result.OutputPath, false))
        {
            var body = converted.MainDocumentPart!.Document!.Body!;
            var texts = body.Descendants<W.Text>().Select(t => t.Text).ToList();
            Assert.Equal(["Việt Nam", "CỘNG HÒA"], texts);

            var fonts = body.Descendants<W.RunFonts>().Select(f => f.Ascii?.Value).ToList();
            Assert.All(fonts, f => Assert.Equal("Times New Roman", f));
        }
    }

    [Fact]
    public async Task ConvertXlsx_VniSharedString_ConvertsTextUpdatesFontAndPreservesFormula()
    {
        var inputPath = Path.Combine(_tempDir, "sample.xlsx");
        const string vniText = "Co\u00E2ng ty Vie\u00E4t"; // "Công ty Việt"

        using (var doc = SpreadsheetDocument.Create(inputPath, SpreadsheetDocumentType.Workbook))
        {
            var wbPart = doc.AddWorkbookPart();
            wbPart.Workbook = new S.Workbook();

            var stylesPart = wbPart.AddNewPart<WorkbookStylesPart>();
            stylesPart.Stylesheet = new S.Stylesheet(
                new S.Fonts(
                    new S.Font(new S.FontName { Val = "VNI-Times" })),
                new S.Fills(new S.Fill()),
                new S.Borders(new S.Border()),
                new S.CellFormats(new S.CellFormat { FontId = 0 }));
            stylesPart.Stylesheet.Save();

            var sstPart = wbPart.AddNewPart<SharedStringTablePart>();
            sstPart.SharedStringTable = new S.SharedStringTable(
                new S.SharedStringItem(new S.Text(vniText)));
            sstPart.SharedStringTable.Save();

            var wsPart = wbPart.AddNewPart<WorksheetPart>();
            wsPart.Worksheet = new S.Worksheet(
                new S.SheetData(
                    new S.Row(
                        new S.Cell
                        {
                            CellReference = "A1",
                            DataType = S.CellValues.SharedString,
                            StyleIndex = 0,
                            CellValue = new S.CellValue("0")
                        },
                        new S.Cell
                        {
                            CellReference = "B1",
                            CellFormula = new S.CellFormula("SUM(C1:C2)")
                        })));
            wsPart.Worksheet.Save();

            var sheets = wbPart.Workbook.AppendChild(new S.Sheets());
            sheets.Append(new S.Sheet
            {
                Id = wbPart.GetIdOfPart(wsPart),
                SheetId = 1,
                Name = "Sheet1"
            });
            wbPart.Workbook.Save();
        }

        var result = await _service.ConvertFileAsync(inputPath, VietnameseEncodingType.AutoDetect, convertToUpperCase: false);

        Assert.NotEqual(inputPath, result.OutputPath);
        Assert.True(File.Exists(result.OutputPath));
        Assert.Equal(1, result.ChangedItemCount);
        Assert.Equal(1, result.UpdatedFontCount);

        using var converted = SpreadsheetDocument.Open(result.OutputPath, false);
        var wbPartOut = converted.WorkbookPart!;
        var convertedText = wbPartOut.SharedStringTablePart!.SharedStringTable!.Descendants<S.Text>().Single().Text;
        Assert.Equal("Công ty Việt", convertedText);

        var fontName = wbPartOut.WorkbookStylesPart!.Stylesheet!.Fonts!.Elements<S.Font>().Single().FontName!.Val!.Value;
        Assert.Equal("Times New Roman", fontName);

        var formula = wbPartOut.WorksheetParts.Single().Worksheet!.Descendants<S.CellFormula>().Single().Text;
        Assert.Equal("SUM(C1:C2)", formula);
    }
}
