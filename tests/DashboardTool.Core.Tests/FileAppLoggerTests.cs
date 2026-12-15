using System.IO;
using DashboardTool.Core.Logging;
using Xunit;

namespace DashboardTool.Core.Tests;

public sealed class FileAppLoggerTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "DashboardToolLogTests_" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Logger_WritesEntriesToFileAndMemory()
    {
        var logger = new FileAppLogger(_tempDir);

        logger.Info("Started");
        logger.Warn("Low disk");
        logger.Error("Failed", new InvalidOperationException("Boom"));

        var entries = logger.GetRecentEntries(10);
        Assert.Equal(3, entries.Count);
        Assert.Contains("[INFO] Started", entries[0]);
        Assert.Contains("[WARN] Low disk", entries[1]);
        Assert.Contains("[ERROR] Failed", entries[2]);

        Assert.True(File.Exists(logger.LogFilePath));
        var fileText = File.ReadAllText(logger.LogFilePath);
        Assert.Contains("Boom", fileText);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
