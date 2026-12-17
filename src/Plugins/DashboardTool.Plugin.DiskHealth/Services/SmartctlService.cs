using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using DashboardTool.Core.Helpers;
using DashboardTool.Plugin.DiskHealth.Models;

namespace DashboardTool.Plugin.DiskHealth.Services;

/// <summary>
/// Executes smartctl --json asynchronously, or falls back to Windows Storage WMI if smartctl.exe is absent.
/// </summary>
public sealed class SmartctlService
{
    public static string? ResolveSmartctlPath(string? customPath = null)
    {
        if (!string.IsNullOrWhiteSpace(customPath) && File.Exists(customPath))
        {
            return Path.GetFullPath(customPath);
        }

        var pluginDir = Path.GetDirectoryName(typeof(SmartctlService).Assembly.Location) ?? string.Empty;

        string[] defaultLocations =
        [
            Path.Combine(pluginDir, "tools", "smartctl.exe"),
            Path.Combine(pluginDir, "smartctl.exe"),
            Path.Combine(AppContext.BaseDirectory, "tools", "smartctl.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "smartmontools", "bin", "smartctl.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "smartmontools", "bin", "smartctl.exe")
        ];

        foreach (var candidate in defaultLocations)
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(dir.Trim(), "smartctl.exe");
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            catch
            {
                // Ignore invalid PATH segments
            }
        }

        return null;
    }

    public async Task<DiskScanResult> ScanDrivesAsync(string? customSmartctlPath = null, CancellationToken cancellationToken = default)
    {
        var isAdmin = AdminHelper.IsRunAsAdmin();
        var smartctlPath = ResolveSmartctlPath(customSmartctlPath);

        if (smartctlPath is null)
        {
            var fallbackDrives = await Task.Run(ReadViaWindowsStorageWmi, cancellationToken);
            var fallbackWarning = isAdmin
                ? "Chưa có smartctl.exe: đang dùng dữ liệu cơ bản từ Windows Storage WMI (không có bảng SMART chi tiết theo từng ID). Có thể đặt smartctl.exe vào thư mục tools/ hoặc chọn thủ công."
                : "Chưa có smartctl.exe: đang dùng Windows Storage WMI. Cần chạy với quyền Admin để Windows trả về nhiệt độ và số giờ chạy.";

            return new DiskScanResult(
                IsSmartctlAvailable: false,
                SmartctlPath: null,
                IsAdministrator: isAdmin,
                WarningBanner: fallbackWarning,
                Drives: fallbackDrives);
        }

        if (!isAdmin && AdminHelper.ResolveHardwareHelperPath() is not null)
        {
            var helperJson = await HardwareHelperClient.SendRequestAsync(
                new { command = "smartctl", smartctlPath },
                cancellationToken);
            if (!string.IsNullOrWhiteSpace(helperJson))
            {
                var elevatedDrives = ParseHelperSmartctlJson(helperJson);
                if (elevatedDrives.Count > 0)
                {
                    return new DiskScanResult(
                        IsSmartctlAvailable: true,
                        SmartctlPath: smartctlPath,
                        IsAdministrator: true,
                        WarningBanner: null,
                        Drives: elevatedDrives);
                }
            }
        }

        var scanOutput = await RunProcessAsync(smartctlPath, "--scan --json", cancellationToken);
        var devices = SmartctlJsonParser.ParseScanDevices(scanOutput);

        var drives = new List<DiskDriveHealth>();
        foreach (var device in devices)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var args = string.IsNullOrWhiteSpace(device.Type)
                ? $"-a --json \"{device.Name}\""
                : $"-a -d {device.Type} --json \"{device.Name}\"";

            var driveJson = await RunProcessAsync(smartctlPath, args, cancellationToken);
            if (!string.IsNullOrWhiteSpace(driveJson))
            {
                try
                {
                    drives.Add(SmartctlJsonParser.ParseDriveInfo(device.Name, driveJson));
                }
                catch
                {
                    // Skip unparseable device JSON without crashing
                }
            }
        }

        if (drives.Count == 0)
        {
            var fallbackDrives = await Task.Run(ReadViaWindowsStorageWmi, cancellationToken);
            var fallbackWarning = isAdmin
                ? "smartctl không phát hiện được ổ đĩa hỗ trợ SMART (có thể do RAID/VMD hoặc ổ ảo): đang dùng dữ liệu cơ bản từ Windows Storage WMI."
                : "smartctl không đọc được ổ đĩa ở quyền hiện tại: đang dùng Windows Storage WMI. Hãy chạy với quyền Admin để đọc đầy đủ bảng SMART.";

            return new DiskScanResult(
                IsSmartctlAvailable: false,
                SmartctlPath: smartctlPath,
                IsAdministrator: isAdmin,
                WarningBanner: fallbackWarning,
                Drives: fallbackDrives);
        }

        return new DiskScanResult(
            IsSmartctlAvailable: true,
            SmartctlPath: smartctlPath,
            IsAdministrator: isAdmin,
            WarningBanner: isAdmin
                ? null
                : "Ứng dụng chưa chạy với quyền Admin. Một số ổ đĩa (đặc biệt NVMe/RAID) cần quyền Admin để smartctl đọc đầy đủ bảng SMART.",
            Drives: drives);
    }

    private static IReadOnlyList<DiskDriveHealth> ReadViaWindowsStorageWmi()
    {
        var drives = new List<DiskDriveHealth>();

        try
        {
            var scope = new ManagementScope(@"\\.\root\microsoft\windows\storage");
            scope.Connect();

            using var diskSearcher = new ManagementObjectSearcher(
                scope,
                new ObjectQuery("SELECT DeviceId, FriendlyName, SerialNumber, Size, BusType, HealthStatus FROM MSFT_PhysicalDisk"));

            foreach (ManagementObject disk in diskSearcher.Get())
            {
                var deviceId = disk["DeviceId"]?.ToString() ?? "?";
                var model = Normalize(disk["FriendlyName"]?.ToString());
                var serial = Normalize(disk["SerialNumber"]?.ToString());
                var sizeBytes = disk["Size"] is not null ? Convert.ToInt64(disk["Size"], CultureInfo.InvariantCulture) : (long?)null;
                var capacity = sizeBytes is > 0
                    ? string.Create(CultureInfo.InvariantCulture, $"{sizeBytes.Value / 1_000_000_000.0:F1} GB")
                    : SmartctlJsonParser.UnavailableText;

                var busTypeCode = disk["BusType"] is not null ? Convert.ToInt32(disk["BusType"], CultureInfo.InvariantCulture) : -1;
                var interfaceType = MapBusType(busTypeCode);

                var healthCode = disk["HealthStatus"] is not null ? Convert.ToInt32(disk["HealthStatus"], CultureInfo.InvariantCulture) : -1;
                var (healthText, isHealthy) = healthCode switch
                {
                    0 => ("Tốt (Healthy)", (bool?)true),
                    1 => ("Cảnh báo (Warning)", false),
                    2 => ("Lỗi (Unhealthy)", false),
                    _ => (SmartctlJsonParser.UnavailableText, null)
                };

                var (tempC, hours, readErrors, writeErrors, wear) = ReadReliabilityCounter(scope, deviceId);
                var tempText = tempC.HasValue ? $"{tempC.Value} °C" : SmartctlJsonParser.UnavailableText;
                var hoursText = hours.HasValue
                    ? string.Create(CultureInfo.InvariantCulture, $"{hours.Value:N0} giờ")
                    : SmartctlJsonParser.UnavailableText;

                var warnings = new List<string>();
                if (isHealthy == false)
                {
                    warnings.Add($"Windows báo tình trạng ổ đĩa: {healthText}.");
                }
                if (tempC >= 65)
                {
                    warnings.Add($"Nhiệt độ ổ đĩa rất cao ({tempC} °C).");
                }
                else if (tempC >= 55)
                {
                    warnings.Add($"Nhiệt độ ổ đĩa cao ({tempC} °C).");
                }
                if (wear >= 90)
                {
                    warnings.Add($"Mức độ hao mòn SSD cao ({wear}%).");
                }

                var attrs = new List<SmartAttributeItem>
                {
                    new("W01", "Nhiệt độ (Windows Storage)", "-", "-", "-", tempText, tempC >= 55 ? "Cảnh báo" : "Bình thường"),
                    new("W02", "Số giờ hoạt động", "-", "-", "-", hoursText, "Bình thường"),
                    new("W03", "Độ mòn (Wear)", "-", "-", "-", wear.HasValue ? $"{wear}%" : SmartctlJsonParser.UnavailableText, wear >= 90 ? "Cảnh báo" : "Bình thường"),
                    new("W04", "Lỗi đọc (Read Errors)", "-", "-", "-", readErrors?.ToString(CultureInfo.InvariantCulture) ?? SmartctlJsonParser.UnavailableText, readErrors > 0 ? "Cảnh báo" : "Bình thường"),
                    new("W05", "Lỗi ghi (Write Errors)", "-", "-", "-", writeErrors?.ToString(CultureInfo.InvariantCulture) ?? SmartctlJsonParser.UnavailableText, writeErrors > 0 ? "Cảnh báo" : "Bình thường")
                };

                drives.Add(new DiskDriveHealth(
                    $"PhysicalDrive{deviceId}",
                    model,
                    serial,
                    SmartctlJsonParser.UnavailableText,
                    capacity,
                    interfaceType,
                    healthText,
                    SmartctlJsonParser.UnavailableText,
                    isHealthy,
                    tempText,
                    tempC,
                    hoursText,
                    SmartctlJsonParser.UnavailableText,
                    SmartctlJsonParser.UnavailableText,
                    SmartctlJsonParser.UnavailableText,
                    warnings,
                    attrs));
            }
        }
        catch
        {
            // Ignore WMI failure
        }

        if (drives.Count == 0)
        {
            ReadViaWin32DiskDriveFallback(drives);
        }

        return drives;
    }

    private static void ReadViaWin32DiskDriveFallback(List<DiskDriveHealth> drives)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT DeviceID, Model, SerialNumber, Size, InterfaceType, Status FROM Win32_DiskDrive");
            foreach (ManagementObject disk in searcher.Get())
            {
                var deviceId = Normalize(disk["DeviceID"]?.ToString());
                var model = Normalize(disk["Model"]?.ToString());
                var serial = Normalize(disk["SerialNumber"]?.ToString());
                var sizeBytes = disk["Size"] is not null ? Convert.ToInt64(disk["Size"], CultureInfo.InvariantCulture) : (long?)null;
                var capacity = sizeBytes is > 0
                    ? string.Create(CultureInfo.InvariantCulture, $"{sizeBytes.Value / 1_000_000_000.0:F1} GB")
                    : SmartctlJsonParser.UnavailableText;
                var interfaceType = Normalize(disk["InterfaceType"]?.ToString());
                var status = Normalize(disk["Status"]?.ToString());
                bool? isHealthy = status.Equals("OK", StringComparison.OrdinalIgnoreCase) ? true : null;

                drives.Add(new DiskDriveHealth(
                    deviceId,
                    model,
                    serial,
                    SmartctlJsonParser.UnavailableText,
                    capacity,
                    interfaceType,
                    isHealthy == true ? "Tốt (OK)" : status,
                    SmartctlJsonParser.UnavailableText,
                    isHealthy,
                    SmartctlJsonParser.UnavailableText,
                    null,
                    SmartctlJsonParser.UnavailableText,
                    SmartctlJsonParser.UnavailableText,
                    SmartctlJsonParser.UnavailableText,
                    SmartctlJsonParser.UnavailableText,
                    [],
                    []));
            }
        }
        catch
        {
            // Ignore WMI failure
        }
    }

    private static (int? TempC, long? PowerOnHours, long? ReadErrors, long? WriteErrors, int? Wear)
        ReadReliabilityCounter(ManagementScope scope, string deviceId)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                scope,
                new ObjectQuery($"SELECT Temperature, PowerOnHours, ReadErrorsTotal, WriteErrorsTotal, Wear FROM MSFT_StorageReliabilityCounter WHERE DeviceId = '{deviceId.Replace("'", "''")}'"));

            foreach (ManagementObject obj in searcher.Get())
            {
                int? temp = obj["Temperature"] is not null ? Convert.ToInt32(obj["Temperature"], CultureInfo.InvariantCulture) : null;
                long? hours = obj["PowerOnHours"] is not null ? Convert.ToInt64(obj["PowerOnHours"], CultureInfo.InvariantCulture) : null;
                long? readErr = obj["ReadErrorsTotal"] is not null ? Convert.ToInt64(obj["ReadErrorsTotal"], CultureInfo.InvariantCulture) : null;
                long? writeErr = obj["WriteErrorsTotal"] is not null ? Convert.ToInt64(obj["WriteErrorsTotal"], CultureInfo.InvariantCulture) : null;
                int? wear = obj["Wear"] is not null ? Convert.ToInt32(obj["Wear"], CultureInfo.InvariantCulture) : null;
                return (temp, hours, readErr, writeErr, wear);
            }
        }
        catch
        {
            // Requires Admin privileges on many systems
        }

        return (null, null, null, null, null);
    }

    private static string MapBusType(int busType) => busType switch
    {
        3 => "ATA",
        7 => "USB",
        11 => "SATA",
        17 => "NVMe",
        _ => SmartctlJsonParser.UnavailableText
    };

    private static string Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? SmartctlJsonParser.UnavailableText : value.Trim();

    private static List<DiskDriveHealth> ParseHelperSmartctlJson(string json)
    {
        var drives = new List<DiskDriveHealth>();
        try
        {
            var results = System.Text.Json.JsonSerializer.Deserialize<List<HelperSmartctlResult>>(json) ?? [];
            foreach (var r in results)
            {
                try
                {
                    drives.Add(SmartctlJsonParser.ParseDriveInfo(r.DeviceName, r.RawJson));
                }
                catch
                {
                    // Skip unparseable device JSON
                }
            }
        }
        catch
        {
            // Ignore malformed helper JSON
        }

        return drives;
    }

    private sealed record HelperSmartctlResult(string DeviceName, string RawJson);

    private static async Task<string> RunProcessAsync(string fileName, string arguments, CancellationToken cancellationToken)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            }
        };

        process.Start();
        var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

        await process.WaitForExitAsync(cancellationToken);
        await Task.WhenAll(stdoutTask, stderrTask);

        return stdoutTask.Result;
    }
}
