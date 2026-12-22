using System.Windows.Controls;
using DashboardTool.Plugin.FontFixer.ViewModels;

namespace DashboardTool.Plugin.FontFixer.Views;

public partial class FontFixerView : UserControl
{
    public FontFixerView()
    {
        InitializeComponent();
        DataContext = new FontFixerViewModel();
    }
}
