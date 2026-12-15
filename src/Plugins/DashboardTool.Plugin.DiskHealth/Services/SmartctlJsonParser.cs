using System.Globalization;
using System.Text.Json;
using DashboardTool.Plugin.DiskHealth.Models;

namespace DashboardTool.Plugin.DiskHealth.Services;

/// <summary>
/// Parses JSON output from smartctl (--scan --json and -a --json).
/// </summary>
public static class SmartctlJsonParser
{
    public const string UnavailableText = "Không có";

    private static readonly HashSet<string> CriticalAtaAttributeNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Reallocated_Sector_Ct",
        "Current_Pending_Sector",
        "Offline_Uncorrectable",
        "Reported_Uncorrect",
        "Reallocated_Event_Count"
    };

    public static IReadOnlyList<SmartctlDeviceEntry> ParseScanDevices(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("devices", out var devicesElement) ||
            devicesElement.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var list = new List<SmartctlDeviceEntry>();
        foreach (var item in devicesElement.EnumerateArray())
        {
            var name = GetString(item, "name");
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            var type = GetString(item, "type");
            list.Add(new SmartctlDeviceEntry(name, type));
        }

        return list;
    }

    public static DiskDriveHealth ParseDriveInfo(string deviceName, string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var model = Normalize(GetString(root, "model_name") ?? GetString(root, "product"));
        var serial = Normalize(GetString(root, "serial_number"));
        var firmware = Normalize(GetString(root, "firmware_version"));
        var capacity = FormatCapacity(GetNestedInt64(root, "user_capacity", "bytes"));

        var interfaceType = UnavailableText;
        if (root.TryGetProperty("device", out var devEl))
        {
            var protocol = GetString(devEl, "protocol");
            var type = GetString(devEl, "type");
            interfaceType = Normalize(!string.IsNullOrWhiteSpace(protocol) ? protocol : type);
        }

        bool? isHealthy = null;
        if (root.TryGetProperty("smart_status", out var statusEl) &&
            statusEl.TryGetProperty("passed", out var passedEl) &&
            passedEl.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            isHealthy = passedEl.GetBoolean();
        }

        var healthStatus = isHealthy switch
        {
            true => "Tốt (PASSED)",
            false => "Cảnh báo lỗi (FAILED)",
            null => UnavailableText
        };

        var tempCelsius = GetNestedInt32(root, "temperature", "current");
        var tempText = tempCelsius.HasValue ? $"{tempCelsius.Value} °C" : UnavailableText;

        var powerOnHours = GetNestedInt64(root, "power_on_time", "hours");
        var powerOnHoursText = powerOnHours.HasValue
            ? string.Create(CultureInfo.InvariantCulture, $"{powerOnHours.Value:N0} giờ")
            : UnavailableText;

        var powerCycles = GetInt64(root, "power_cycle_count");
        var powerOnCountText = powerCycles.HasValue
            ? string.Create(CultureInfo.InvariantCulture, $"{powerCycles.Value:N0} lần")
            : UnavailableText;

        var healthPercentageText = UnavailableText;
        var totalHostReadsText = UnavailableText;
        var totalHostWritesText = UnavailableText;

        var warnings = new List<string>();
        if (isHealthy == false)
        {
            warnings.Add("SMART báo trạng thái FAILED! Nên sao lưu dữ liệu ngay lập tức.");
        }

        if (tempCelsius >= 65)
        {
            warnings.Add($"Nhiệt độ ổ đĩa rất cao ({tempCelsius} °C).");
        }
        else if (tempCelsius >= 55)
        {
            warnings.Add($"Nhiệt độ ổ đĩa cao ({tempCelsius} °C).");
        }

        var attributes = new List<SmartAttributeItem>();
        ParseAtaAttributes(root, attributes, warnings);
        ParseNvmeAttributes(
            root,
            attributes,
            warnings,
            ref healthPercentageText,
            ref powerOnCountText,
            ref totalHostReadsText,
            ref totalHostWritesText);

        return new DiskDriveHealth(
            deviceName,
            model,
            serial,
            firmware,
            capacity,
            interfaceType,
            healthStatus,
            healthPercentageText,
            isHealthy,
            tempText,
            tempCelsius,
            powerOnHoursText,
            powerOnCountText,
            totalHostReadsText,
            totalHostWritesText,
            warnings,
            attributes);
    }

    private static void ParseAtaAttributes(
        JsonElement root,
        List<SmartAttributeItem> attributes,
        List<string> warnings)
    {
        if (!root.TryGetProperty("ata_smart_attributes", out var ataEl) ||
            !ataEl.TryGetProperty("table", out var tableEl) ||
            tableEl.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var row in tableEl.EnumerateArray())
        {
            var id = GetInt32(row, "id")?.ToString("X2", CultureInfo.InvariantCulture) ?? UnavailableText;
            var name = Normalize(GetString(row, "name"));
            var current = GetInt32(row, "value")?.ToString(CultureInfo.InvariantCulture) ?? UnavailableText;
            var worst = GetInt32(row, "worst")?.ToString(CultureInfo.InvariantCulture) ?? UnavailableText;
            var thresh = GetInt32(row, "thresh")?.ToString(CultureInfo.InvariantCulture) ?? UnavailableText;

            long? rawVal = null;
            var rawText = UnavailableText;
            if (row.TryGetProperty("raw", out var rawEl))
            {
                rawVal = GetInt64(rawEl, "value");
                rawText = Normalize(GetString(rawEl, "string") ?? rawVal?.ToString(CultureInfo.InvariantCulture));
            }

            var status = "Bình thường";
            if (GetInt32(row, "value") is int curVal &&
                GetInt32(row, "thresh") is int thVal &&
                thVal > 0 && curVal <= thVal)
            {
                status = "Vượt ngưỡng";
                warnings.Add($"Thuộc tính SMART '{name}' đạt/vượt ngưỡng ({curVal} <= {thVal}).");
            }
            else if (CriticalAtaAttributeNames.Contains(name) && rawVal > 0)
            {
                status = "Cảnh báo";
                warnings.Add($"Thuộc tính '{name}' có giá trị lỗi > 0 ({rawVal}).");
            }

            attributes.Add(new SmartAttributeItem(id, name, current, worst, thresh, rawText, status));
        }
    }

    private static void ParseNvmeAttributes(
        JsonElement root,
        List<SmartAttributeItem> attributes,
        List<string> warnings,
        ref string healthPercentageText,
        ref string powerOnCountText,
        ref string totalHostReadsText,
        ref string totalHostWritesText)
    {
        if (!root.TryGetProperty("nvme_smart_health_information_log", out var nvmeEl) ||
            nvmeEl.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        var criticalWarning = GetInt64(nvmeEl, "critical_warning");
        if (criticalWarning > 0)
        {
            warnings.Add($"NVMe Critical Warning = {criticalWarning}.");
        }

        var mediaErrors = GetInt64(nvmeEl, "media_errors");
        if (mediaErrors > 0)
        {
            warnings.Add($"Phát hiện {mediaErrors} lỗi bộ nhớ (Media Errors) trên NVMe.");
        }

        var percentageUsed = GetInt64(nvmeEl, "percentage_used");
        if (percentageUsed.HasValue)
        {
            var remaining = Math.Clamp(100 - percentageUsed.Value, 0, 100);
            healthPercentageText = $"{remaining}%";
            if (percentageUsed >= 90)
            {
                warnings.Add($"Mức độ hao mòn NVMe cao ({percentageUsed}%).");
            }
        }

        var nvmePowerCycles = GetInt64(nvmeEl, "power_cycles");
        if (nvmePowerCycles.HasValue)
        {
            powerOnCountText = string.Create(CultureInfo.InvariantCulture, $"{nvmePowerCycles.Value:N0} lần");
        }

        var dataUnitsRead = GetInt64(nvmeEl, "data_units_read");
        if (dataUnitsRead.HasValue)
        {
            var gbRead = (dataUnitsRead.Value * 512_000.0) / 1_000_000_000.0;
            totalHostReadsText = string.Create(CultureInfo.InvariantCulture, $"{gbRead:F0} GB");
        }

        var dataUnitsWritten = GetInt64(nvmeEl, "data_units_written");
        if (dataUnitsWritten.HasValue)
        {
            var gbWritten = (dataUnitsWritten.Value * 512_000.0) / 1_000_000_000.0;
            totalHostWritesText = string.Create(CultureInfo.InvariantCulture, $"{gbWritten:F0} GB");
        }

        void AddNvmeRow(string code, string label, string propertyName, string unit = "")
        {
            var val = GetInt64(nvmeEl, propertyName);
            var text = val.HasValue
                ? string.IsNullOrEmpty(unit) ? val.Value.ToString(CultureInfo.InvariantCulture) : $"{val.Value} {unit}"
                : UnavailableText;

            var rowStatus = (propertyName is "critical_warning" or "media_errors" && val > 0)
                ? "Cảnh báo"
                : (propertyName == "percentage_used" && val >= 90 ? "Cảnh báo" : "Bình thường");

            attributes.Add(new SmartAttributeItem(code, label, "-", "-", "-", text, rowStatus));
        }

        AddNvmeRow("01", "Critical Warning", "critical_warning");
        AddNvmeRow("02", "Composite Temperature", "temperature", "°C");
        AddNvmeRow("03", "Available Spare", "available_spare", "%");
        AddNvmeRow("04", "Available Spare Threshold", "available_spare_threshold", "%");
        AddNvmeRow("05", "Percentage Used", "percentage_used", "%");
        AddNvmeRow("06", "Data Units Read", "data_units_read");
        AddNvmeRow("07", "Data Units Written", "data_units_written");
        AddNvmeRow("08", "Host Read Commands", "host_reads");
        AddNvmeRow("09", "Host Write Commands", "host_writes");
        AddNvmeRow("0A", "Controller Busy Time", "controller_busy_time", "phút");
        AddNvmeRow("0B", "Power Cycles", "power_cycles");
        AddNvmeRow("0C", "Power On Hours", "power_on_hours", "giờ");
        AddNvmeRow("0D", "Unsafe Shutdowns", "unsafe_shutdowns");
        AddNvmeRow("0E", "Media and Data Integrity Errors", "media_errors");
        AddNvmeRow("0F", "Number of Error Information Log Entries", "num_err_log_entries");
        AddNvmeRow("10", "Warning Composite Temperature Time", "warning_temp_time", "phút");
        AddNvmeRow("11", "Critical Composite Temperature Time", "critical_comp_time", "phút");
    }

    private static string FormatCapacity(long? bytes)
    {
        if (bytes is null or <= 0)
        {
            return UnavailableText;
        }

        var gb = bytes.Value / 1_000_000_000.0;
        return string.Create(CultureInfo.InvariantCulture, $"{gb:F1} GB");
    }

    private static string Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? UnavailableText : value.Trim();
    }

    private static string? GetString(JsonElement el, string prop)
    {
        return el.TryGetProperty(prop, out var val) && val.ValueKind == JsonValueKind.String
            ? val.GetString()
            : null;
    }

    private static int? GetInt32(JsonElement el, string prop)
    {
        return el.TryGetProperty(prop, out var val) && val.ValueKind == JsonValueKind.Number && val.TryGetInt32(out var num)
            ? num
            : null;
    }

    private static long? GetInt64(JsonElement el, string prop)
    {
        return el.TryGetProperty(prop, out var val) && val.ValueKind == JsonValueKind.Number && val.TryGetInt64(out var num)
            ? num
            : null;
    }

    private static int? GetNestedInt32(JsonElement root, string parent, string child)
    {
        return root.TryGetProperty(parent, out var p) ? GetInt32(p, child) : null;
    }

    private static long? GetNestedInt64(JsonElement root, string parent, string child)
    {
        return root.TryGetProperty(parent, out var p) ? GetInt64(p, child) : null;
    }
}
