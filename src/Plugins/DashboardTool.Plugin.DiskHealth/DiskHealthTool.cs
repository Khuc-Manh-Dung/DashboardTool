using System.Windows;
using DashboardTool.Core.Interfaces;
using DashboardTool.Plugin.DiskHealth.Views;

namespace DashboardTool.Plugin.DiskHealth;

public sealed class DiskHealthTool : ITool
{
    public string Id => "disk-health";
    public string Name => "Sức khỏe ổ đĩa";
    public string Category => "Hệ thống";
    public string Icon => "HardDrive24";
    public string Description => "Kiểm tra tình trạng, nhiệt độ, số giờ chạy, bảng SMART và cảnh báo ổ đĩa qua smartctl.";
    public int Order => 20;

    public FrameworkElement CreateView() => new DiskHealthView();
}
