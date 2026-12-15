using System.IO;
using DashboardTool.App.Services;
using DashboardTool.Core.Logging;
using Xunit;

namespace DashboardTool.Core.Tests;

public sealed class PluginLoaderTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "DashboardToolPluginTests_" + Guid.NewGuid().ToString("N"));

    public PluginLoaderTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void LoadPlugins_WhenDirectoryMissing_ReturnsEmptyList()
    {
        var logger = new FileAppLogger(Path.Combine(_tempDir, "logs"));
        var loader = new PluginLoader(logger);

        var tools = loader.LoadPlugins(Path.Combine(_tempDir, "NonExistentPlugins"));

        Assert.Empty(tools);
    }

    [Fact]
    public void LoadPlugins_WhenDllIsCorrupted_LogsErrorAndDoesNotThrow()
    {
        var logger = new FileAppLogger(Path.Combine(_tempDir, "logs"));
        var pluginsDir = Path.Combine(_tempDir, "Plugins");
        var brokenDir = Path.Combine(pluginsDir, "BrokenPlugin");
        Directory.CreateDirectory(brokenDir);
        File.WriteAllText(Path.Combine(brokenDir, "BrokenPlugin.dll"), "not a valid PE binary");

        var loader = new PluginLoader(logger);
        var tools = loader.LoadPlugins(pluginsDir);

        Assert.Empty(tools);
        var entries = logger.GetRecentEntries();
        Assert.Contains(entries, e => e.Contains("[ERROR]") && e.Contains("BrokenPlugin.dll"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
