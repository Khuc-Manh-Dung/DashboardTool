using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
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

    public IReadOnlyList<FormatOption> AvailableFormats { get; } =
    [
        new(TargetImageFormat.Jpg, "JPG (.jpg)"),
        new(TargetImageFormat.Png, "PNG (.png)"),
        new(TargetImageFormat.Webp, "WebP (.webp)")
    ];

    public IReadOnlyList<ResizeOption> AvailableResizeModes { get; } =
    [
        new(ImageResizeMode.None, "Giữ nguyên kích thước"),
        new(ImageResizeMode.KeepAspectRatio, "Thu gọn / phóng to giữ tỷ lệ"),
        new(ImageResizeMode.Exact, "Kích thước cố định (Rộng x Cao)")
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
    private string _outputDirectory = string.Empty;

    [ObservableProperty]
    private bool _isProcessing;

    [ObservableProperty]
    private int _progressValue;

    [ObservableProperty]
    private int _progressMax = 1;

    [ObservableProperty]
    private string _statusMessage = "Kéo thả ảnh hoặc thư mục vào đây để bắt đầu.";

    public bool IsResizeEnabled => SelectedResizeMode.Mode != ImageResizeMode.None;
    public bool CanStart => !IsProcessing && Files.Count > 0;

    public ImageConverterViewModel()
    {
        _selectedFormat = AvailableFormats[2]; // WebP default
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
                Files.Add(new ImageFileItem(filePath));
                addedCount++;
            }
        }

        StatusMessage = addedCount > 0
            ? $"Đã thêm {addedCount} ảnh. Tổng cộng: {Files.Count} ảnh."
            : "Không tìm thấy ảnh hợp lệ mới (hỗ trợ JPG, PNG, WebP, HEIC).";
    }

    [RelayCommand]
    private void AddFiles()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Chọn tệp ảnh",
            Multiselect = true,
            Filter = "Tệp ảnh hỗ trợ|*.jpg;*.jpeg;*.png;*.webp;*.heic;*.heif|Tất cả tệp|*.*"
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
            Title = "Chọn thư mục chứa ảnh"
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
            Title = "Chọn thư mục lưu ảnh đầu ra"
        };

        if (dialog.ShowDialog() == true)
        {
            OutputDirectory = dialog.FolderName;
        }
    }

    [RelayCommand]
    private void ClearOutputFolder()
    {
        OutputDirectory = string.Empty;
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
        StatusMessage = "Đã xóa danh sách ảnh.";
    }

    [RelayCommand]
    private async Task StartConversionAsync()
    {
        if (IsProcessing || Files.Count == 0)
        {
            return;
        }

        uint? width = uint.TryParse(TargetWidthText.Trim(), out var w) && w > 0 ? w : null;
        uint? height = uint.TryParse(TargetHeightText.Trim(), out var h) && h > 0 ? h : null;

        if (SelectedResizeMode.Mode != ImageResizeMode.None && width is null && height is null)
        {
            StatusMessage = "Vui lòng nhập chiều rộng hoặc chiều cao hợp lệ (> 0).";
            return;
        }

        foreach (var item in Files)
        {
            item.Status = "Chờ xử lý";
            item.OutputPath = string.Empty;
        }

        var options = new ImageConversionOptions(
            SelectedFormat.Format,
            Quality,
            SelectedResizeMode.Mode,
            width,
            height,
            string.IsNullOrWhiteSpace(OutputDirectory) ? null : OutputDirectory.Trim());

        IsProcessing = true;
        ProgressValue = 0;
        ProgressMax = Files.Count;
        StatusMessage = $"Đang chuyển đổi 0/{Files.Count} ảnh...";

        _cts = new CancellationTokenSource();
        var itemLookup = Files.ToDictionary(f => f.InputPath, StringComparer.OrdinalIgnoreCase);

        var progress = new Progress<BatchProgressReport>(report =>
        {
            ProgressValue = report.CompletedCount;
            StatusMessage = $"Đang xử lý {report.CompletedCount}/{report.TotalCount} ảnh...";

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
            StatusMessage = $"Hoàn thành chuyển đổi {Files.Count} ảnh.";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = $"Đã hủy chuyển đổi ({ProgressValue}/{Files.Count} ảnh đã xử lý).";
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
            StatusMessage = "Đang hủy tác vụ...";
            _cts.Cancel();
        }
    }
}
