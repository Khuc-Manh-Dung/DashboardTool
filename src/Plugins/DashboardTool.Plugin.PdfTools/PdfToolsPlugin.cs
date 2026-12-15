using System.Windows;
using DashboardTool.Core.Interfaces;
using DashboardTool.Plugin.PdfTools.Views;

namespace DashboardTool.Plugin.PdfTools;

public sealed class PdfToolsPlugin : ITool
{
    public string Id => "pdf-tools";
    public string Name => "PDF to Word";
    public string Category => "Hình ảnh & Tài liệu";
    public string Icon => "DocumentPdf24";
    public string Description => "Chuyển đổi PDF sang Word (.docx) qua Microsoft Word nếu máy có cài đặt.";

    public FrameworkElement CreateView() => new PdfToolsView();
}
