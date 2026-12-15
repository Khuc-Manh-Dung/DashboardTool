using System.Windows;
using DashboardTool.Core.Interfaces;
using DashboardTool.Plugin.SystemInfo.Views;

namespace DashboardTool.Plugin.SystemInfo;

public sealed class SystemInfoTool : ITool
{
    public string Id => "system-info";
    public string Name => "Thông tin máy";
    public string Category => "Hệ thống";
    public string Icon => "Desktop24";
    public string Description => "Xem thông tin CPU, Mainboard, RAM, GPU, nhiệt độ và xuất báo cáo .txt.";
    public int Order => 10;

    public FrameworkElement CreateView() => new SystemInfoView();
}
