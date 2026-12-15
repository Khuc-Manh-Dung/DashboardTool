using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DashboardTool.App.Services;
using DashboardTool.Core.Interfaces;

namespace DashboardTool.App.ViewModels;

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly ThemeService _themeService;
    private readonly AppSettingsService _settingsService;
    private readonly IAppLogger _logger;

    [ObservableProperty]
    private bool _isDarkTheme;

    [ObservableProperty]
    private string _logFilePath;

    [ObservableProperty]
    private string _recentLogsText = string.Empty;

    public SettingsViewModel(ThemeService themeService, AppSettingsService settingsService, IAppLogger logger)
    {
        _themeService = themeService;
        _settingsService = settingsService;
        _logger = logger;
        _isDarkTheme = themeService.IsDarkTheme;
        _logFilePath = logger.LogFilePath;
        RefreshLogs();
    }

    partial void OnIsDarkThemeChanged(bool value)
    {
        _themeService.ApplyTheme(value);
        _settingsService.Save(new AppSettings(IsDarkTheme: value));
        _logger.Info($"Đã chuyển giao diện sang chế độ: {(value ? "Tối" : "Sáng")}");
    }

    [RelayCommand]
    private void RefreshLogs()
    {
        var entries = _logger.GetRecentEntries(100);
        RecentLogsText = entries.Count == 0
            ? "Chưa có nhật ký nào."
            : string.Join(Environment.NewLine, entries);
    }

    [RelayCommand]
    private void OpenLogFolder()
    {
        var folder = Path.GetDirectoryName(_logger.LogFilePath);
        if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = folder,
                UseShellExecute = true
            });
        }
    }
}
