using DashboardTool.Plugin.SystemInfo.Models;
using DashboardTool.Plugin.SystemInfo.Services;
using Xunit;

namespace DashboardTool.Plugin.SystemInfo.Tests;

public sealed class SystemInfoFormatterTests
{
    [Theory]
    [InlineData(null, "Không có")]
    [InlineData("", "Không có")]
    [InlineData("   ", "Không có")]
    [InlineData("  AMD Ryzen 7  ", "AMD Ryzen 7")]
    public void Normalize_HandlesMissingAndValidValues(string? input, string expected)
    {
        Assert.Equal(expected, SystemInfoFormatter.Normalize(input));
    }

    [Fact]
    public void FormatBytesToGb_ReturnsUnavailableForZeroOrNull()
    {
        Assert.Equal("Không có", SystemInfoFormatter.FormatBytesToGb(null));
        Assert.Equal("Không có", SystemInfoFormatter.FormatBytesToGb(0));
        Assert.Equal("16.00 GB", SystemInfoFormatter.FormatBytesToGb(16UL * 1024 * 1024 * 1024));
    }

    [Fact]
    public void BuildTextReport_UsesUnavailableTextWhenHardwareListsAreEmpty()
    {
        var snapshot = new SystemInfoSnapshot(
            new DateTime(2026, 12, 15, 9, 30, 0),
            IsAdministrator: false,
            IsPawnIoDetected: false,
            SensorWarningMessage: "Cần quyền admin",
            OperatingSystem: "Windows 11",
            MachineName: "PC-TEST",
            Cpu: new CpuInfo("Intel Core i5", "GenuineIntel", "6 nhân / 12 luồng", "4200 MHz", ""),
            Motherboard: new MotherboardInfo("ASUS", "PRIME B660M", "1001"),
            TotalRam: "Không có",
            RamModules: [],
            Gpus: [],
            Temperatures: []);

        var report = SystemInfoFormatter.BuildTextReport(snapshot);

        Assert.Contains("PC-TEST", report);
        Assert.Contains("Intel Core i5", report);
        Assert.Contains("Nhiệt độ     : Không có", report);
        Assert.Contains("[GPU]\r\n  Không có", report);
    }
}
