using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DashboardTool.Plugin.SystemInfo.ViewModels;

namespace DashboardTool.Plugin.SystemInfo.Views;

public partial class SystemInfoView : UserControl
{
    private readonly SystemInfoViewModel _viewModel;
    private readonly DispatcherTimer _liveTempTimer;

    public SystemInfoView()
    {
        InitializeComponent();
        _viewModel = new SystemInfoViewModel();
        ColSlot.Header = _viewModel.SlotHeader;
        ColCapacity.Header = _viewModel.CapacityHeader;
        ColSpeed.Header = _viewModel.SpeedHeader;
        ColManufacturer.Header = _viewModel.ManufacturerHeader;
        ColGpuName.Header = _viewModel.GpuNameHeader;
        ColTemp.Header = _viewModel.TempHeader;
        ColHardware.Header = _viewModel.HardwareHeader;
        ColSensor.Header = _viewModel.SensorHeader;
        ColValue.Header = _viewModel.ValueHeader;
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
