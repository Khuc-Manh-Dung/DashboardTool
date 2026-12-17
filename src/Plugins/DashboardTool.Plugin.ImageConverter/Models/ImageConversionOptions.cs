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
    private TargetImageFormat _selectedFormat = TargetImageFormat.Png;

    [ObservableProperty]
    private string _status = "Pending";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOutputFile))]
    private string _outputPath = string.Empty;

    public bool HasOutputFile => !string.IsNullOrWhiteSpace(OutputPath);

    public ImageFileItem(string inputPath, TargetImageFormat defaultFormat = TargetImageFormat.Png)
    {
        InputPath = inputPath;
        FileName = System.IO.Path.GetFileName(inputPath);
        _selectedFormat = defaultFormat;
    }
}
