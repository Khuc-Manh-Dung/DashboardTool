using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DashboardTool.Core.Helpers;
using DashboardTool.Core.Services;
using DashboardTool.Plugin.SystemInfo.Models;
using DashboardTool.Plugin.SystemInfo.Services;
using Microsoft.Win32;

namespace DashboardTool.Plugin.SystemInfo.ViewModels;

public sealed partial class SystemInfoViewModel : ObservableObject
{
    private readonly HardwareInfoService _hardwareService = new();
    private SystemInfoSnapshot? _latestSnapshot;
    private bool _isRefreshingTemperatures;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _hasWarning;

    [ObservableProperty]
    private string _warningMessage = string.Empty;

    [ObservableProperty]
    private string _statusMessage = AppLanguageManager.T(
        "Preparing to read hardware information...",
        "Đang chuẩn bị đọc thông tin phần cứng...");

    [ObservableProperty]
    private string _operatingSystem = SystemInfoFormatter.UnavailableText;

    [ObservableProperty]
    private string _machineName = SystemInfoFormatter.UnavailableText;

    [ObservableProperty]
    private string _cpuName = SystemInfoFormatter.UnavailableText;

    [ObservableProperty]
    private string _cpuDetails = SystemInfoFormatter.UnavailableText;

    [ObservableProperty]
    private string _cpuTemperature = SystemInfoFormatter.UnavailableText;

    [ObservableProperty]
    private string _motherboardText = SystemInfoFormatter.UnavailableText;

    [ObservableProperty]
    private string _biosText = SystemInfoFormatter.UnavailableText;

    [ObservableProperty]
    private string _totalRamText = SystemInfoFormatter.UnavailableText;

    public string RefreshText => AppLanguageManager.T("Refresh", "Làm mới");
    public string ExportReportText => AppLanguageManager.T("Export .txt Report", "Xuất báo cáo .txt");
    public string NoticeTitle => AppLanguageManager.T("Hardware & Sensor Notice", "Lưu ý phần cứng & cảm biến");
    public string MotherboardTitle => AppLanguageManager.T("Motherboard & System", "Mainboard & Hệ thống");
    public string GpuTitle => AppLanguageManager.T("GPU (Graphics)", "GPU (Đồ họa)");
    public string TempsTitle => AppLanguageManager.T("Temperature Sensors", "Cảm biến nhiệt độ");
    public string SlotHeader => AppLanguageManager.T("Slot", "Khe cắm");
    public string CapacityHeader => AppLanguageManager.T("Capacity", "Dung lượng");
    public string SpeedHeader => AppLanguageManager.T("Speed", "Tốc độ");
    public string ManufacturerHeader => AppLanguageManager.T("Manufacturer", "Hãng sản xuất");
    public string GpuNameHeader => AppLanguageManager.T("GPU Name", "Tên GPU");
    public string TempHeader => AppLanguageManager.T("Temperature", "Nhiệt độ");
    public string HardwareHeader => AppLanguageManager.T("Hardware", "Phần cứng");
    public string SensorHeader => AppLanguageManager.T("Sensor", "Cảm biến");
    public string ValueHeader => AppLanguageManager.T("Value", "Giá trị");

    public ObservableCollection<RamModuleInfo> RamModules { get; } = [];
    public ObservableCollection<GpuInfo> Gpus { get; } = [];
    public ObservableCollection<TemperatureSensorItem> Temperatures { get; } = [];

    public SystemInfoViewModel()
    {
        _ = RefreshAsync();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (IsLoading)
        {
            return;
        }

        IsLoading = true;
        StatusMessage = AppLanguageManager.T("Scanning hardware information...", "Đang quét thông tin phần cứng...");

        try
        {
            var snapshot = await _hardwareService.CollectAsync();
            _latestSnapshot = snapshot;

            OperatingSystem = snapshot.OperatingSystem;
            MachineName = snapshot.MachineName;
            CpuName = snapshot.Cpu.Name;
            CpuDetails = $"{snapshot.Cpu.Manufacturer} | {snapshot.Cpu.CoresAndThreads} | {snapshot.Cpu.MaxClockMhz}";
            CpuTemperature = snapshot.Cpu.Temperature;
            MotherboardText = $"{snapshot.Motherboard.Manufacturer} - {snapshot.Motherboard.Product}";
            BiosText = snapshot.Motherboard.BiosVersion;
            TotalRamText = snapshot.TotalRam;

            RamModules.Clear();
            foreach (var ram in snapshot.RamModules)
            {
                RamModules.Add(ram);
            }

            Gpus.Clear();
            foreach (var gpu in snapshot.Gpus)
            {
                Gpus.Add(gpu);
            }

            Temperatures.Clear();
            foreach (var temp in snapshot.Temperatures)
            {
                Temperatures.Add(temp);
            }

            HasWarning = !string.IsNullOrWhiteSpace(snapshot.SensorWarningMessage);
            WarningMessage = snapshot.SensorWarningMessage ?? string.Empty;
            StatusMessage = AppLanguageManager.T(
                $"Updated at {snapshot.CollectedAt:HH:mm:ss}.",
                $"Cập nhật lúc {snapshot.CollectedAt:HH:mm:ss}.");
        }
        catch (Exception ex)
        {
            HasWarning = true;
            WarningMessage = AppLanguageManager.T(
                $"Could not read full system information: {ex.Message}",
                $"Không thể đọc đầy đủ thông tin máy: {ex.Message}");
            StatusMessage = AppLanguageManager.T("Hardware scan failed.", "Quét phần cứng gặp lỗi.");
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task RefreshTemperaturesAsync()
    {
        if (IsLoading || _isRefreshingTemperatures || _latestSnapshot is null)
        {
            return;
        }

        _isRefreshingTemperatures = true;
        try
        {
            var currentGpus = Gpus.ToList();
            var live = await _hardwareService.CollectTemperaturesAsync(currentGpus);

            if (!string.Equals(CpuTemperature, live.CpuTemperature, StringComparison.Ordinal))
            {
                CpuTemperature = live.CpuTemperature;
            }

            for (var i = 0; i < Gpus.Count && i < live.GpuTemperatures.Count; i++)
            {
                var nextTemp = live.GpuTemperatures[i];
                if (!string.Equals(Gpus[i].Temperature, nextTemp, StringComparison.Ordinal))
                {
                    Gpus[i] = Gpus[i] with { Temperature = nextTemp };
                }
            }

            if (Temperatures.Count == live.Temperatures.Count)
            {
                for (var i = 0; i < live.Temperatures.Count; i++)
                {
                    var next = live.Temperatures[i];
                    var existing = Temperatures[i];
                    if (!string.Equals(existing.HardwareName, next.HardwareName, StringComparison.Ordinal)
                        || !string.Equals(existing.SensorName, next.SensorName, StringComparison.Ordinal)
                        || !string.Equals(existing.ValueText, next.ValueText, StringComparison.Ordinal))
                    {
                        Temperatures[i] = next;
                    }
                }
            }
            else
            {
                Temperatures.Clear();
                foreach (var temp in live.Temperatures)
                {
                    Temperatures.Add(temp);
                }
            }
        }
        catch
        {
            // Ignore transient polling errors during live refresh
        }
        finally
        {
            _isRefreshingTemperatures = false;
        }
    }

    [RelayCommand]
    private void ExportReport()
    {
        if (_latestSnapshot is null)
        {
            StatusMessage = "Chưa có dữ liệu để xuất báo cáo.";
            return;
        }

        var safeMachineName = string.Concat(
            _latestSnapshot.MachineName.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));

        var dialog = new SaveFileDialog
        {
            Title = "Xuất báo cáo thông tin máy",
            Filter = "Tệp văn bản (*.txt)|*.txt",
            FileName = $"system-report-{safeMachineName}-{DateTime.Now:yyyyMMdd-HHmmss}.txt"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var outputPath = FilePathHelper.GetUniqueFilePath(dialog.FileName);
        var content = SystemInfoFormatter.BuildTextReport(_latestSnapshot);
        File.WriteAllText(outputPath, content, Encoding.UTF8);
        StatusMessage = $"Đã xuất báo cáo: {outputPath}";
    }
}
