using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DashboardTool.Core.Services;
using DashboardTool.Plugin.PdfTools.Interfaces;
using DashboardTool.Plugin.PdfTools.Services;
using Microsoft.Win32;

namespace DashboardTool.Plugin.PdfTools.ViewModels;

public sealed record ConvertedPdfItem(string FileName, string OutputPath, string ConvertedAt);

public sealed partial class PdfToolsViewModel : ObservableObject
{
    private readonly IPdfToWordConverter _pdfToWordConverter;

    public ObservableCollection<ConvertedPdfItem> ConvertedFiles { get; } = [];

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _statusMessage = AppLanguageManager.T("Ready to convert PDF to Word.", "Sẵn sàng chuyển đổi PDF sang Word.");

    [ObservableProperty]
    private bool _isWordMissing;

    [ObservableProperty]
    private string _wordUnavailableMessage = string.Empty;

    [ObservableProperty]
    private string _wordInputPdf = string.Empty;

    [ObservableProperty]
    private string _wordOutputDocx = string.Empty;

    public string ProviderName => _pdfToWordConverter.ProviderName;
    public string WordMissingTitle => AppLanguageManager.T("Microsoft Word Not Found", "Không tìm thấy Microsoft Word");
    public string SourcePdfLabel => AppLanguageManager.T("Source PDF File", "Tệp PDF nguồn");
    public string SourcePdfPlaceholder => AppLanguageManager.T("Select .pdf file...", "Chọn tệp .pdf...");
    public string SelectPdfText => AppLanguageManager.T("Select PDF...", "Chọn PDF...");
    public string OutputWordLabel => AppLanguageManager.T("Output Word File (.docx)", "Tệp Word đầu ra (.docx)");
    public string OutputWordPlaceholder => AppLanguageManager.T(
        "Default: same folder as source PDF (no overwrite)",
        "Mặc định: cùng thư mục với tệp PDF gốc (không ghi đè)");
    public string SaveAsText => AppLanguageManager.T("Save As...", "Lưu tại...");
    public string ConvertText => AppLanguageManager.T("Convert to Word", "Chuyển sang Word");
    public string ConvertedFilesTitle => AppLanguageManager.T("Converted Files", "Danh sách tệp đã chuyển");
    public string OpenText => AppLanguageManager.T("Open", "Mở tệp");
    public string FolderText => AppLanguageManager.T("Folder", "Thư mục");

    public PdfToolsViewModel()
        : this(CreateDefaultConverter())
    {
    }

    private static IPdfToWordConverter CreateDefaultConverter()
    {
        var wordCom = new WordComPdfToWordConverter();
        IPdfToWordConverter textConverter = wordCom.IsAvailable ? wordCom : new PdfPigPdfToWordConverter();
        return new SmartPdfToWordConverter(textConverter, new OcrPdfToWordConverter());
    }

    public PdfToolsViewModel(IPdfToWordConverter pdfToWordConverter)
    {
        _pdfToWordConverter = pdfToWordConverter;
        IsWordMissing = !_pdfToWordConverter.IsAvailable;
        WordUnavailableMessage = _pdfToWordConverter.UnavailableReason;
    }

    [RelayCommand]
    private void BrowseWordInputPdf()
    {
        var dialog = new OpenFileDialog
        {
            Title = AppLanguageManager.T("Select PDF file to convert to Word", "Chọn tệp PDF cần chuyển sang Word"),
            Filter = AppLanguageManager.T("PDF Files (*.pdf)|*.pdf", "Tệp PDF (*.pdf)|*.pdf")
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        WordInputPdf = dialog.FileName;
        WordOutputDocx = Path.Combine(
            Path.GetDirectoryName(dialog.FileName) ?? string.Empty,
            Path.GetFileNameWithoutExtension(dialog.FileName) + ".docx");
    }

    [RelayCommand]
    private void BrowseWordOutputDocx()
    {
        var dialog = new SaveFileDialog
        {
            Title = AppLanguageManager.T("Select output Word (.docx) location", "Chọn vị trí lưu tệp Word (.docx)"),
            Filter = AppLanguageManager.T("Word Files (*.docx)|*.docx", "Tệp Word (*.docx)|*.docx"),
            FileName = string.IsNullOrWhiteSpace(WordInputPdf)
                ? "output.docx"
                : Path.GetFileNameWithoutExtension(WordInputPdf) + ".docx"
        };

        if (dialog.ShowDialog() == true)
        {
            WordOutputDocx = dialog.FileName;
        }
    }

    [RelayCommand]
    private async Task ConvertToWordAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (!_pdfToWordConverter.IsAvailable)
        {
            StatusMessage = _pdfToWordConverter.UnavailableReason;
            return;
        }

        if (string.IsNullOrWhiteSpace(WordInputPdf) || !File.Exists(WordInputPdf))
        {
            StatusMessage = AppLanguageManager.T("Please select a valid PDF file.", "Vui lòng chọn tệp PDF hợp lệ.");
            return;
        }

        IsBusy = true;
        StatusMessage = AppLanguageManager.T("Converting PDF to Word...", "Đang chuyển đổi PDF sang Word...");

        try
        {
            var output = await _pdfToWordConverter.ConvertToWordAsync(
                WordInputPdf,
                string.IsNullOrWhiteSpace(WordOutputDocx) ? null : WordOutputDocx);
            ConvertedFiles.Insert(0, new ConvertedPdfItem(
                Path.GetFileName(output),
                output,
                DateTime.Now.ToString("HH:mm:ss")));
            StatusMessage = AppLanguageManager.T(
                $"Converted successfully: {output}",
                $"Đã chuyển đổi thành công: {output}");
        }
        catch (Exception ex)
        {
            StatusMessage = AppLanguageManager.T(
                $"Conversion error: {ex.Message}",
                $"Lỗi chuyển đổi: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void OpenConvertedFile(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            StatusMessage = AppLanguageManager.T("File not found.", "Không tìm thấy tệp.");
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
            StatusMessage = AppLanguageManager.T("File not found.", "Không tìm thấy tệp.");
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
