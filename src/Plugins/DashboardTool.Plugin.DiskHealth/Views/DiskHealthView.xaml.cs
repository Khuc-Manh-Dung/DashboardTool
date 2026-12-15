using System.Windows;
using System.Windows.Controls;
using DashboardTool.Plugin.DiskHealth.ViewModels;

namespace DashboardTool.Plugin.DiskHealth.Views;

public partial class DiskHealthView : UserControl
{
    public DiskHealthView()
    {
        InitializeComponent();
        var vm = new DiskHealthViewModel();
        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(DiskHealthViewModel.SelectedDrive))
            {
                var vis = vm.SelectedDrive?.HasAtaThresholds == true
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                ColCurrent.Visibility = vis;
                ColWorst.Visibility = vis;
                ColThreshold.Visibility = vis;
            }
        };
        DataContext = vm;
    }
}
