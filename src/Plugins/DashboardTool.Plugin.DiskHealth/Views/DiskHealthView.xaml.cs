using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DashboardTool.Plugin.DiskHealth.ViewModels;

namespace DashboardTool.Plugin.DiskHealth.Views;

public partial class DiskHealthView : UserControl
{
    private readonly DiskHealthViewModel _viewModel;
    private readonly DispatcherTimer _liveTempTimer;

    public DiskHealthView()
    {
        InitializeComponent();
        _viewModel = new DiskHealthViewModel();
        _viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(DiskHealthViewModel.SelectedDrive))
            {
                var vis = _viewModel.SelectedDrive?.HasAtaThresholds == true
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                ColCurrent.Visibility = vis;
                ColWorst.Visibility = vis;
                ColThreshold.Visibility = vis;
            }
        };
        DataContext = _viewModel;

        _liveTempTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _liveTempTimer.Tick += (_, _) => _ = _viewModel.RefreshTemperaturesAsync();

        Loaded += (_, _) => UpdateLiveTimerState();
        Unloaded += (_, _) => _liveTempTimer.Stop();
        IsVisibleChanged += (_, _) => UpdateLiveTimerState();
    }

    private void UpdateLiveTimerState()
    {
        if (IsLoaded && IsVisible)
        {
            if (!_liveTempTimer.IsEnabled)
            {
                _liveTempTimer.Start();
            }
        }
        else
        {
            _liveTempTimer.Stop();
        }
    }
}
