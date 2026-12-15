namespace DashboardTool.Plugin.DiskHealth.Models;

public sealed record SmartctlDeviceEntry(
    string Name,
    string? Type);

public sealed record SmartAttributeItem(
    string Id,
    string Name,
    string Current,
    string Worst,
    string Threshold,
    string RawValue,
    string Status);

public sealed record DiskDriveHealth(
    string DeviceName,
    string Model,
    string SerialNumber,
    string FirmwareVersion,
    string Capacity,
    string InterfaceType,
    string HealthStatus,
    string HealthPercentageText,
    bool? IsHealthy,
    string TemperatureText,
    int? TemperatureCelsius,
    string PowerOnHoursText,
    string PowerOnCountText,
    string TotalHostReadsText,
    string TotalHostWritesText,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<SmartAttributeItem> Attributes)
{
    public bool HasWarnings => Warnings.Count > 0;
    public bool HasAtaThresholds => Attributes.Any(a => a.Current != "-");
    public string WarningsSummary => Warnings.Count == 0
        ? "Không có cảnh báo bất thường."
        : string.Join(Environment.NewLine, Warnings);
}

public sealed record DiskScanResult(
    bool IsSmartctlAvailable,
    string? SmartctlPath,
    bool IsAdministrator,
    string? WarningBanner,
    IReadOnlyList<DiskDriveHealth> Drives);
