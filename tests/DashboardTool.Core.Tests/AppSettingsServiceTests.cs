using System.IO;
using DashboardTool.App.Services;
using Xunit;

namespace DashboardTool.Core.Tests;

public sealed class AppSettingsServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "DashboardToolSettingsTests_" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void SaveAndLoad_PersistsDarkThemePreference()
    {
        var service = new AppSettingsService(_tempDir);

        Assert.False(service.Load().IsDarkTheme);

        service.Save(new AppSettings(IsDarkTheme: true, Language: "vi"));
        var loaded = service.Load();
        Assert.True(loaded.IsDarkTheme);
        Assert.Equal("vi", loaded.Language);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
