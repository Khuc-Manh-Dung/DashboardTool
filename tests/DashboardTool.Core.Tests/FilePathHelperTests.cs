using System.IO;
using DashboardTool.Core.Helpers;
using Xunit;

namespace DashboardTool.Core.Tests;

public sealed class FilePathHelperTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "DashboardToolTests_" + Guid.NewGuid().ToString("N"));

    public FilePathHelperTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void GetUniqueFilePath_WhenFileDoesNotExist_ReturnsOriginalPath()
    {
        var path = Path.Combine(_tempDir, "report.txt");

        var result = FilePathHelper.GetUniqueFilePath(path);

        Assert.Equal(path, result);
    }

    [Fact]
    public void GetUniqueFilePath_WhenFileExists_AppendsIncrementalSuffix()
    {
        var original = Path.Combine(_tempDir, "image.png");
        var firstCopy = Path.Combine(_tempDir, "image_1.png");
        File.WriteAllText(original, "a");
        File.WriteAllText(firstCopy, "b");

        var result = FilePathHelper.GetUniqueFilePath(original);

        Assert.Equal(Path.Combine(_tempDir, "image_2.png"), result);
    }

    [Fact]
    public void GetUniqueFilePath_WhenEmpty_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => FilePathHelper.GetUniqueFilePath("   "));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
