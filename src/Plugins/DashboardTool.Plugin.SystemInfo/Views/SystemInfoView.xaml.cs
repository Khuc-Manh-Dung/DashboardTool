using System.Windows.Controls;
using DashboardTool.Plugin.SystemInfo.ViewModels;

namespace DashboardTool.Plugin.SystemInfo.Views;

public partial class SystemInfoView : UserControl
{
    public SystemInfoView()
    {
        InitializeComponent();
        var vm = new SystemInfoViewModel();
        ColSlot.Header = vm.SlotHeader;
        ColCapacity.Header = vm.CapacityHeader;
        ColSpeed.Header = vm.SpeedHeader;
        ColManufacturer.Header = vm.ManufacturerHeader;
        ColGpuName.Header = vm.GpuNameHeader;
        ColTemp.Header = vm.TempHeader;
        ColHardware.Header = vm.HardwareHeader;
        ColSensor.Header = vm.SensorHeader;
        ColValue.Header = vm.ValueHeader;
        DataContext = vm;
    }
}
