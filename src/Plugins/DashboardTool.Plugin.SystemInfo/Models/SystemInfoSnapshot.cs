namespace DashboardTool.Plugin.SystemInfo.Models;

public sealed record CpuInfo(
    string Name,
    string Manufacturer,
    string CoresAndThreads,
    string MaxClockMhz,
    string Temperature);

public sealed record MotherboardInfo(
    string Manufacturer,
    string Product,
    string BiosVersion);

public sealed record RamModuleInfo(
    string Slot,
    string Manufacturer,
    string Capacity,
    string SpeedMhz);

public sealed record GpuInfo(
    string Name,
    string AdapterRam,
    string DriverVersion,
    string Temperature);

public sealed record TemperatureSensorItem(
    string HardwareName,
    string SensorName,
    string ValueText);

public sealed record SystemInfoSnapshot(
    DateTime CollectedAt,
    bool IsAdministrator,
    bool IsPawnIoDetected,
    string? SensorWarningMessage,
    string OperatingSystem,
    string MachineName,
    CpuInfo Cpu,
    MotherboardInfo Motherboard,
    string TotalRam,
    IReadOnlyList<RamModuleInfo> RamModules,
    IReadOnlyList<GpuInfo> Gpus,
    IReadOnlyList<TemperatureSensorItem> Temperatures);
