using System.Diagnostics;
using System.IO;
using System.Management;
using System.Text.Json;
using DashboardTool.Core.Helpers;
using DashboardTool.Plugin.SystemInfo.Models;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32;

namespace DashboardTool.Plugin.SystemInfo.Services;

public sealed record LiveTemperatureSnapshot(
    string CpuTemperature,
    IReadOnlyList<string> GpuTemperatures,
    IReadOnlyList<TemperatureSensorItem> Temperatures);

/// <summary>
/// Reads hardware specifications via WMI and sensor temperatures via LibreHardwareMonitorLib.
/// </summary>
public sealed class HardwareInfoService
{
    public Task<SystemInfoSnapshot> CollectAsync(CancellationToken cancellationToken = default)
    {
        return Task.Run(() => CollectInternal(cancellationToken), cancellationToken);
    }

    public Task<LiveTemperatureSnapshot> CollectTemperaturesAsync(
        IReadOnlyList<GpuInfo> existingGpus,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            var isAdmin = AdminHelper.IsRunAsAdmin();
            var (cpuTempText, gpuTempTexts, temperatures, _, _) =
                CollectLiveTemperaturesInternal(isAdmin, existingGpus, cancellationToken);
            return new LiveTemperatureSnapshot(cpuTempText, gpuTempTexts, temperatures);
        }, cancellationToken);
    }

    public static bool IsPawnIoInstalled()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO");
            return key is not null;
        }
        catch
        {
            return false;
        }
    }

    private static SystemInfoSnapshot CollectInternal(CancellationToken cancellationToken)
    {
        var isAdmin = AdminHelper.IsRunAsAdmin();
        var isPawnIo = IsPawnIoInstalled();

        var osName = ReadOperatingSystem();
        var machineName = SystemInfoFormatter.Normalize(Environment.MachineName);
        var cpuBase = ReadCpuFromWmi();
        var motherboard = ReadMotherboardFromWmi();
        var (totalRam, ramModules) = ReadRamFromWmi();
        var gpusBase = ReadGpusFromWmi();

        cancellationToken.ThrowIfCancellationRequested();

        var (cpuTempText, gpuTempTexts, temperatures, usedHelper, sensorError) =
            CollectLiveTemperaturesInternal(isAdmin, gpusBase, cancellationToken);

        var cpu = cpuBase with
        {
            Temperature = cpuTempText
        };

        var gpus = gpusBase
            .Select((g, index) => g with
            {
                Temperature = index < gpuTempTexts.Count ? gpuTempTexts[index] : SystemInfoFormatter.UnavailableText
            })
            .ToList();

        var warning = BuildWarningMessage(isAdmin || usedHelper, isPawnIo, temperatures.Count, sensorError);

        return new SystemInfoSnapshot(
            DateTime.Now,
            isAdmin,
            isPawnIo,
            warning,
            osName,
            machineName,
            cpu,
            motherboard,
            totalRam,
            ramModules,
            gpus,
            temperatures);
    }

    private static (
        string CpuTempText,
        IReadOnlyList<string> GpuTempTexts,
        List<TemperatureSensorItem> Temperatures,
        bool UsedHelper,
        string? SensorError)
        CollectLiveTemperaturesInternal(
            bool isAdmin,
            IReadOnlyList<GpuInfo> gpusBase,
            CancellationToken cancellationToken)
    {
        var temperatures = new List<TemperatureSensorItem>();
        float? cpuTemp = null;
        var gpuTemps = new Dictionary<string, float?>(StringComparer.OrdinalIgnoreCase);
        string? sensorError = null;
        var usedHelper = false;

        try
        {
            if (!isAdmin && AdminHelper.ResolveHardwareHelperPath() is not null)
            {
                var helperJson = HardwareHelperClient.SendRequestAsync(new { command = "system-info" }, cancellationToken)
                    .GetAwaiter().GetResult();
                if (!string.IsNullOrWhiteSpace(helperJson))
                {
                    (cpuTemp, gpuTemps, temperatures) = ParseHelperSensors(helperJson);
                    usedHelper = true;
                }
            }

            if (!usedHelper)
            {
                (cpuTemp, gpuTemps, temperatures) = ReadSensorsWithLibreHardwareMonitor();
            }
        }
        catch (Exception ex)
        {
            sensorError = ex.Message;
        }

        if (cpuTemp is null)
        {
            var acpiTemp = ReadCpuTempFromAcpiWmi();
            if (acpiTemp.HasValue)
            {
                cpuTemp = acpiTemp.Value;
                temperatures.Add(new TemperatureSensorItem(
                    "ACPI Thermal Zone",
                    "CPU / System",
                    SystemInfoFormatter.FormatTemperature(acpiTemp.Value)));
            }
        }

        var hasUnmatchedNvidia = gpusBase.Any(g =>
            g.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) &&
            !gpuTemps.Any(kv => IsGpuNameMatch(g.Name, kv.Key)));
        var nvidiaTemps = hasUnmatchedNvidia
            ? ReadNvidiaSmiTemperatures()
            : new Dictionary<string, float?>();

        var gpuTempTexts = gpusBase
            .Select(g =>
            {
                var matchedTemp = gpuTemps
                    .FirstOrDefault(kv => IsGpuNameMatch(g.Name, kv.Key))
                    .Value;

                if (matchedTemp is null && gpusBase.Count == 1 && gpuTemps.Count == 1)
                {
                    matchedTemp = gpuTemps.Values.First();
                }

                if (matchedTemp is null && g.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase))
                {
                    matchedTemp = nvidiaTemps
                        .FirstOrDefault(kv => IsGpuNameMatch(g.Name, kv.Key))
                        .Value ?? (nvidiaTemps.Count == 1 ? nvidiaTemps.Values.First() : null);
                }

                return SystemInfoFormatter.FormatTemperature(matchedTemp);
            })
            .ToList();

        return (SystemInfoFormatter.FormatTemperature(cpuTemp), gpuTempTexts, temperatures, usedHelper, sensorError);
    }

    private static string? BuildWarningMessage(
        bool isAdmin,
        bool isPawnIo,
        int sensorCount,
        string? sensorError)
    {
        if (!isAdmin)
        {
            return "Ứng dụng đang chạy ở quyền người dùng thường. Để đọc cảm biến nhiệt độ CPU/Mainboard, hãy bấm \"Chạy lại với quyền admin\" và đảm bảo máy đã cài driver PawnIO.";
        }

        if (!isPawnIo && sensorCount == 0)
        {
            return "Chưa phát hiện driver PawnIO. Để đọc nhiệt độ phần cứng chính xác, vui lòng tự tải và cài đặt driver PawnIO từ trang chính thức của LibreHardwareMonitor/PawnIO rồi bấm Làm mới.";
        }

        if (!string.IsNullOrWhiteSpace(sensorError))
        {
            return $"Không thể đọc đầy đủ cảm biến nhiệt độ ({sensorError}). Các giá trị không đọc được sẽ hiển thị \"Không có\".";
        }

        return null;
    }

    private static (float? CpuTemp, Dictionary<string, float?> GpuTemps, List<TemperatureSensorItem> AllTemps)
        ParseHelperSensors(string json)
    {
        var items = JsonSerializer.Deserialize<List<HelperSensorDto>>(json) ?? [];

        float? cpuTemp = null;
        var gpuTemps = new Dictionary<string, float?>(StringComparer.OrdinalIgnoreCase);
        var allTemps = new List<TemperatureSensorItem>();

        foreach (var item in items)
        {
            if (float.IsNaN(item.Value) || item.Value <= 0f || item.Value > 150f || IsStaticThresholdSensor(item.SensorName))
            {
                continue;
            }

            allTemps.Add(new TemperatureSensorItem(
                SystemInfoFormatter.Normalize(item.HardwareName),
                SystemInfoFormatter.Normalize(item.SensorName),
                SystemInfoFormatter.FormatTemperature(item.Value)));

            if (item.HardwareType.Equals("Cpu", StringComparison.OrdinalIgnoreCase) && cpuTemp is null)
            {
                cpuTemp = item.Value;
            }
            else if (item.HardwareType.StartsWith("Gpu", StringComparison.OrdinalIgnoreCase))
            {
                gpuTemps.TryAdd(item.HardwareName, item.Value);
            }
        }

        return (cpuTemp, gpuTemps, allTemps);
    }

    private sealed record HelperSensorDto(string HardwareType, string HardwareName, string SensorName, float Value);

    private static (float? CpuTemp, Dictionary<string, float?> GpuTemps, List<TemperatureSensorItem> AllTemps)
        ReadSensorsWithLibreHardwareMonitor()
    {
        float? cpuTemp = null;
        var gpuTemps = new Dictionary<string, float?>(StringComparer.OrdinalIgnoreCase);
        var allTemps = new List<TemperatureSensorItem>();

        var computer = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMotherboardEnabled = true,
            IsMemoryEnabled = true,
            IsStorageEnabled = true
        };

        try
        {
            computer.Open();
            computer.Accept(new UpdateVisitor());

            foreach (var hardware in computer.Hardware)
            {
                CollectHardwareTemperatures(hardware, ref cpuTemp, gpuTemps, allTemps);
                foreach (var sub in hardware.SubHardware)
                {
                    CollectHardwareTemperatures(sub, ref cpuTemp, gpuTemps, allTemps);
                }
            }
        }
        finally
        {
            computer.Close();
        }

        return (cpuTemp, gpuTemps, allTemps);
    }

    private static void CollectHardwareTemperatures(
        IHardware hardware,
        ref float? cpuTemp,
        Dictionary<string, float?> gpuTemps,
        List<TemperatureSensorItem> allTemps)
    {
        foreach (var sensor in hardware.Sensors)
        {
            if (sensor.SensorType != SensorType.Temperature || !sensor.Value.HasValue)
            {
                continue;
            }

            var value = sensor.Value.Value;
            if (float.IsNaN(value) || value <= 0f || value > 150f || IsStaticThresholdSensor(sensor.Name))
            {
                continue;
            }
            allTemps.Add(new TemperatureSensorItem(
                SystemInfoFormatter.Normalize(hardware.Name),
                SystemInfoFormatter.Normalize(sensor.Name),
                SystemInfoFormatter.FormatTemperature(value)));

            if (hardware.HardwareType == HardwareType.Cpu && cpuTemp is null)
            {
                cpuTemp = value;
            }
            else if (hardware.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
            {
                gpuTemps.TryAdd(hardware.Name, value);
            }
        }
    }

    private static string ReadOperatingSystem()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Caption, OSArchitecture FROM Win32_OperatingSystem");
            foreach (ManagementObject obj in searcher.Get())
            {
                var caption = obj["Caption"]?.ToString()?.Trim();
                var arch = obj["OSArchitecture"]?.ToString()?.Trim();
                return SystemInfoFormatter.Normalize(string.IsNullOrWhiteSpace(arch) ? caption : $"{caption} ({arch})");
            }
        }
        catch
        {
            // Ignore WMI query failure
        }

        return SystemInfoFormatter.UnavailableText;
    }

    private static CpuInfo ReadCpuFromWmi()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name, Manufacturer, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed FROM Win32_Processor");
            foreach (ManagementObject obj in searcher.Get())
            {
                var name = SystemInfoFormatter.Normalize(obj["Name"]?.ToString());
                var manufacturer = SystemInfoFormatter.Normalize(obj["Manufacturer"]?.ToString());
                var cores = obj["NumberOfCores"]?.ToString();
                var threads = obj["NumberOfLogicalProcessors"]?.ToString();
                var coresText = (cores is not null && threads is not null)
                    ? $"{cores} nhân / {threads} luồng"
                    : SystemInfoFormatter.UnavailableText;
                var clock = obj["MaxClockSpeed"]?.ToString();
                var clockText = clock is not null ? $"{clock} MHz" : SystemInfoFormatter.UnavailableText;

                return new CpuInfo(name, manufacturer, coresText, clockText, SystemInfoFormatter.UnavailableText);
            }
        }
        catch
        {
            // Ignore WMI query failure
        }

        return new CpuInfo(
            SystemInfoFormatter.UnavailableText,
            SystemInfoFormatter.UnavailableText,
            SystemInfoFormatter.UnavailableText,
            SystemInfoFormatter.UnavailableText,
            SystemInfoFormatter.UnavailableText);
    }

    private static MotherboardInfo ReadMotherboardFromWmi()
    {
        var manufacturer = SystemInfoFormatter.UnavailableText;
        var product = SystemInfoFormatter.UnavailableText;
        var bios = SystemInfoFormatter.UnavailableText;

        try
        {
            using var boardSearcher = new ManagementObjectSearcher("SELECT Manufacturer, Product FROM Win32_BaseBoard");
            foreach (ManagementObject obj in boardSearcher.Get())
            {
                manufacturer = SystemInfoFormatter.Normalize(obj["Manufacturer"]?.ToString());
                product = SystemInfoFormatter.Normalize(obj["Product"]?.ToString());
                break;
            }
        }
        catch
        {
            // Ignore WMI query failure
        }

        try
        {
            using var biosSearcher = new ManagementObjectSearcher("SELECT SMBIOSBIOSVersion FROM Win32_BIOS");
            foreach (ManagementObject obj in biosSearcher.Get())
            {
                bios = SystemInfoFormatter.Normalize(obj["SMBIOSBIOSVersion"]?.ToString());
                break;
            }
        }
        catch
        {
            // Ignore WMI query failure
        }

        return new MotherboardInfo(manufacturer, product, bios);
    }

    private static (string TotalRam, IReadOnlyList<RamModuleInfo> Modules) ReadRamFromWmi()
    {
        var modules = new List<RamModuleInfo>();
        ulong totalBytes = 0;

        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Tag, BankLabel, DeviceLocator, Manufacturer, Capacity, Speed FROM Win32_PhysicalMemory");
            var fallbackIndex = 1;
            foreach (ManagementObject obj in searcher.Get())
            {
                ulong? cap = obj["Capacity"] is not null ? Convert.ToUInt64(obj["Capacity"]) : null;
                if (cap.HasValue)
                {
                    totalBytes += cap.Value;
                }

                var tag = obj["Tag"]?.ToString()?.Trim();
                var bank = obj["BankLabel"]?.ToString()?.Trim();
                var slotNumber = ExtractSlotNumber(tag) ?? ExtractSlotNumber(bank) ?? fallbackIndex;
                var slot = $"Slot {slotNumber}";
                fallbackIndex++;
                var manufacturer = SystemInfoFormatter.Normalize(obj["Manufacturer"]?.ToString());
                var capacityText = SystemInfoFormatter.FormatBytesToGb(cap);
                var speed = obj["Speed"]?.ToString();
                var speedText = speed is not null ? $"{speed} MHz" : SystemInfoFormatter.UnavailableText;

                modules.Add(new RamModuleInfo(slot, manufacturer, capacityText, speedText));
            }
        }
        catch
        {
            // Ignore WMI query failure
        }

        return (SystemInfoFormatter.FormatBytesToGb(totalBytes > 0 ? totalBytes : null), modules);
    }

    private static int? ExtractSlotNumber(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        // Extract trailing digits from e.g. "Physical Memory 0" or "BANK 2" (0-based -> 1-based)
        var i = text.Length - 1;
        while (i >= 0 && char.IsDigit(text[i]))
        {
            i--;
        }

        if (i < text.Length - 1 && int.TryParse(text[(i + 1)..], out var index))
        {
            return index + 1;
        }

        return null;
    }

    private static IReadOnlyList<GpuInfo> ReadGpusFromWmi()
    {
        var list = new List<GpuInfo>();
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name, AdapterRAM, DriverVersion FROM Win32_VideoController");
            foreach (ManagementObject obj in searcher.Get())
            {
                var name = SystemInfoFormatter.Normalize(obj["Name"]?.ToString());
                ulong? vram = obj["AdapterRAM"] is not null ? Convert.ToUInt64(obj["AdapterRAM"]) : null;
                var driver = SystemInfoFormatter.Normalize(obj["DriverVersion"]?.ToString());

                list.Add(new GpuInfo(
                    name,
                    SystemInfoFormatter.FormatBytesToGb(vram),
                    driver,
                    SystemInfoFormatter.UnavailableText));
            }
        }
        catch
        {
            // Ignore WMI query failure
        }

        return list;
    }

    private static bool IsStaticThresholdSensor(string? sensorName)
    {
        if (string.IsNullOrWhiteSpace(sensorName))
        {
            return false;
        }

        return sensorName.Contains("Warning", StringComparison.OrdinalIgnoreCase) ||
               sensorName.Contains("Critical", StringComparison.OrdinalIgnoreCase) ||
               sensorName.Contains("Threshold", StringComparison.OrdinalIgnoreCase) ||
               sensorName.Contains("TjMax", StringComparison.OrdinalIgnoreCase) ||
               sensorName.Contains("Limit", StringComparison.OrdinalIgnoreCase);
    }

    private static float? ReadCpuTempFromAcpiWmi()
    {
        try
        {
            var scope = new ManagementScope(@"\\.\root\WMI");
            scope.Connect();
            using var searcher = new ManagementObjectSearcher(
                scope,
                new ObjectQuery("SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature"));

            foreach (ManagementObject obj in searcher.Get())
            {
                if (obj["CurrentTemperature"] is null)
                {
                    continue;
                }

                var tenthsKelvin = Convert.ToDouble(obj["CurrentTemperature"]);
                var celsius = (float)((tenthsKelvin / 10.0) - 273.15);
                if (celsius > 0f && celsius < 150f)
                {
                    return celsius;
                }
            }
        }
        catch
        {
            // Ignore if ACPI thermal zone is unavailable
        }

        return null;
    }

    private static bool IsGpuNameMatch(string wmiName, string sensorName)
    {
        static string Clean(string s) => s
            .Replace("(TM)", "", StringComparison.OrdinalIgnoreCase)
            .Replace("(R)", "", StringComparison.OrdinalIgnoreCase)
            .Trim();

        var a = Clean(wmiName);
        var b = Clean(sensorName);
        return a.Contains(b, StringComparison.OrdinalIgnoreCase) ||
               b.Contains(a, StringComparison.OrdinalIgnoreCase);
    }

    private static Dictionary<string, float?> ReadNvidiaSmiTemperatures()
    {
        var result = new Dictionary<string, float?>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var process = new System.Diagnostics.Process
            {
                StartInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "nvidia-smi",
                    Arguments = "--query-gpu=name,temperature.gpu --format=csv,noheader,nounits",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                }
            };
            process.Start();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(1500);

            foreach (var line in output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = line.Split(',', 2, StringSplitOptions.TrimEntries);
                if (parts.Length == 2 &&
                    float.TryParse(parts[1], System.Globalization.CultureInfo.InvariantCulture, out var temp) &&
                    temp > 0f && temp < 150f)
                {
                    result.TryAdd(parts[0], temp);
                }
            }
        }
        catch
        {
            // nvidia-smi not available
        }

        return result;
    }

    private sealed class UpdateVisitor : IVisitor
    {
        public void VisitComputer(IComputer computer) => computer.Traverse(this);

        public void VisitHardware(IHardware hardware)
        {
            hardware.Update();
            foreach (var subHardware in hardware.SubHardware)
            {
                subHardware.Accept(this);
            }
        }

        public void VisitSensor(ISensor sensor) { }
        public void VisitParameter(IParameter parameter) { }
    }
}
