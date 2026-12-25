using DashboardTool.Core.Services;
using DashboardTool.Plugin.PdfTools.Interfaces;

namespace DashboardTool.Plugin.PdfTools.Services;

/// <summary>
/// Routes scanned/image PDFs to Vietnamese Tesseract OCR while keeping normal text PDFs
/// on Microsoft Word COM (when installed) or PdfPig offline mode.
/// </summary>
public sealed class SmartPdfToWordConverter : IPdfToWordConverter
{
    private readonly IPdfToWordConverter _textConverter;
    private readonly OcrPdfToWordConverter _ocrConverter;

    public SmartPdfToWordConverter(IPdfToWordConverter textConverter, OcrPdfToWordConverter ocrConverter)
    {
        _textConverter = textConverter;
        _ocrConverter = ocrConverter;
    }

    public string ProviderName => _ocrConverter.IsAvailable
        ? $"{_textConverter.ProviderName} + {AppLanguageManager.T("Vietnamese OCR", "OCR Tiếng Việt")}"
        : _textConverter.ProviderName;

    public bool IsAvailable => _textConverter.IsAvailable;
    public string UnavailableReason => _textConverter.UnavailableReason;

    public Task<string> ConvertToWordAsync(
        string pdfPath,
        string? outputDocxPath = null,
        CancellationToken cancellationToken = default)
    {
        if (_ocrConverter.IsAvailable && OcrPdfToWordConverter.IsScannedPdf(pdfPath))
        {
            return _ocrConverter.ConvertToWordAsync(pdfPath, outputDocxPath, cancellationToken);
        }

        return _textConverter.ConvertToWordAsync(pdfPath, outputDocxPath, cancellationToken);
    }
}
