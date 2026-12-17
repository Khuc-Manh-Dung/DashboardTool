using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DashboardTool.Core.Services;
using DashboardTool.Plugin.ImageConverter.Models;
using DashboardTool.Plugin.ImageConverter.Services;
using Microsoft.Win32;

namespace DashboardTool.Plugin.ImageConverter.ViewModels;

public sealed record FormatOption(TargetImageFormat Format, string DisplayName);
public sealed record ResizeOption(ImageResizeMode Mode, string DisplayName);

public sealed partial class ImageConverterViewModel : ObservableObject
{
    private readonly ImageConversionService _conversionService = new();
    private CancellationTokenSource? _cts;

    public static string DefaultDownloadsDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

    public IReadOnlyList<FormatOption> AvailableFormats { get; } =
    [
        new(TargetImageFormat.Jpg, "JPG"),
        new(TargetImageFormat.Png, "PNG"),
        new(TargetImageFormat.Webp, "WebP")
    ];

    public IReadOnlyList<TargetImageFormat> ItemFormatChoices { get; } =
    [
        TargetImageFormat.Png,
        TargetImageFormat.Jpg,
        TargetImageFormat.Webp
    ];

    public IReadOnlyList<ResizeOption> AvailableResizeModes { get; } =
    [
        new(ImageResizeMode.None, "Original size"),
        new(ImageResizeMode.KeepAspectRatio, "Keep aspect ratio"),
        new(ImageResizeMode.Exact, "Exact (Width x Height)")
    ];

    public ObservableCollection<ImageFileItem> Files { get; } = [];

    [ObservableProperty]
    private FormatOption _selectedFormat;

    [ObservableProperty]
    private int _quality = 85;

    [ObservableProperty]
    private ResizeOption _selectedResizeMode;

    [ObservableProperty]
    private string _targetWidthText = string.Empty;

    [ObservableProperty]
    private string _targetHeightText = string.Empty;

    [ObservableProperty]
    private string _outputDirectory = DefaultDownloadsDirectory;

    [ObservableProperty]
    private bool _isProcessing;

    [ObservableProperty]
    private int _progressValue;

    [ObservableProperty]
    private int _progressMax = 1;

    [ObservableProperty]
    private string _statusMessage = "Drag and drop images or folders here to get started.";

    public string DropTitle => AppLanguageManager.T("Drag and drop image files or folders here", "Kéo thả tệp ảnh hoặc thư mục vào đây");
    public string DropSubtitle => AppLanguageManager.T("Supported inputs: JPG, PNG, WebP, HEIC (never overwrites original files)", "Hỗ trợ: JPG, PNG, WebP, HEIC (không ghi đè tệp gốc)");
    public string SelectImagesText => AppLanguageManager.T("Select Images", "Chọn ảnh");
    public string SelectFolderText => AppLanguageManager.T("Select Folder", "Chọn thư mục");
    public string ClearListText => AppLanguageManager.T("Clear List", "Xóa danh sách");
    public string ConvertAllFormatLabel => AppLanguageManager.T("Convert All Format", "Định dạng chung");
    public string OutputFolderLabel => AppLanguageManager.T("Output Folder (Default: Downloads)", "Thư mục lưu (Mặc định: Downloads)");
    public string BrowseText => AppLanguageManager.T("Browse...", "Chọn...");
    public string DefaultText => AppLanguageManager.T("Default", "Mặc định");
    public string CancelText => AppLanguageManager.T("Cancel", "Hủy");
    public string ConvertAllText => AppLanguageManager.T("Convert All Images", "Chuyển đổi tất cả");

    public bool IsResizeEnabled => SelectedResizeMode.Mode != ImageResizeMode.None;
    public bool CanStart => !IsProcessing && Files.Count > 0;

    public ImageConverterViewModel()
    {
        _selectedFormat = AvailableFormats[1]; // PNG default
        _selectedResizeMode = AvailableResizeModes[0];
        Files.CollectionChanged += (_, _) => OnPropertyChanged(nameof(CanStart));
    }

    partial void OnSelectedResizeModeChanged(ResizeOption value)
    {
        OnPropertyChanged(nameof(IsResizeEnabled));
    }

    partial void OnIsProcessingChanged(bool value)
    {
        OnPropertyChanged(nameof(CanStart));
    }

    public void AddPaths(IEnumerable<string> paths)
    {
        var existing = new HashSet<string>(Files.Select(f => f.InputPath), StringComparer.OrdinalIgnoreCase);
        var addedCount = 0;

        foreach (var filePath in ImageConversionService.ExpandPaths(paths))
        {
            if (existing.Add(filePath))
            {
                Files.Add(new ImageFileItem(filePath, SelectedFormat.Format));
                addedCount++;
            }
        }

        StatusMessage = addedCount > 0
            ? $"Added {addedCount} image(s). Total: {Files.Count}."
            : "No new supported images found (JPG, PNG, WebP, HEIC).";
    }

    [RelayCommand]
    private void AddFiles()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select Images",
            Multiselect = true,
            Filter = "Supported Images|*.jpg;*.jpeg;*.png;*.webp;*.heic;*.heif|All Files|*.*"
        };

        if (dialog.ShowDialog() == true)
        {
            AddPaths(dialog.FileNames);
        }
    }

    [RelayCommand]
    private void AddFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Select Folder Containing Images"
        };

        if (dialog.ShowDialog() == true)
        {
            AddPaths([dialog.FolderName]);
        }
    }

    [RelayCommand]
    private void BrowseOutputFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Select Output Folder"
        };

        if (dialog.ShowDialog() == true)
        {
            OutputDirectory = dialog.FolderName;
        }
    }

    [RelayCommand]
    private void ResetOutputToDownloads()
    {
        OutputDirectory = DefaultDownloadsDirectory;
    }

    [RelayCommand]
    private void RemoveItem(ImageFileItem? item)
    {
        if (IsProcessing || item is null)
        {
            return;
        }

        Files.Remove(item);
        StatusMessage = $"Removed {item.FileName}. Remaining: {Files.Count}.";
    }

    [RelayCommand]
    private void ClearList()
    {
        if (IsProcessing)
        {
            return;
        }

        Files.Clear();
        ProgressValue = 0;
        ProgressMax = 1;
        StatusMessage = "Cleared image list.";
    }

    [RelayCommand]
    private async Task ConvertSingleItemAsync(ImageFileItem? item)
    {
        if (item is null || IsProcessing)
        {
            return;
        }

        var targetDir = string.IsNullOrWhiteSpace(OutputDirectory)
            ? DefaultDownloadsDirectory
            : OutputDirectory.Trim();

        item.Status = "Converting...";
        var options = new ImageConversionOptions(
            item.SelectedFormat,
            Quality,
            ImageResizeMode.None,
            null,
            null,
            targetDir);

        try
        {
            var output = await Task.Run(() => _conversionService.ConvertSingleFile(item.InputPath, options));
            item.OutputPath = output;
            item.Status = "Done";
            StatusMessage = $"Converted {item.FileName} -> {Path.GetFileName(output)}";
        }
        catch (Exception ex)
        {
            item.Status = $"Error: {ex.Message}";
            StatusMessage = $"Failed to convert {item.FileName}: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task StartConversionAsync()
    {
        if (IsProcessing || Files.Count == 0)
        {
            return;
        }

        var targetDir = string.IsNullOrWhiteSpace(OutputDirectory)
            ? DefaultDownloadsDirectory
            : OutputDirectory.Trim();

        foreach (var item in Files)
        {
            item.SelectedFormat = SelectedFormat.Format;
            item.Status = "Pending";
            item.OutputPath = string.Empty;
        }

        var options = new ImageConversionOptions(
            SelectedFormat.Format,
            Quality,
            ImageResizeMode.None,
            null,
            null,
            targetDir);

        IsProcessing = true;
        ProgressValue = 0;
        ProgressMax = Files.Count;
        StatusMessage = $"Converting 0/{Files.Count} images...";

        _cts = new CancellationTokenSource();
        var itemLookup = Files.ToDictionary(f => f.InputPath, StringComparer.OrdinalIgnoreCase);

        var progress = new Progress<BatchProgressReport>(report =>
        {
            ProgressValue = report.CompletedCount;
            StatusMessage = $"Processing {report.CompletedCount}/{report.TotalCount} images...";

            if (itemLookup.TryGetValue(report.InputPath, out var item))
            {
                item.Status = report.StatusText;
                if (!string.IsNullOrEmpty(report.OutputPath))
                {
                    item.OutputPath = report.OutputPath;
                }
            }
        });

        try
        {
            var inputPaths = Files.Select(f => f.InputPath).ToList();
            await _conversionService.ConvertBatchAsync(inputPaths, options, progress, _cts.Token);
            StatusMessage = $"Completed converting {Files.Count} image(s) to {SelectedFormat.DisplayName}.";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = $"Cancelled ({ProgressValue}/{Files.Count} processed).";
        }
        finally
        {
            IsProcessing = false;
            _cts.Dispose();
            _cts = null;
        }
    }

    [RelayCommand]
    private void CancelConversion()
    {
        if (IsProcessing && _cts is not null)
        {
            StatusMessage = "Cancelling...";
            _cts.Cancel();
        }
    }

    [RelayCommand]
    private void OpenOutputFile(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            StatusMessage = "Output file not found.";
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = filePath,
            UseShellExecute = true
        });
    }

    [RelayCommand]
    private void OpenContainingFolder(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            StatusMessage = "Output file not found.";
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"/select,\"{filePath}\"",
            UseShellExecute = true
        });
    }
}
