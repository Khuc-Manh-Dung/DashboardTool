using System.Windows;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace DashboardTool.App.Services;

/// <summary>
/// Manages Light/Dark Fluent & Liquid Glass theme switching.
/// </summary>
public sealed class ThemeService
{
    private static readonly Uri LightThemeUri = new("pack://application:,,,/DashboardTool.App;component/Themes/LiquidGlass.Light.xaml");
    private static readonly Uri DarkThemeUri = new("pack://application:,,,/DashboardTool.App;component/Themes/LiquidGlass.Dark.xaml");

    public bool IsDarkTheme { get; private set; }

    public void ApplyTheme(bool isDark)
    {
        IsDarkTheme = isDark;
        var theme = isDark ? ApplicationTheme.Dark : ApplicationTheme.Light;
        ApplicationThemeManager.Apply(theme, WindowBackdropType.Mica, updateAccent: true);

        SwapLiquidGlassDictionary(isDark ? DarkThemeUri : LightThemeUri);
    }

    private static void SwapLiquidGlassDictionary(Uri targetUri)
    {
        var merged = Application.Current?.Resources.MergedDictionaries;
        if (merged is null)
        {
            return;
        }

        for (var i = merged.Count - 1; i >= 0; i--)
        {
            var source = merged[i].Source?.ToString();
            if (source is not null && source.Contains("LiquidGlass.", StringComparison.OrdinalIgnoreCase) &&
                !source.EndsWith("LiquidGlass.Styles.xaml", StringComparison.OrdinalIgnoreCase))
            {
                merged[i] = new ResourceDictionary { Source = targetUri };
                return;
            }
        }
    }
}
