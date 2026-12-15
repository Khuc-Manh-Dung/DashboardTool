using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace DashboardTool.App.Services;

/// <summary>
/// Manages Light/Dark Fluent theme switching.
/// </summary>
public sealed class ThemeService
{
    public bool IsDarkTheme { get; private set; }

    public void ApplyTheme(bool isDark)
    {
        IsDarkTheme = isDark;
        var theme = isDark ? ApplicationTheme.Dark : ApplicationTheme.Light;
        ApplicationThemeManager.Apply(theme, WindowBackdropType.Mica, updateAccent: true);
    }
}
