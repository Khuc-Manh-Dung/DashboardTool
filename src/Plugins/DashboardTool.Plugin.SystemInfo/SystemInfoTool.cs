using System.Windows;
using DashboardTool.Core.Interfaces;
using DashboardTool.Plugin.SystemInfo.Views;

namespace DashboardTool.Plugin.SystemInfo;

public sealed class SystemInfoTool : ITool
{
    public string Id => "system-info";
    public string Name => "System Info";
    public string Category => "System";
    public string Icon => "Desktop24";
    public string Description => "View CPU, Motherboard, RAM, GPU, temperatures and export .txt report.";
    public int Order => 10;

    public FrameworkElement CreateView() => new SystemInfoView();
}
