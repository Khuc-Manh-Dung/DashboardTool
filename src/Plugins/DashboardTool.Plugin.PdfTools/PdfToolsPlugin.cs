using System.Windows;
using DashboardTool.Core.Interfaces;
using DashboardTool.Plugin.PdfTools.Views;

namespace DashboardTool.Plugin.PdfTools;

public sealed class PdfToolsPlugin : ITool
{
    public string Id => "pdf-tools";
    public string Name => "PDF to Word";
    public string Category => "Images & Documents";
    public string Icon => "DocumentPdf24";
    public string Description => "Convert PDF to Word (.docx) using Microsoft Word or built-in offline mode.";

    public FrameworkElement CreateView() => new PdfToolsView();
}
