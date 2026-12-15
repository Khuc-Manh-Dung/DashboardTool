using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DashboardTool.Plugin.PdfTools.Interfaces;
using DashboardTool.Plugin.PdfTools.Services;
using Microsoft.Win32;

namespace DashboardTool.Plugin.PdfTools.ViewModels;

public sealed partial class PdfToolsViewModel : ObservableObject
{
    private readonly IPdfToWordConverter _pdfToWordConverter;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _statusMessage = "Sẵn sàng chuyển đổi PDF sang Word.";

    [ObservableProperty]
    private bool _isWordMissing;

    [ObservableProperty]
    private string _wordUnavailableMessage = string.Empty;

    [ObservableProperty]
    private string _wordInputPdf = string.Empty;

    [ObservableProperty]
    private string _wordOutputDocx = string.Empty;

    public string ProviderName => _pdfToWordConverter.ProviderName;

    public PdfToolsViewModel()
        : this(CreateDefaultConverter())
    {
    }

    private static IPdfToWordConverter CreateDefaultConverter()
    {
        var wordCom = new WordComPdfToWordConverter();
        return wordCom.IsAvailable ? wordCom : new PdfPigPdfToWordConverter();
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
        if (string.IsNullOrWhiteSpace(WordOutputDocx))
        {
            WordOutputDocx = Path.Combine(
                Path.GetDirectoryName(dialog.FileName) ?? string.Empty,
                Path.GetFileNameWithoutExtension(dialog.FileName) + ".docx");
        }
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
            StatusMessage = $"Chuyển đổi thành công: {output}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Lỗi chuyển Word: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }
}
