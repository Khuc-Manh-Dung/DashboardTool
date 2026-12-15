using System.Windows;
using DashboardTool.Core.Interfaces;
using DashboardTool.Plugin.DiskHealth.Views;

namespace DashboardTool.Plugin.DiskHealth;

public sealed class DiskHealthTool : ITool
{
    public string Id => "disk-health";
    public string Name => "Disk Health";
    public string Category => "System";
    public string Icon => "HardDrive24";
    public string Description => "Check drive health, temperature, power-on hours, SMART attributes and warnings.";
    public int Order => 20;

    public FrameworkElement CreateView() => new DiskHealthView();
}
