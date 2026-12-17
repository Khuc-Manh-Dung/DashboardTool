using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DashboardTool.App.Services;
using DashboardTool.Core.Interfaces;
using DashboardTool.Core.Services;

namespace DashboardTool.App.ViewModels;

public sealed record LanguageOption(AppLanguage Language, string Code, string DisplayName);

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly ThemeService _themeService;
    private readonly AppSettingsService _settingsService;
    private readonly IAppLogger _logger;

    public IReadOnlyList<LanguageOption> AvailableLanguages { get; } =
    [
        new(AppLanguage.English, "en", "English"),
        new(AppLanguage.Vietnamese, "vi", "Tiếng Việt")
    ];

    [ObservableProperty]
    private LanguageOption _selectedLanguage;

    [ObservableProperty]
    private bool _isDarkTheme;

    [ObservableProperty]
    private string _logFilePath;

    [ObservableProperty]
    private string _recentLogsText = string.Empty;

    public string DarkModeTitle => AppLanguageManager.T("Dark Mode", "Chế độ giao diện tối");
    public string DarkModeSubtitle => AppLanguageManager.T("Switch between Light and Dark Fluent themes", "Chuyển đổi giữa giao diện Sáng và Tối (Fluent)");
    public string DarkLabel => AppLanguageManager.T("Dark", "Tối");
    public string LightLabel => AppLanguageManager.T("Light", "Sáng");
    public string LanguageTitle => AppLanguageManager.T("Language", "Ngôn ngữ");
    public string LanguageSubtitle => AppLanguageManager.T("Choose display language for the application", "Chọn ngôn ngữ hiển thị cho ứng dụng");
    public string LogTitle => AppLanguageManager.T("Log File", "Tệp nhật ký (Log)");
    public string RefreshLabel => AppLanguageManager.T("Refresh", "Làm mới");
    public string OpenFolderLabel => AppLanguageManager.T("Open Folder", "Mở thư mục");
    public string RecentLogsTitle => AppLanguageManager.T("Recent Logs", "Nhật ký gần đây");

    public SettingsViewModel(ThemeService themeService, AppSettingsService settingsService, IAppLogger logger)
    {
        _themeService = themeService;
        _settingsService = settingsService;
        _logger = logger;
        _isDarkTheme = themeService.IsDarkTheme;
        _selectedLanguage = AvailableLanguages.First(l => l.Language == AppLanguageManager.CurrentLanguage);
        _logFilePath = logger.LogFilePath;
        RefreshLogs();
    }

    partial void OnIsDarkThemeChanged(bool value)
    {
        _themeService.ApplyTheme(value);
        _settingsService.Save(new AppSettings(IsDarkTheme: value, Language: SelectedLanguage.Code));
        _logger.Info($"Đã chuyển giao diện sang chế độ: {(value ? "Tối" : "Sáng")}");
    }

    partial void OnSelectedLanguageChanged(LanguageOption value)
    {
        AppLanguageManager.SetLanguage(value.Language);
        _settingsService.Save(new AppSettings(IsDarkTheme: IsDarkTheme, Language: value.Code));
        OnPropertyChanged(string.Empty);
        _logger.Info($"Đã đổi ngôn ngữ sang: {value.DisplayName}");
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
