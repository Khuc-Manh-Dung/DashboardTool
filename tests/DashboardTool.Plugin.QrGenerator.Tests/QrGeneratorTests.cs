using System.IO;
using System.Text;
using DashboardTool.Plugin.QrGenerator.Models;
using DashboardTool.Plugin.QrGenerator.Services;
using QRCoder;
using Xunit;

namespace DashboardTool.Plugin.QrGenerator.Tests;

public sealed class QrGeneratorTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "DashboardToolQrTests_" + Guid.NewGuid().ToString("N"));

    public QrGeneratorTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void VietQr_Crc16CcittFalse_MatchesStandardTestVector()
    {
        var crc = VietQrPayloadBuilder.ComputeCrc16CcittFalse(Encoding.ASCII.GetBytes("123456789"));
        Assert.Equal("29B1", crc);
    }

    [Fact]
    public void VietQr_StaticPayload_MatchesEmvCoNapasStructureAndValidCrc()
    {
        var payload = VietQrPayloadBuilder.BuildPayload("970436", "0123456789");

        Assert.StartsWith("000201010211", payload);
        Assert.Contains("0010A000000727", payload);
        Assert.Contains("0006970436", payload);
        Assert.Contains("01100123456789", payload);
        Assert.Contains("0208QRIBFTTA", payload);
        Assert.Contains("5303704", payload);
        Assert.Contains("5802VN", payload);

        var dataWithoutCrc = payload[..^4];
        var embeddedCrc = payload[^4..];
        Assert.EndsWith("6304", dataWithoutCrc);
        Assert.Equal(VietQrPayloadBuilder.ComputeCrc16CcittFalse(Encoding.UTF8.GetBytes(dataWithoutCrc)), embeddedCrc);
    }

    [Fact]
    public void VietQr_DynamicPayloadWithAmountAndDescription_UsesTag0112AndTag62()
    {
        var payload = VietQrPayloadBuilder.BuildPayload("970422", "88889999", 150000m, "Thanh toan");

        Assert.StartsWith("000201010212", payload);
        Assert.Contains("5406150000", payload);
        Assert.Contains("62140810Thanh toan", payload);

        var dataWithoutCrc = payload[..^4];
        Assert.Equal(VietQrPayloadBuilder.ComputeCrc16CcittFalse(Encoding.UTF8.GetBytes(dataWithoutCrc)), payload[^4..]);
    }

    [Fact]
    public void QrPayloadBuilder_SupportsWifiEscapingAndVietnameseVCard()
    {
        var wifi = QrPayloadBuilder.BuildWifiPayload("My;Wifi:Home", "pass,1", WifiSecurityType.Wpa);
        Assert.Equal(@"WIFI:T:WPA;S:My\;Wifi\:Home;P:pass\,1;;", wifi);

        var vcard = QrPayloadBuilder.BuildVCardPayload("Nguyễn Văn Ánh", "0901234567", null, "Công ty ABC", null, null, null);
        Assert.Contains("FN;CHARSET=UTF-8:Nguyễn Văn Ánh", vcard);
        Assert.Contains("ORG;CHARSET=UTF-8:Công ty ABC", vcard);
    }

    [Fact]
    public void ColorContrastHelper_FlagsLightForegroundAndAcceptsHighContrast()
    {
        Assert.Null(ColorContrastHelper.GetScanContrastWarning("#000000", "#FFFFFF"));
        Assert.NotNull(ColorContrastHelper.GetScanContrastWarning("#DCDCDC", "#FFFFFF"));
    }

    [Fact]
    public async Task QrRenderService_UpgradesEccWhenLogoPresentAndGeneratesBatchCsv()
    {
        var dummyLogo = Path.Combine(_tempDir, "logo.png");
        File.WriteAllBytes(dummyLogo, [1, 2, 3]);
        Assert.Equal(QRCodeGenerator.ECCLevel.H, QrRenderService.GetEffectiveEccLevel(QRCodeGenerator.ECCLevel.L, dummyLogo));

        var csvPath = Path.Combine(_tempDir, "batch.csv");
        File.WriteAllText(csvPath, "filename,content\nitem_a,\"Xin chào Việt Nam\"\nitem_b,https://example.com\n", Encoding.UTF8);

        var outDir = Path.Combine(_tempDir, "out");
        var renderService = new QrRenderService();
        var options = new QrGenerationOptions(8, "#000000", "#FFFFFF", QRCodeGenerator.ECCLevel.M, null);

        var files = await renderService.GenerateBatchFromCsvAsync(csvPath, outDir, options);

        Assert.Equal(2, files.Count);
        Assert.All(files, f => Assert.True(File.Exists(f)));
    }

    [Theory]
    [InlineData(QrVisualStyle.Square)]
    [InlineData(QrVisualStyle.Dots)]
    [InlineData(QrVisualStyle.Diamond)]
    [InlineData(QrVisualStyle.Fluid)]
    public void QrRenderService_SupportsAllVisualStylesForPngAndSvg(QrVisualStyle style)
    {
        var renderService = new QrRenderService();
        var options = new QrGenerationOptions(10, "#000000", "#FFFFFF", QRCodeGenerator.ECCLevel.M, null, style);

        var png = renderService.RenderPngBytes("https://example.com", options);
        var svg = renderService.RenderSvg("https://example.com", options);

        Assert.NotEmpty(png);
        Assert.Contains("<svg", svg);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
