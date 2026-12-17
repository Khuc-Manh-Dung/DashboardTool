using System.Windows;
using DashboardTool.Core.Interfaces;
using DashboardTool.Core.Services;
using DashboardTool.Plugin.DiskHealth.Views;

namespace DashboardTool.Plugin.DiskHealth;

public sealed class DiskHealthTool : ITool
{
    public string Id => "disk-health";
    public string Name => AppLanguageManager.T("Disk Health", "Sức khỏe ổ đĩa");
    public string Category => AppLanguageManager.T("System", "Hệ thống");
    public string Icon => "Database24";
    public string Description => AppLanguageManager.T(
        "Check drive health, temperature, and usage status.",
        "Kiểm tra tình trạng, nhiệt độ và tuổi thọ ổ đĩa.");
    public int Order => 20;

    public FrameworkElement CreateView() => new DiskHealthView();
}
