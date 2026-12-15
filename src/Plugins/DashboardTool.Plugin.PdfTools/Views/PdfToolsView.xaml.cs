using System.Windows.Controls;
using DashboardTool.Plugin.PdfTools.ViewModels;

namespace DashboardTool.Plugin.PdfTools.Views;

public partial class PdfToolsView : UserControl
{
    public PdfToolsView()
    {
        InitializeComponent();
        DataContext = new PdfToolsViewModel();
    }
}
