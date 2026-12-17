using System.Windows;
using DashboardTool.Core.Interfaces;
using DashboardTool.Core.Services;
using DashboardTool.Plugin.SystemInfo.Views;

namespace DashboardTool.Plugin.SystemInfo;

public sealed class SystemInfoTool : ITool
{
    public string Id => "system-info";
    public string Name => AppLanguageManager.T("System Info", "Thông tin máy");
    public string Category => AppLanguageManager.T("System", "Hệ thống");
    public string Icon => "Desktop24";
    public string Description => AppLanguageManager.T(
        "View hardware specs, temperatures, and save a summary report.",
        "Xem cấu hình máy, nhiệt độ linh kiện và xuất báo cáo.");
    public int Order => 10;

    public FrameworkElement CreateView() => new SystemInfoView();
}
