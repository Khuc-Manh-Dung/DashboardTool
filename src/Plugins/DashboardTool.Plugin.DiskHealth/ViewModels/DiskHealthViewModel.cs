using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DashboardTool.Core.Helpers;
using DashboardTool.Core.Services;
using DashboardTool.Plugin.DiskHealth.Models;
using DashboardTool.Plugin.DiskHealth.Services;
using Microsoft.Win32;

namespace DashboardTool.Plugin.DiskHealth.ViewModels;

public sealed partial class DiskHealthViewModel : ObservableObject
{
    private readonly SmartctlService _smartctlService = new();
    private bool _isRefreshingTemperatures;

    public string RefreshText => AppLanguageManager.T("Refresh", "Làm mới");
    public string NoticeTitle => AppLanguageManager.T("smartctl / Driver Notice", "Thông báo smartctl / Driver");
    public string DrivesTitle => AppLanguageManager.T("Drives", "Danh sách ổ đĩa");
    public string HealthStatusLabel => AppLanguageManager.T("Health Status", "Tình trạng");
    public string TemperatureLabel => AppLanguageManager.T("Temperature", "Nhiệt độ");
    public string PowerOnHoursLabel => AppLanguageManager.T("Power-On Hours", "Số giờ chạy");
    public string WarningsTitle => AppLanguageManager.T("Drive Health Warnings", "Cảnh báo sức khỏe ổ đĩa");

    public ObservableCollection<DiskDriveHealth> Drives { get; } = [];

    [ObservableProperty]
    private DiskDriveHealth? _selectedDrive;

    [ObservableProperty]
    private string _customSmartctlPath = string.Empty;

    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    private bool _hasBannerWarning;

    [ObservableProperty]
    private string _bannerWarningMessage = string.Empty;

    [ObservableProperty]
    private string _statusMessage = AppLanguageManager.T("Checking drives...", "Đang kiểm tra ổ đĩa...");

    public DiskHealthViewModel()
    {
        _ = ScanAsync();
    }

    [RelayCommand]
    private async Task ScanAsync()
    {
        if (IsScanning)
        {
            return;
        }

        IsScanning = true;
        StatusMessage = AppLanguageManager.T("Calling smartctl to scan drives...", "Đang gọi smartctl để quét ổ đĩa...");

        try
        {
            var result = await _smartctlService.ScanDrivesAsync(
                string.IsNullOrWhiteSpace(CustomSmartctlPath) ? null : CustomSmartctlPath);

            if (!string.IsNullOrWhiteSpace(result.SmartctlPath))
            {
                CustomSmartctlPath = result.SmartctlPath;
            }

            Drives.Clear();
            foreach (var drive in result.Drives)
            {
                Drives.Add(drive);
            }

            SelectedDrive = Drives.FirstOrDefault();
            HasBannerWarning = !string.IsNullOrWhiteSpace(result.WarningBanner);
            BannerWarningMessage = result.WarningBanner ?? string.Empty;

            StatusMessage = result.IsSmartctlAvailable
                ? AppLanguageManager.T(
                    $"Detected {Drives.Count} drive(s) (smartctl).",
                    $"Đã phát hiện {Drives.Count} ổ đĩa (smartctl).")
                : AppLanguageManager.T(
                    $"Detected {Drives.Count} drive(s) (Windows Storage WMI).",
                    $"Đã phát hiện {Drives.Count} ổ đĩa (Windows Storage WMI).");
        }
        catch (Exception ex)
        {
            HasBannerWarning = true;
            BannerWarningMessage = AppLanguageManager.T(
                $"Error scanning drives: {ex.Message}",
                $"Lỗi khi quét ổ đĩa: {ex.Message}");
            StatusMessage = AppLanguageManager.T("Drive scan failed.", "Quét ổ đĩa thất bại.");
        }
        finally
        {
            IsScanning = false;
        }
    }

    public async Task RefreshTemperaturesAsync()
    {
        if (IsScanning || _isRefreshingTemperatures || Drives.Count == 0)
        {
            return;
        }

        _isRefreshingTemperatures = true;
        try
        {
            var result = await _smartctlService.ScanDrivesAsync(
                string.IsNullOrWhiteSpace(CustomSmartctlPath) ? null : CustomSmartctlPath);

            var selectedDeviceName = SelectedDrive?.DeviceName;

            for (var i = 0; i < Drives.Count; i++)
            {
                var current = Drives[i];
                var updated = result.Drives.FirstOrDefault(d =>
                    string.Equals(d.DeviceName, current.DeviceName, StringComparison.OrdinalIgnoreCase));

                if (updated is null)
                {
                    continue;
                }

                if (!string.Equals(current.TemperatureText, updated.TemperatureText, StringComparison.Ordinal)
                    || current.TemperatureCelsius != updated.TemperatureCelsius)
                {
                    var patched = current with
                    {
                        TemperatureText = updated.TemperatureText,
                        TemperatureCelsius = updated.TemperatureCelsius
                    };
                    Drives[i] = patched;

                    if (string.Equals(selectedDeviceName, current.DeviceName, StringComparison.OrdinalIgnoreCase))
                    {
                        SelectedDrive = patched;
                    }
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
    private void BrowseSmartctl()
    {
        var dialog = new OpenFileDialog
        {
            Title = AppLanguageManager.T("Select smartctl.exe", "Chọn tệp smartctl.exe"),
            Filter = AppLanguageManager.T("smartctl.exe|smartctl.exe|Executable (*.exe)|*.exe", "smartctl.exe|smartctl.exe|Tệp thực thi (*.exe)|*.exe")
        };

        if (dialog.ShowDialog() == true)
        {
            CustomSmartctlPath = dialog.FileName;
            _ = ScanAsync();
        }
    }
}
