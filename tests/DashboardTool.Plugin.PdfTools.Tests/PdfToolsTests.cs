using System.IO;
using DashboardTool.Plugin.PdfTools.Interfaces;
using DashboardTool.Plugin.PdfTools.Services;
using DashboardTool.Plugin.PdfTools.ViewModels;
using Xunit;

namespace DashboardTool.Plugin.PdfTools.Tests;

public sealed class PdfToolsTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "DashboardToolPdfTests_" + Guid.NewGuid().ToString("N"));

    public PdfToolsTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task ViewModel_WhenWordMissing_ReportsClearMessageWithoutCrashing()
    {
        var fakeConverter = new FakeConverter(isAvailable: false);
        var vm = new PdfToolsViewModel(fakeConverter);

        Assert.True(vm.IsWordMissing);
        await vm.ConvertToWordCommand.ExecuteAsync(null);
        Assert.Equal(fakeConverter.UnavailableReason, vm.StatusMessage);
    }

    [Fact]
    public async Task ViewModel_WhenAvailable_CallsIPdfToWordConverter()
    {
        var inputPdf = Path.Combine(_tempDir, "sample.pdf");
        File.WriteAllText(inputPdf, "%PDF-1.4");
        var expectedOut = Path.Combine(_tempDir, "sample.docx");

        var fakeConverter = new FakeConverter(isAvailable: true, resultPath: expectedOut);
        var vm = new PdfToolsViewModel(fakeConverter)
        {
            WordInputPdf = inputPdf
        };

        await vm.ConvertToWordCommand.ExecuteAsync(null);

        Assert.False(vm.IsWordMissing);
        Assert.Contains(expectedOut, vm.StatusMessage);
    }

    [Fact]
    public async Task WordComConverter_WhenPdfMissing_ThrowsFileNotFoundException()
    {
        var converter = new WordComPdfToWordConverter();

        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            converter.ConvertToWordAsync(Path.Combine(_tempDir, "missing.pdf")));
    }

    [Fact]
    public async Task PdfPigConverter_IsAvailableAndThrowsOnMissingPdf()
    {
        var converter = new PdfPigPdfToWordConverter();
        Assert.True(converter.IsAvailable);

        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            converter.ConvertToWordAsync(Path.Combine(_tempDir, "missing.pdf")));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private sealed class FakeConverter(bool isAvailable, string resultPath = "") : IPdfToWordConverter
    {
        public string ProviderName => "Fake Converter";
        public bool IsAvailable => isAvailable;
        public string UnavailableReason => "Không có Word trên máy.";

        public Task<string> ConvertToWordAsync(string pdfPath, string? outputDocxPath = null, CancellationToken cancellationToken = default)
        {
            if (!isAvailable)
            {
                throw new InvalidOperationException(UnavailableReason);
            }

            return Task.FromResult(resultPath);
        }
    }
}
