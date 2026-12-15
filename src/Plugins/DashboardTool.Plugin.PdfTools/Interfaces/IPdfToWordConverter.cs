namespace DashboardTool.Plugin.PdfTools.Interfaces;

/// <summary>
/// Abstraction for converting PDF files to Word (.docx), allowing future alternative backends.
/// </summary>
public interface IPdfToWordConverter
{
    string ProviderName { get; }
    bool IsAvailable { get; }
    string UnavailableReason { get; }

    Task<string> ConvertToWordAsync(
        string pdfPath,
        string? outputDocxPath = null,
        CancellationToken cancellationToken = default);
}
