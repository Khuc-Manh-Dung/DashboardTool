using System.IO;
using System.Runtime.InteropServices;
using DashboardTool.Core.Helpers;
using DashboardTool.Plugin.PdfTools.Interfaces;
using Microsoft.Win32;

namespace DashboardTool.Plugin.PdfTools.Services;

/// <summary>
/// Converts PDF to Word (.docx) using locally installed Microsoft Word via COM automation.
/// </summary>
public sealed class WordComPdfToWordConverter : IPdfToWordConverter
{
    private const int WdFormatXmlDocument = 16;
    private const int WdAlertsNone = 0;

    public string ProviderName => "Microsoft Word (COM)";

    public bool IsAvailable => Type.GetTypeFromProgID("Word.Application") is not null;

    public string UnavailableReason =>
        "Máy chưa cài đặt Microsoft Word (hoặc không tìm thấy Word COM 'Word.Application'). Vui lòng cài Microsoft Office Word để sử dụng tính năng chuyển PDF sang Word.";

    public Task<string> ConvertToWordAsync(
        string pdfPath,
        string? outputDocxPath = null,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(pdfPath))
        {
            throw new FileNotFoundException("Không tìm thấy tệp PDF nguồn.", pdfPath);
        }

        var wordType = Type.GetTypeFromProgID("Word.Application");
        if (wordType is null)
        {
            throw new InvalidOperationException(UnavailableReason);
        }

        var desiredOutput = string.IsNullOrWhiteSpace(outputDocxPath)
            ? Path.Combine(
                Path.GetDirectoryName(pdfPath) ?? Environment.CurrentDirectory,
                Path.GetFileNameWithoutExtension(pdfPath) + ".docx")
            : outputDocxPath;

        var uniqueOutput = FilePathHelper.GetUniqueFilePath(desiredOutput);
        var outDir = Path.GetDirectoryName(uniqueOutput);
        if (!string.IsNullOrEmpty(outDir))
        {
            Directory.CreateDirectory(outDir);
        }

        var tcs = new TaskCompletionSource<string>();

        var thread = new Thread(() =>
        {
            dynamic? wordApp = null;
            dynamic? doc = null;

            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                SuppressPdfReflowWarningInRegistry();

                wordApp = Activator.CreateInstance(wordType)
                    ?? throw new InvalidOperationException("Không thể khởi tạo Microsoft Word.");

                wordApp.Visible = false;
                wordApp.DisplayAlerts = WdAlertsNone;

                cancellationToken.ThrowIfCancellationRequested();

                doc = wordApp.Documents.Open(
                    FileName: Path.GetFullPath(pdfPath),
                    ConfirmConversions: false,
                    ReadOnly: true);

                cancellationToken.ThrowIfCancellationRequested();

                doc.SaveAs2(FileName: Path.GetFullPath(uniqueOutput), FileFormat: WdFormatXmlDocument);
                tcs.TrySetResult(uniqueOutput);
            }
            catch (OperationCanceledException oce)
            {
                tcs.TrySetCanceled(oce.CancellationToken);
            }
            catch (Exception ex)
            {
                tcs.TrySetException(new InvalidOperationException($"Chuyển đổi thất bại qua Word COM: {ex.Message}", ex));
            }
            finally
            {
                try
                {
                    if (doc is not null)
                    {
                        doc.Close(SaveChanges: false);
                        Marshal.FinalReleaseComObject(doc);
                    }
                }
                catch
                {
                    // Ignore cleanup failure
                }

                try
                {
                    if (wordApp is not null)
                    {
                        wordApp.Quit(SaveChanges: false);
                        Marshal.FinalReleaseComObject(wordApp);
                    }
                }
                catch
                {
                    // Ignore cleanup failure
                }
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();

        return tcs.Task;
    }

    private static void SuppressPdfReflowWarningInRegistry()
    {
        try
        {
            using var officeKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Office");
            if (officeKey is not null)
            {
                foreach (var versionSubKey in officeKey.GetSubKeyNames())
                {
                    if (!char.IsDigit(versionSubKey[0]))
                    {
                        continue;
                    }

                    using var wordOptions = Registry.CurrentUser.CreateSubKey(
                        $@"Software\Microsoft\Office\{versionSubKey}\Word\Options");
                    wordOptions?.SetValue("DisableConvertPdfWarning", 1, RegistryValueKind.DWord);
                }
            }
        }
        catch
        {
            // Ignore registry failure; Word will still convert normally
        }
    }
}
