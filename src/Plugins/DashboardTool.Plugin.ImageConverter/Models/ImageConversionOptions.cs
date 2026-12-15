using CommunityToolkit.Mvvm.ComponentModel;

namespace DashboardTool.Plugin.ImageConverter.Models;

public enum TargetImageFormat
{
    Jpg,
    Png,
    Webp
}

public enum ImageResizeMode
{
    None,
    KeepAspectRatio,
    Exact
}

public sealed record ImageConversionOptions(
    TargetImageFormat OutputFormat,
    int Quality,
    ImageResizeMode ResizeMode,
    uint? TargetWidth,
    uint? TargetHeight,
    string? OutputDirectory);

public sealed record BatchProgressReport(
    int CompletedCount,
    int TotalCount,
    string InputPath,
    string StatusText,
    string? OutputPath);

public sealed partial class ImageFileItem : ObservableObject
{
    public string InputPath { get; }
    public string FileName { get; }

    [ObservableProperty]
    private string _status = "Chờ xử lý";

    [ObservableProperty]
    private string _outputPath = string.Empty;

    public ImageFileItem(string inputPath)
    {
        InputPath = inputPath;
        FileName = System.IO.Path.GetFileName(inputPath);
    }
}
