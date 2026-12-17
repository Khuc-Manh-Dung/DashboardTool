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
    private string _statusMessage = "Ready to convert PDF to Word.";

    [ObservableProperty]
    private bool _isWordMissing;

    [ObservableProperty]
    private string _wordUnavailableMessage = string.Empty;

    [ObservableProperty]
    private string _wordInputPdf = string.Empty;

    [ObservableProperty]
    private string _wordOutputDocx = string.Empty;

    public string ProviderName => _pdfToWordConverter.ProviderName;
    public string SourcePdfLabel => AppLanguageManager.T("Source PDF File", "Tệp PDF nguồn");
    public string SelectPdfText => AppLanguageManager.T("Select PDF...", "Chọn PDF...");
    public string OutputWordLabel => AppLanguageManager.T("Output Word File (.docx)", "Tệp Word đầu ra (.docx)");
    public string SaveAsText => AppLanguageManager.T("Save As...", "Lưu tại...");
    public string ConvertText => AppLanguageManager.T("Convert to Word", "Chuyển sang Word");
    public string ConvertedFilesTitle => AppLanguageManager.T("Converted Files", "Danh sách tệp đã chuyển");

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
            Title = "Chọn tệp PDF cần chuyển sang Word",
            Filter = "Tệp PDF (*.pdf)|*.pdf"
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
            Title = "Chọn vị trí lưu tệp Word (.docx)",
            Filter = "Tệp Word (*.docx)|*.docx",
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
            StatusMessage = "Vui lòng chọn tệp PDF hợp lệ.";
            return;
        }

        IsBusy = true;
        StatusMessage = "Đang chuyển đổi PDF sang Word qua Microsoft Word...";

        try
        {
            var output = await _pdfToWordConverter.ConvertToWordAsync(
                WordInputPdf,
                string.IsNullOrWhiteSpace(WordOutputDocx) ? null : WordOutputDocx);
            ConvertedFiles.Insert(0, new ConvertedPdfItem(
                Path.GetFileName(output),
                output,
                DateTime.Now.ToString("HH:mm:ss")));
            StatusMessage = $"Converted successfully: {output}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Conversion error: {ex.Message}";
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
            StatusMessage = "File not found.";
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
            StatusMessage = "File not found.";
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
