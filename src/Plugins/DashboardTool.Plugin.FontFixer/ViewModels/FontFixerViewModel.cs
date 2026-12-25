using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DashboardTool.Core.Services;
using DashboardTool.Plugin.FontFixer.Services;
using DashboardTool.VietnameseEncoding;
using DashboardTool.VietnameseEncoding.Models;
using Microsoft.Win32;

namespace DashboardTool.Plugin.FontFixer.ViewModels;

public sealed record EncodingOption(VietnameseEncodingType Encoding, string DisplayName);
public sealed record ConvertedOfficeFileItem(string ConvertedAt, string FileName, string OutputPath);

public sealed partial class FontFixerViewModel : ObservableObject
{
    private readonly VietnameseEncodingConverter _converter = new();
    private readonly OfficeFontFixerService _officeService = new();

    public IReadOnlyList<EncodingOption> EncodingOptions { get; } =
    [
        new(VietnameseEncodingType.AutoDetect, AppLanguageManager.T("Auto-detect (suggested)", "Tự nhận diện (gợi ý)")),
        new(VietnameseEncodingType.Tcvn3, "TCVN3 (ABC)"),
        new(VietnameseEncodingType.VniWindows, "VNI Windows"),
        new(VietnameseEncodingType.UnicodeDecomposed, AppLanguageManager.T("Unicode Decomposed (NFD)", "Unicode tổ hợp (NFD)")),
        new(VietnameseEncodingType.Utf8AsWindows1252, AppLanguageManager.T("UTF-8 misread as Windows-1252", "UTF-8 bị đọc nhầm Windows-1252")),
        new(VietnameseEncodingType.UnicodeComposed, AppLanguageManager.T("Unicode Composed (NFC)", "Unicode dựng sẵn (NFC)"))
    ];

    [ObservableProperty]
    private string _inputText = string.Empty;

    [ObservableProperty]
    private string _outputText = string.Empty;

    [ObservableProperty]
    private EncodingOption _selectedEncoding;

    [ObservableProperty]
    private bool _convertToUpperCase;

    [ObservableProperty]
    private string _detectedHint = string.Empty;

    [ObservableProperty]
    private bool _hasWarning;

    [ObservableProperty]
    private string _warningMessage = string.Empty;

    [ObservableProperty]
    private string _statusMessage = AppLanguageManager.T(
        "Paste or enter text, select the source encoding, then click Convert.",
        "Dán hoặc nhập văn bản, chọn bảng mã nguồn rồi bấm Chuyển đổi.");

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _inputFilePath = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLastConvertedFile))]
    private string _lastConvertedFilePath = string.Empty;

    public bool HasLastConvertedFile => !string.IsNullOrWhiteSpace(LastConvertedFilePath) && File.Exists(LastConvertedFilePath);
    public ObservableCollection<ConvertedOfficeFileItem> ConvertedFiles { get; } = [];
    public string ConvertedFilesTitle => AppLanguageManager.T("Converted Files", "Danh sách tệp đã sửa font");

    public string FileSectionTitle => AppLanguageManager.T("Convert Word / Excel File", "Chuyển đổi tệp Word / Excel");
    public string SelectFileButtonText => AppLanguageManager.T("Select File...", "Chọn tệp...");
    public string ConvertFileButtonText => AppLanguageManager.T("Convert File", "Chuyển đổi tệp");
    public string OpenFileButtonText => AppLanguageManager.T("Open", "Mở tệp");
    public string OpenFolderButtonText => AppLanguageManager.T("Folder", "Thư mục");

    public string SourceEncodingLabel => AppLanguageManager.T("Source Encoding", "Bảng mã nguồn");
    public string InputLabel => AppLanguageManager.T("Input Text", "Văn bản nguồn");
    public string OutputLabel => AppLanguageManager.T("Converted Result (Preview)", "Kết quả sau chuyển đổi (Xem trước)");
    public string UpperCaseOptionText => AppLanguageManager.T("Convert to UPPERCASE (.VnXXXH)", "Chuyển thành chữ HOA (.VnXXXH)");
    public string UpperCaseTooltip => AppLanguageManager.T(
        "Enable only when the source text uses uppercase TCVN3 fonts (.VnTimeH, .VnArialH...)",
        "Chỉ bật khi văn bản gốc dùng font chữ HOA TCVN3 (.VnTimeH, .VnArialH...)");
    public string PasteButtonText => AppLanguageManager.T("Paste from Clipboard", "Dán từ clipboard");
    public string PasteShortText => AppLanguageManager.T("Paste", "Dán");
    public string ConvertButtonText => AppLanguageManager.T("Convert", "Chuyển đổi");
    public string CopyButtonText => AppLanguageManager.T("Copy Result", "Sao chép kết quả");
    public string CopyShortText => AppLanguageManager.T("Copy", "Sao chép");
    public string ClearButtonText => AppLanguageManager.T("Clear", "Xóa");
    public string WarningTitle => AppLanguageManager.T("Conversion Notice", "Lưu ý chuyển đổi");
    public string TextTabText => AppLanguageManager.T("Text", "Văn bản");
    public string FileTabText => AppLanguageManager.T("Word / Excel File", "Tệp Word / Excel");
    public string InputPlaceholder => AppLanguageManager.T(
        "Paste or type garbled Vietnamese text here...",
        "Dán hoặc nhập văn bản bị lỗi font vào đây...");
    public string OutputPlaceholder => AppLanguageManager.T(
        "The converted result will appear here...",
        "Kết quả sau khi chuyển đổi sẽ hiển thị tại đây...");
    public string FileCardTitle => AppLanguageManager.T(
        "Select Word / Excel file to fix encoding",
        "Chọn tệp Word / Excel cần sửa font");
    public string FileCardSubtitle => AppLanguageManager.T(
        "Supports .docx, .doc, .xlsx, .xls — creates a new file without overwriting the original.",
        "Hỗ trợ .docx, .doc, .xlsx, .xls — tự động tạo tệp mới, không ghi đè tệp gốc.");
    public string FilePathLabel => AppLanguageManager.T("Source file path", "Đường dẫn tệp nguồn");
    public string FilePathPlaceholder => AppLanguageManager.T(
        "Select a .docx, .doc, .xlsx or .xls file...",
        "Chọn tệp .docx, .doc, .xlsx hoặc .xls...");
    public string AutoUpperHint => AppLanguageManager.T(
        "Automatically detects uppercase TCVN3 fonts (.VnXXXH) per segment.",
        "Tự động nhận diện font chữ HOA (.VnXXXH) theo từng đoạn.");
    public string OpenTooltip => AppLanguageManager.T("Open fixed file", "Mở tệp đã sửa font");
    public string FolderTooltip => AppLanguageManager.T("Open containing folder", "Mở thư mục chứa tệp");
    public string RemoveTooltip => AppLanguageManager.T("Remove from list", "Xóa khỏi danh sách");
    public string TimeHeader => AppLanguageManager.T("Time", "Thời gian");
    public string FileNameHeader => AppLanguageManager.T("File Name", "Tên tệp");
    public string OutputPathHeader => AppLanguageManager.T("Output Path", "Đường dẫn xuất");
    public string ActionsHeader => AppLanguageManager.T("Actions", "Thao tác");

    public FontFixerViewModel()
    {
        _selectedEncoding = EncodingOptions[0];
    }

    partial void OnInputTextChanged(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            DetectedHint = string.Empty;
            return;
        }

        // Light suggestion only; never overrides user's chosen encoding
        var suggested = value.Length > 200_000
            ? VietnameseEncodingDetector.Detect(value[..200_000])
            : VietnameseEncodingDetector.Detect(value);

        DetectedHint = AppLanguageManager.T(
            $"Suggested: {FormatEncodingName(suggested)}",
            $"Gợi ý nhận diện: {FormatEncodingName(suggested)}");
    }

    [RelayCommand]
    private void PasteFromClipboard()
    {
        try
        {
            if (Clipboard.ContainsText())
            {
                InputText = Clipboard.GetText();
                StatusMessage = AppLanguageManager.T(
                    $"Pasted {InputText.Length:N0} characters from clipboard.",
                    $"Đã dán {InputText.Length:N0} ký tự từ clipboard.");
            }
            else
            {
                StatusMessage = AppLanguageManager.T(
                    "Clipboard does not contain text.",
                    "Clipboard không có dữ liệu văn bản.");
            }
        }
        catch (Exception ex)
        {
            StatusMessage = AppLanguageManager.T(
                $"Could not read clipboard: {ex.Message}",
                $"Không thể đọc clipboard: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task ConvertAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (string.IsNullOrEmpty(InputText))
        {
            OutputText = string.Empty;
            HasWarning = false;
            WarningMessage = string.Empty;
            StatusMessage = AppLanguageManager.T(
                "Please enter or paste text to convert.",
                "Vui lòng nhập hoặc dán văn bản cần chuyển đổi.");
            return;
        }

        IsBusy = true;
        StatusMessage = AppLanguageManager.T("Converting text...", "Đang chuyển đổi văn bản...");

        try
        {
            var textSnapshot = InputText;
            var encodingSnapshot = SelectedEncoding.Encoding;
            var upperSnapshot = ConvertToUpperCase;

            var result = await _converter.ConvertAsync(textSnapshot, encodingSnapshot, upperSnapshot);

            OutputText = result.OutputText;
            DetectedHint = AppLanguageManager.T(
                $"Suggested: {FormatEncodingName(result.DetectedEncoding)}",
                $"Gợi ý nhận diện: {FormatEncodingName(result.DetectedEncoding)}");

            HasWarning = !string.IsNullOrWhiteSpace(result.WarningMessage);
            WarningMessage = result.WarningMessage ?? string.Empty;

            StatusMessage = result.Changed
                ? AppLanguageManager.T(
                    $"Converted using {FormatEncodingName(result.AppliedEncoding)} ({result.OutputText.Length:N0} chars).",
                    $"Đã chuyển đổi theo bảng mã {FormatEncodingName(result.AppliedEncoding)} ({result.OutputText.Length:N0} ký tự).")
                : AppLanguageManager.T(
                    $"No changes needed ({FormatEncodingName(result.AppliedEncoding)}).",
                    $"Văn bản không cần thay đổi ({FormatEncodingName(result.AppliedEncoding)}).");
        }
        catch (Exception ex)
        {
            HasWarning = true;
            WarningMessage = AppLanguageManager.T(
                $"Conversion error: {ex.Message}",
                $"Lỗi khi chuyển đổi: {ex.Message}");
            StatusMessage = AppLanguageManager.T("Conversion failed.", "Chuyển đổi thất bại.");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void CopyOutput()
    {
        if (string.IsNullOrEmpty(OutputText))
        {
            StatusMessage = AppLanguageManager.T(
                "There is no converted result to copy.",
                "Chưa có kết quả để sao chép.");
            return;
        }

        try
        {
            Clipboard.SetText(OutputText);
            StatusMessage = AppLanguageManager.T(
                $"Copied {OutputText.Length:N0} characters to clipboard.",
                $"Đã sao chép {OutputText.Length:N0} ký tự vào clipboard.");
        }
        catch (Exception ex)
        {
            StatusMessage = AppLanguageManager.T(
                $"Could not copy to clipboard: {ex.Message}",
                $"Không thể sao chép vào clipboard: {ex.Message}");
        }
    }

    [RelayCommand]
    private void Clear()
    {
        InputText = string.Empty;
        OutputText = string.Empty;
        DetectedHint = string.Empty;
        HasWarning = false;
        WarningMessage = string.Empty;
        StatusMessage = AppLanguageManager.T("Cleared.", "Đã xóa nội dung.");
    }

    [RelayCommand]
    private void BrowseOfficeFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = AppLanguageManager.T("Select Word (.docx, .doc) or Excel (.xlsx, .xls) file", "Chọn tệp Word (.docx, .doc) hoặc Excel (.xlsx, .xls)"),
            Filter = "Word / Excel (*.docx;*.doc;*.xlsx;*.xls)|*.docx;*.doc;*.xlsx;*.xls|Word (*.docx;*.doc)|*.docx;*.doc|Excel (*.xlsx;*.xls)|*.xlsx;*.xls"
        };

        if (dialog.ShowDialog() == true)
        {
            InputFilePath = dialog.FileName;
            LastConvertedFilePath = string.Empty;
            StatusMessage = AppLanguageManager.T(
                $"Selected file: {Path.GetFileName(dialog.FileName)} (original file will not be overwritten).",
                $"Đã chọn tệp: {Path.GetFileName(dialog.FileName)} (không ghi đè tệp gốc).");
        }
    }

    [RelayCommand]
    private async Task ConvertOfficeFileAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(InputFilePath) || !File.Exists(InputFilePath))
        {
            StatusMessage = AppLanguageManager.T(
                "Please select a valid .docx, .doc, .xlsx, or .xls file.",
                "Vui lòng chọn một tệp .docx, .doc, .xlsx hoặc .xls hợp lệ.");
            return;
        }

        IsBusy = true;
        HasWarning = false;
        WarningMessage = string.Empty;
        StatusMessage = AppLanguageManager.T("Converting Office file...", "Đang chuyển đổi tệp Word / Excel...");

        try
        {
            var result = await _officeService.ConvertFileAsync(
                InputFilePath,
                SelectedEncoding.Encoding,
                ConvertToUpperCase);

            LastConvertedFilePath = result.OutputPath;
            ConvertedFiles.Insert(0, new ConvertedOfficeFileItem(
                DateTime.Now.ToString("HH:mm:ss"),
                Path.GetFileName(result.OutputPath),
                result.OutputPath));
            HasWarning = !string.IsNullOrWhiteSpace(result.WarningMessage);
            WarningMessage = result.WarningMessage ?? string.Empty;

            StatusMessage = AppLanguageManager.T(
                $"Saved: {result.OutputPath} ({result.ChangedItemCount} text items, {result.UpdatedFontCount} fonts updated).",
                $"Đã lưu tệp mới: {result.OutputPath} ({result.ChangedItemCount} mục chữ, {result.UpdatedFontCount} font được cập nhật).");
        }
        catch (Exception ex)
        {
            HasWarning = true;
            WarningMessage = AppLanguageManager.T(
                $"Could not convert file: {ex.Message}",
                $"Không thể chuyển đổi tệp: {ex.Message}");
            StatusMessage = AppLanguageManager.T("File conversion failed.", "Chuyển đổi tệp thất bại.");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void OpenConvertedFile() => OpenFileByPath(LastConvertedFilePath);

    [RelayCommand]
    private void OpenConvertedFolder() => OpenFolderByPath(LastConvertedFilePath);

    [RelayCommand]
    private void OpenConvertedFileItem(string? outputPath) => OpenFileByPath(outputPath);

    [RelayCommand]
    private void OpenConvertedFolderItem(string? outputPath) => OpenFolderByPath(outputPath);

    [RelayCommand]
    private void RemoveConvertedFileItem(ConvertedOfficeFileItem? item)
    {
        if (item is not null)
        {
            ConvertedFiles.Remove(item);
        }
    }

    private void OpenFileByPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            StatusMessage = AppLanguageManager.T(
                "Converted file no longer exists.",
                "Tệp đã chuyển đổi không còn tồn tại.");
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            StatusMessage = AppLanguageManager.T(
                $"Could not open file: {ex.Message}",
                $"Không thể mở tệp: {ex.Message}");
        }
    }

    private void OpenFolderByPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            StatusMessage = AppLanguageManager.T(
                "Converted file no longer exists.",
                "Tệp đã chuyển đổi không còn tồn tại.");
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            StatusMessage = AppLanguageManager.T(
                $"Could not open folder: {ex.Message}",
                $"Không thể mở thư mục: {ex.Message}");
        }
    }

    private static string FormatEncodingName(VietnameseEncodingType encoding) => encoding switch
    {
        VietnameseEncodingType.UnicodeComposed => AppLanguageManager.T("Unicode Composed (NFC)", "Unicode dựng sẵn (NFC)"),
        VietnameseEncodingType.UnicodeDecomposed => AppLanguageManager.T("Unicode Decomposed (NFD)", "Unicode tổ hợp (NFD)"),
        VietnameseEncodingType.Tcvn3 => "TCVN3 (ABC)",
        VietnameseEncodingType.VniWindows => "VNI Windows",
        VietnameseEncodingType.Utf8AsWindows1252 => AppLanguageManager.T("UTF-8 misread as Windows-1252", "UTF-8 đọc nhầm Windows-1252"),
        _ => AppLanguageManager.T("Auto-detect", "Tự nhận diện")
    };
}
