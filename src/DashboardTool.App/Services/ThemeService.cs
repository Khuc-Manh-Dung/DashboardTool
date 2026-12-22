using System.Windows;
using Microsoft.Win32;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace DashboardTool.App.Services;

/// <summary>
/// Manages Light/Dark Fluent &amp; Liquid Glass theme switching,
/// including automatic solid fallback when Windows transparency effects are disabled.
/// </summary>
public sealed class ThemeService
{
    private static readonly Uri LightThemeUri = new("pack://application:,,,/DashboardTool.App;component/Themes/LiquidGlass.Light.xaml");
    private static readonly Uri DarkThemeUri = new("pack://application:,,,/DashboardTool.App;component/Themes/LiquidGlass.Dark.xaml");

    public bool IsDarkTheme { get; private set; }

    public static bool IsTransparencyEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var value = key?.GetValue("EnableTransparency");
            return value is not int intValue || intValue != 0;
        }
        catch
        {
            return true;
        }
    }

    public static bool AreAnimationsEnabled() => SystemParameters.ClientAreaAnimation;

    public void ApplyTheme(bool isDark)
    {
        IsDarkTheme = isDark;
        var theme = isDark ? ApplicationTheme.Dark : ApplicationTheme.Light;
        var backdrop = IsTransparencyEnabled() ? WindowBackdropType.Mica : WindowBackdropType.None;
        ApplicationThemeManager.Apply(theme, backdrop, updateAccent: true);

        SwapLiquidGlassDictionary(isDark ? DarkThemeUri : LightThemeUri);
        ApplyTransparencyFallbackIfNeeded();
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

    private static void ApplyTransparencyFallbackIfNeeded()
    {
        if (IsTransparencyEnabled() || Application.Current is not { } app)
        {
            return;
        }

        var res = app.Resources;
        if (res["Glass.SolidWindowFallbackBrush"] is System.Windows.Media.Brush windowFallback)
        {
            res["Glass.WindowBackgroundBrush"] = windowFallback;
        }

        if (res["Glass.SolidSurfaceFallbackBrush"] is System.Windows.Media.Brush surfaceFallback)
        {
            res["Glass.SidebarBackgroundBrush"] = surfaceFallback;
            res["Glass.CardBackgroundBrush"] = surfaceFallback;
        }
    }
}
