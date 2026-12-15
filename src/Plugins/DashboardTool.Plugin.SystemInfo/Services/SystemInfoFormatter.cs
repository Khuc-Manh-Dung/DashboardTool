using System.Globalization;
using System.Text;
using DashboardTool.Plugin.SystemInfo.Models;

namespace DashboardTool.Plugin.SystemInfo.Services;

/// <summary>
/// Normalizes missing hardware values and formats system information reports.
/// </summary>
public static class SystemInfoFormatter
{
    public const string UnavailableText = "Không có";

    public static string Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? UnavailableText : value.Trim();
    }

    public static string FormatBytesToGb(ulong? bytes)
    {
        if (bytes is null || bytes == 0)
        {
            return UnavailableText;
        }

        var gb = bytes.Value / (1024.0 * 1024.0 * 1024.0);
        return string.Create(CultureInfo.InvariantCulture, $"{gb:F2} GB");
    }

    public static string FormatTemperature(float? celsius)
    {
        return celsius.HasValue
            ? string.Create(CultureInfo.InvariantCulture, $"{celsius.Value:F1} °C")
            : UnavailableText;
    }

    public static string BuildTextReport(SystemInfoSnapshot snapshot)
    {
        var sb = new StringBuilder();
        sb.AppendLine("============================================================");
        sb.AppendLine("BÁO CÁO THÔNG TIN PHẦN CỨNG - DASHBOARD TOOL");
        sb.AppendLine("============================================================");
        sb.AppendLine($"Thời gian quét : {snapshot.CollectedAt:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Tên máy        : {Normalize(snapshot.MachineName)}");
        sb.AppendLine($"Hệ điều hành   : {Normalize(snapshot.OperatingSystem)}");
        sb.AppendLine($"Quyền Admin    : {(snapshot.IsAdministrator ? "Có" : "Không")}");
        sb.AppendLine($"Driver PawnIO  : {(snapshot.IsPawnIoDetected ? "Đã phát hiện" : "Không phát hiện")}");
        sb.AppendLine();

        sb.AppendLine("[CPU]");
        sb.AppendLine($"  Tên          : {Normalize(snapshot.Cpu.Name)}");
        sb.AppendLine($"  Hãng         : {Normalize(snapshot.Cpu.Manufacturer)}");
        sb.AppendLine($"  Nhân / Luồng : {Normalize(snapshot.Cpu.CoresAndThreads)}");
        sb.AppendLine($"  Xung tối đa  : {Normalize(snapshot.Cpu.MaxClockMhz)}");
        sb.AppendLine($"  Nhiệt độ     : {Normalize(snapshot.Cpu.Temperature)}");
        sb.AppendLine();

        sb.AppendLine("[MAINBOARD]");
        sb.AppendLine($"  Hãng         : {Normalize(snapshot.Motherboard.Manufacturer)}");
        sb.AppendLine($"  Mẫu bo mạch  : {Normalize(snapshot.Motherboard.Product)}");
        sb.AppendLine($"  BIOS         : {Normalize(snapshot.Motherboard.BiosVersion)}");
        sb.AppendLine();

        sb.AppendLine($"[RAM] Tổng dung lượng: {Normalize(snapshot.TotalRam)}");
        if (snapshot.RamModules.Count == 0)
        {
            sb.AppendLine($"  {UnavailableText}");
        }
        else
        {
            foreach (var ram in snapshot.RamModules)
            {
                sb.AppendLine($"  - {Normalize(ram.Slot)} | {Normalize(ram.Capacity)} | {Normalize(ram.SpeedMhz)} | {Normalize(ram.Manufacturer)}");
            }
        }
        sb.AppendLine();

        sb.AppendLine("[GPU]");
        if (snapshot.Gpus.Count == 0)
        {
            sb.AppendLine($"  {UnavailableText}");
        }
        else
        {
            foreach (var gpu in snapshot.Gpus)
            {
                sb.AppendLine($"  - Tên: {Normalize(gpu.Name)} | VRAM: {Normalize(gpu.AdapterRam)} | Driver: {Normalize(gpu.DriverVersion)} | Nhiệt độ: {Normalize(gpu.Temperature)}");
            }
        }
        sb.AppendLine();

        sb.AppendLine("[CẢM BIẾN NHIỆT ĐỘ]");
        if (snapshot.Temperatures.Count == 0)
        {
            sb.AppendLine($"  {UnavailableText}");
        }
        else
        {
            foreach (var temp in snapshot.Temperatures)
            {
                sb.AppendLine($"  - {Normalize(temp.HardwareName)} / {Normalize(temp.SensorName)}: {Normalize(temp.ValueText)}");
            }
        }

        return sb.ToString();
    }
}
