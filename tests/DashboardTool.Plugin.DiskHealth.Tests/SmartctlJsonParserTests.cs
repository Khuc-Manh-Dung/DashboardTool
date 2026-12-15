using DashboardTool.Plugin.DiskHealth.Services;
using Xunit;

namespace DashboardTool.Plugin.DiskHealth.Tests;

public sealed class SmartctlJsonParserTests
{
    [Fact]
    public void ParseScanDevices_ReturnsAllDetectedDevices()
    {
        const string scanJson = """
        {
          "devices": [
            { "name": "/dev/sda", "type": "sat" },
            { "name": "/dev/nvme0", "type": "nvme" }
          ]
        }
        """;

        var devices = SmartctlJsonParser.ParseScanDevices(scanJson);

        Assert.Equal(2, devices.Count);
        Assert.Equal("/dev/sda", devices[0].Name);
        Assert.Equal("sat", devices[0].Type);
        Assert.Equal("/dev/nvme0", devices[1].Name);
    }

    [Fact]
    public void ParseDriveInfo_AtaJson_ExtractsHealthAndFlagsBadSectors()
    {
        const string ataJson = """
        {
          "device": { "name": "/dev/sda", "protocol": "ATA" },
          "model_name": "Samsung SSD 870 EVO 1TB",
          "serial_number": "S625NX0R",
          "user_capacity": { "bytes": 1000204886016 },
          "smart_status": { "passed": true },
          "temperature": { "current": 36 },
          "power_on_time": { "hours": 1250 },
          "ata_smart_attributes": {
            "table": [
              {
                "id": 5,
                "name": "Reallocated_Sector_Ct",
                "value": 99,
                "worst": 99,
                "thresh": 10,
                "raw": { "value": 3, "string": "3" }
              }
            ]
          }
        }
        """;

        var drive = SmartctlJsonParser.ParseDriveInfo("/dev/sda", ataJson);

        Assert.Equal("Samsung SSD 870 EVO 1TB", drive.Model);
        Assert.Equal("Tốt (PASSED)", drive.HealthStatus);
        Assert.Equal("36 °C", drive.TemperatureText);
        Assert.Equal("1,250 giờ", drive.PowerOnHoursText);
        Assert.Single(drive.Attributes);
        Assert.Equal("Cảnh báo", drive.Attributes[0].Status);
        Assert.True(drive.HasWarnings);
        Assert.Contains(drive.Warnings, w => w.Contains("Reallocated_Sector_Ct"));
    }

    [Fact]
    public void ParseDriveInfo_NvmeJson_ExtractsWarningsAndNvmeTable()
    {
        const string nvmeJson = """
        {
          "device": { "name": "/dev/nvme0", "protocol": "NVMe" },
          "model_name": "WD Black SN850X",
          "serial_number": "WDS100T2X0E",
          "user_capacity": { "bytes": 1000204886016 },
          "smart_status": { "passed": false },
          "temperature": { "current": 68 },
          "power_on_time": { "hours": 400 },
          "nvme_smart_health_information_log": {
            "critical_warning": 1,
            "available_spare": 80,
            "percentage_used": 95,
            "power_on_hours": 400,
            "power_cycles": 120,
            "unsafe_shutdowns": 5,
            "media_errors": 2
          }
        }
        """;

        var drive = SmartctlJsonParser.ParseDriveInfo("/dev/nvme0", nvmeJson);

        Assert.Equal("Cảnh báo lỗi (FAILED)", drive.HealthStatus);
        Assert.False(drive.IsHealthy);
        Assert.True(drive.Attributes.Count >= 7);
        Assert.Contains(drive.Warnings, w => w.Contains("FAILED"));
        Assert.Contains(drive.Warnings, w => w.Contains("68 °C"));
        Assert.Contains(drive.Warnings, w => w.Contains("Media Errors"));
    }
}
