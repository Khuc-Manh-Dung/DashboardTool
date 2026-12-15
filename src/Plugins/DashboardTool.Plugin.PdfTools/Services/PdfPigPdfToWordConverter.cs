using System.IO;
using DashboardTool.Core.Helpers;
using DashboardTool.Plugin.PdfTools.Interfaces;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig;

namespace DashboardTool.Plugin.PdfTools.Services;

/// <summary>
/// Offline PDF-to-Word converter using PdfPig + DocumentFormat.OpenXml (no Microsoft Word required).
/// </summary>
public sealed class PdfPigPdfToWordConverter : IPdfToWordConverter
{
    public string ProviderName => "Offline (PdfPig + OpenXml - không cần Word)";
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
            foreach (var page in pdf.GetPages())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (pageIndex > 0)
                {
                    body.AppendChild(new Paragraph(new Run(new Break { Type = BreakValues.Page })));
                }

                var text = page.Text ?? string.Empty;
                var lines = text.Split(["\r\n", "\n"], StringSplitOptions.None);
                foreach (var line in lines)
                {
                    var run = new Run(new Text(line) { Space = SpaceProcessingModeValues.Preserve });
                    body.AppendChild(new Paragraph(run));
                }

                pageIndex++;
            }

            mainPart.Document.Save();
            return uniqueOutput;
        }, cancellationToken);
    }
}
