using System.IO;
using System.Windows;
using System.Windows.Threading;
using DashboardTool.App.Services;
using DashboardTool.App.ViewModels;
using DashboardTool.App.Views;
using DashboardTool.Core.Interfaces;
using DashboardTool.Core.Logging;
using DashboardTool.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace DashboardTool.App;

public partial class App : Application
{
    private ServiceProvider? _serviceProvider;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var logger = new FileAppLogger();
        RegisterGlobalExceptionHandlers(logger);

        var services = new ServiceCollection();
        ConfigureServices(services, logger);
        _serviceProvider = services.BuildServiceProvider();

        var settingsService = _serviceProvider.GetRequiredService<AppSettingsService>();
        var savedSettings = settingsService.Load();

        AppLanguageManager.SetLanguageCode(savedSettings.Language);

        var themeService = _serviceProvider.GetRequiredService<ThemeService>();
        themeService.ApplyTheme(isDark: savedSettings.IsDarkTheme);

        var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _serviceProvider?.Dispose();
        base.OnExit(e);
    }

    private static void ConfigureServices(IServiceCollection services, IAppLogger logger)
    {
        services.AddSingleton(logger);
        services.AddSingleton<AppSettingsService>();
        services.AddSingleton<PluginLoader>();
        services.AddSingleton<ThemeService>();

        services.AddSingleton(sp =>
        {
            var loader = sp.GetRequiredService<PluginLoader>();
            var pluginsDir = Path.Combine(AppContext.BaseDirectory, "Plugins");
            return loader.LoadPlugins(pluginsDir);
        });

        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<MainWindowViewModel>();
        services.AddSingleton<MainWindow>();
    }

    private void RegisterGlobalExceptionHandlers(IAppLogger logger)
    {
        DispatcherUnhandledException += (_, args) =>
        {
            logger.Error("Lỗi giao diện chưa được xử lý.", args.Exception);
            MessageBox.Show(
                $"Đã xảy ra lỗi không mong muốn:\n{args.Exception.Message}\n\nChi tiết đã được ghi vào tệp nhật ký.",
                "Dashboard Tool - Lỗi",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            args.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                logger.Error("Lỗi nền chưa được xử lý.", ex);
            }
        };
    }
}
