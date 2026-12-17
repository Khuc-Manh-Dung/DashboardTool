namespace DashboardTool.Core.Services;

public enum AppLanguage
{
    English,
    Vietnamese
}

/// <summary>
/// Shared language state across the host app and all dynamically loaded plugins.
/// </summary>
public static class AppLanguageManager
{
    public static AppLanguage CurrentLanguage { get; private set; } = AppLanguage.English;

    public static event EventHandler? LanguageChanged;

    public static bool IsVietnamese => CurrentLanguage == AppLanguage.Vietnamese;

    public static void SetLanguage(AppLanguage language)
    {
        if (CurrentLanguage == language)
        {
            return;
        }

        CurrentLanguage = language;
        LanguageChanged?.Invoke(null, EventArgs.Empty);
    }

    public static void SetLanguageCode(string? code)
    {
        var lang = string.Equals(code, "vi", StringComparison.OrdinalIgnoreCase)
            ? AppLanguage.Vietnamese
            : AppLanguage.English;
        SetLanguage(lang);
    }

    public static string GetLanguageCode() =>
        CurrentLanguage == AppLanguage.Vietnamese ? "vi" : "en";

    public static string T(string en, string vi) =>
        CurrentLanguage == AppLanguage.Vietnamese ? vi : en;
}
