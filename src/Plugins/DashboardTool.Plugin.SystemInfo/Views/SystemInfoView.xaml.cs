using System.Windows.Controls;
using DashboardTool.Plugin.SystemInfo.ViewModels;

namespace DashboardTool.Plugin.SystemInfo.Views;

public partial class SystemInfoView : UserControl
{
    public SystemInfoView()
    {
        InitializeComponent();
        DataContext = new SystemInfoViewModel();
    }
}
