using System.IO;
using DashboardTool.Plugin.ImageConverter.Models;
using DashboardTool.Plugin.ImageConverter.Services;
using ImageMagick;
using Xunit;

namespace DashboardTool.Plugin.ImageConverter.Tests;

public sealed class ImageConversionServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "DashboardToolImgTests_" + Guid.NewGuid().ToString("N"));
    private readonly ImageConversionService _service = new();

    public ImageConversionServiceTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void ConvertSingleFile_ConvertsPngToWebpAndResizesKeepingAspectRatio()
    {
        var inputPath = CreateSamplePng("sample.png", 200, 100);
        var options = new ImageConversionOptions(
            TargetImageFormat.Webp,
            80,
            ImageResizeMode.KeepAspectRatio,
            100,
            null,
            null);

        var outputPath = _service.ConvertSingleFile(inputPath, options);

        Assert.True(File.Exists(outputPath));
        Assert.EndsWith(".webp", outputPath, StringComparison.OrdinalIgnoreCase);

        using var result = new MagickImage(outputPath);
        Assert.Equal(MagickFormat.WebP, result.Format);
        Assert.Equal((uint)100, result.Width);
        Assert.Equal((uint)50, result.Height);
    }

    [Fact]
    public void ConvertSingleFile_NeverOverwritesOriginalFile()
    {
        var inputPath = CreateSamplePng("photo.png", 120, 80);
        var options = new ImageConversionOptions(
            TargetImageFormat.Png,
            90,
            ImageResizeMode.None,
            null,
            null,
            null);

        var outputPath = _service.ConvertSingleFile(inputPath, options);

        Assert.NotEqual(inputPath, outputPath);
        Assert.Equal(Path.Combine(_tempDir, "photo_1.png"), outputPath);
        Assert.True(File.Exists(inputPath));
        Assert.True(File.Exists(outputPath));
    }

    [Fact]
    public async Task ConvertBatchAsync_WhenCancelled_StopsProcessingRemainingFiles()
    {
        var file1 = CreateSamplePng("a.png", 64, 64);
        var file2 = CreateSamplePng("b.png", 64, 64);
        var options = new ImageConversionOptions(TargetImageFormat.Jpg, 85, ImageResizeMode.None, null, null, null);

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _service.ConvertBatchAsync([file1, file2], options, null, cts.Token));
    }

    private string CreateSamplePng(string fileName, uint width, uint height)
    {
        var path = Path.Combine(_tempDir, fileName);
        using var image = new MagickImage(MagickColors.CornflowerBlue, width, height);
        image.Format = MagickFormat.Png;
        image.Write(path);
        return path;
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
