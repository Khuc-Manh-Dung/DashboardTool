using System.Windows;
using DashboardTool.Core.Interfaces;
using DashboardTool.Core.Services;
using DashboardTool.Plugin.PdfTools.Views;

namespace DashboardTool.Plugin.PdfTools;

public sealed class PdfToolsPlugin : ITool
{
    public string Id => "pdf-tools";
    public string Name => "PDF to Word";
    public string Category => AppLanguageManager.T("Images & Documents", "Hình ảnh & Tài liệu");
    public string Icon => "DocumentPdf24";
    public string Description => AppLanguageManager.T(
        "Convert PDF files into editable Word documents.",
        "Chuyển đổi tệp PDF sang tài liệu Word (.docx).");

    public FrameworkElement CreateView() => new PdfToolsView();
}
