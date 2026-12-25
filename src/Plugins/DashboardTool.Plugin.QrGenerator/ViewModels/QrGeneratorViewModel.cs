using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DashboardTool.Core.Helpers;
using DashboardTool.Core.Services;
using DashboardTool.Plugin.QrGenerator.Models;
using DashboardTool.Plugin.QrGenerator.Services;
using Microsoft.Win32;
using QRCoder;

namespace DashboardTool.Plugin.QrGenerator.ViewModels;

public sealed record ContentTypeOption(QrContentType Type, string DisplayName);
public sealed record WifiSecurityOption(WifiSecurityType Security, string DisplayName);
public sealed record EccOption(QRCodeGenerator.ECCLevel Level, string DisplayName);
public sealed record QrStyleOption(QrVisualStyle Style, string DisplayName);

public sealed partial class QrGeneratorViewModel : ObservableObject
{
    private readonly QrRenderService _renderService = new();
    private readonly DispatcherTimer _previewDebounceTimer;
    private byte[]? _latestPngBytes;

    public IReadOnlyList<ContentTypeOption> ContentTypes { get; } =
    [
        new(QrContentType.TextOrUrl, AppLanguageManager.T("Text / Link", "Văn bản / Link")),
        new(QrContentType.Wifi, "Wi-Fi"),
        new(QrContentType.VCard, AppLanguageManager.T("Contact Card (vCard)", "Danh thiếp (vCard)")),
        new(QrContentType.VietQr, AppLanguageManager.T("VietQR Bank Transfer", "VietQR chuyển khoản"))
    ];

    public string ContentTypeLabel => AppLanguageManager.T("QR Content Type", "Loại nội dung mã QR");
    public string TextUrlLabel => AppLanguageManager.T("Text or URL (UTF-8)", "Văn bản hoặc đường dẫn (UTF-8)");
    public string WifiNameLabel => AppLanguageManager.T("Wi-Fi Name (SSID)", "Tên mạng Wi-Fi (SSID)");
    public string SecurityLabel => AppLanguageManager.T("Security", "Kiểu bảo mật");
    public string PasswordLabel => AppLanguageManager.T("Password", "Mật khẩu");
    public string HiddenWifiLabel => AppLanguageManager.T("Hidden network (Hidden SSID)", "Mạng ẩn (Hidden SSID)");
    public string FullNameLabel => AppLanguageManager.T("Full Name *", "Họ và tên *");
    public string PhoneLabel => AppLanguageManager.T("Phone", "Số điện thoại");
    public string OrgLabel => AppLanguageManager.T("Organization", "Công ty / Tổ chức");
    public string TitleLabel => AppLanguageManager.T("Title", "Chức danh");
    public string AddressLabel => AppLanguageManager.T("Address", "Địa chỉ");
    public string BankLabel => AppLanguageManager.T("Bank (NAPAS)", "Ngân hàng (NAPAS)");
    public string BinLabel => AppLanguageManager.T("BIN (6 digits) *", "Mã BIN (6 số) *");
    public string AccountLabel => AppLanguageManager.T("Account Number *", "Số tài khoản *");
    public string AmountLabel => AppLanguageManager.T("Amount (VND, optional)", "Số tiền (VNĐ, tùy chọn)");
    public string NoteLabel => AppLanguageManager.T("Transfer Note (optional)", "Nội dung chuyển khoản (tùy chọn)");
    public string SavePngText => AppLanguageManager.T("Save PNG...", "Lưu PNG...");
    public string CopyImageText => AppLanguageManager.T("Copy Image", "Copy ảnh");
    public IReadOnlyList<QrStyleOption> AvailableStyles { get; } =
    [
        new(QrVisualStyle.Square, AppLanguageManager.T("Classic Square", "Vuông cổ điển")),
        new(QrVisualStyle.Dots, AppLanguageManager.T("Rounded Dots", "Chấm tròn")),
        new(QrVisualStyle.Diamond, AppLanguageManager.T("Diamond", "Hình thoi")),
        new(QrVisualStyle.Fluid, AppLanguageManager.T("Fluid Connected", "Nối liền mềm mại"))
    ];

    public string StyleLabel => AppLanguageManager.T("QR Style", "Kiểu mã QR");
    public string LogoLabel => AppLanguageManager.T("Center Logo (optional)", "Chèn ảnh/logo ở giữa (tùy chọn)");
    public string SelectLogoText => AppLanguageManager.T("Select Image...", "Chọn ảnh...");
    public string ClearLogoText => AppLanguageManager.T("Clear", "Xóa");

    [ObservableProperty]
    private QrStyleOption _selectedStyle;

    public IReadOnlyList<WifiSecurityOption> WifiSecurities { get; } =
    [
        new(WifiSecurityType.Wpa, "WPA / WPA2 / WPA3"),
        new(WifiSecurityType.Wep, "WEP"),
        new(WifiSecurityType.None, AppLanguageManager.T("No password", "Không mật khẩu"))
    ];

    public IReadOnlyList<EccOption> EccLevels { get; } =
    [
        new(QRCodeGenerator.ECCLevel.L, AppLanguageManager.T("L (Low - 7%)", "L (Thấp - 7%)")),
        new(QRCodeGenerator.ECCLevel.M, AppLanguageManager.T("M (Medium - 15%)", "M (Trung bình - 15%)")),
        new(QRCodeGenerator.ECCLevel.Q, AppLanguageManager.T("Q (Quartile - 25%)", "Q (Khá cao - 25%)")),
        new(QRCodeGenerator.ECCLevel.H, AppLanguageManager.T("H (High - 30%)", "H (Cao - 30%)"))
    ];

    public string SaveSvgText => AppLanguageManager.T("Save SVG...", "Lưu SVG...");

    public IReadOnlyList<BankInfo> Banks => VietQrPayloadBuilder.PopularBanks;

    [ObservableProperty]
    private ContentTypeOption _selectedContentType;

    // Text / Link
    [ObservableProperty]
    private string _plainText = "https://example.com";

    // Wi-Fi
    [ObservableProperty]
    private string _wifiSsid = string.Empty;

    [ObservableProperty]
    private string _wifiPassword = string.Empty;

    [ObservableProperty]
    private WifiSecurityOption _selectedWifiSecurity;

    [ObservableProperty]
    private bool _wifiHidden;

    // vCard
    [ObservableProperty]
    private string _vCardFullName = string.Empty;

    [ObservableProperty]
    private string _vCardPhone = string.Empty;

    [ObservableProperty]
    private string _vCardEmail = string.Empty;

    [ObservableProperty]
    private string _vCardOrganization = string.Empty;

    [ObservableProperty]
    private string _vCardTitle = string.Empty;

    [ObservableProperty]
    private string _vCardWebsite = string.Empty;

    [ObservableProperty]
    private string _vCardAddress = string.Empty;

    // VietQR
    [ObservableProperty]
    private BankInfo? _selectedBank;

    [ObservableProperty]
    private string _vietQrBin = "970436";

    [ObservableProperty]
    private string _vietQrAccount = string.Empty;

    [ObservableProperty]
    private string _vietQrAmountText = string.Empty;

    [ObservableProperty]
    private string _vietQrDescription = string.Empty;

    // Appearance
    [ObservableProperty]
    private int _pixelsPerModule = 12;

    [ObservableProperty]
    private string _foregroundHex = "#000000";

    [ObservableProperty]
    private string _backgroundHex = "#FFFFFF";

    [ObservableProperty]
    private EccOption _selectedEccLevel;

    [ObservableProperty]
    private string _logoPath = string.Empty;

    // Preview & Status
    [ObservableProperty]
    private BitmapSource? _previewImage;

    [ObservableProperty]
    private string _currentPayload = string.Empty;

    [ObservableProperty]
    private bool _hasContrastWarning;

    [ObservableProperty]
    private string _contrastWarningMessage = string.Empty;

    [ObservableProperty]
    private string _statusMessage = AppLanguageManager.T(
        "Enter content to preview the QR code.",
        "Nhập nội dung để xem trước mã QR.");

    [ObservableProperty]
    private bool _isBatchRunning;

    [ObservableProperty]
    private int _batchProgress;

    [ObservableProperty]
    private int _batchMax = 1;

    public bool IsTextMode => SelectedContentType.Type == QrContentType.TextOrUrl;
    public bool IsWifiMode => SelectedContentType.Type == QrContentType.Wifi;
    public bool IsVCardMode => SelectedContentType.Type == QrContentType.VCard;
    public bool IsVietQrMode => SelectedContentType.Type == QrContentType.VietQr;
    public bool HasLogo => !string.IsNullOrWhiteSpace(LogoPath) && File.Exists(LogoPath);
    public bool CanChooseEcc => !HasLogo;

    public QrGeneratorViewModel()
    {
        _selectedContentType = ContentTypes[0];
        _selectedWifiSecurity = WifiSecurities[0];
        _selectedEccLevel = EccLevels[1]; // M
        _selectedStyle = AvailableStyles[0];
        _selectedBank = Banks[0];
        _previewDebounceTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(150)
        };
        _previewDebounceTimer.Tick += (_, _) =>
        {
            _previewDebounceTimer.Stop();
            RefreshPreview();
        };
        RefreshPreview();
    }

    private void SchedulePreviewRefresh()
    {
        _previewDebounceTimer.Stop();
        _previewDebounceTimer.Start();
    }

    partial void OnSelectedContentTypeChanged(ContentTypeOption value)
    {
        OnPropertyChanged(nameof(IsTextMode));
        OnPropertyChanged(nameof(IsWifiMode));
        OnPropertyChanged(nameof(IsVCardMode));
        OnPropertyChanged(nameof(IsVietQrMode));
        RefreshPreview();
    }

    partial void OnSelectedBankChanged(BankInfo? value)
    {
        if (value is not null)
        {
            VietQrBin = value.Bin;
        }
    }

    partial void OnPlainTextChanged(string value) => SchedulePreviewRefresh();
    partial void OnWifiSsidChanged(string value) => SchedulePreviewRefresh();
    partial void OnWifiPasswordChanged(string value) => SchedulePreviewRefresh();
    partial void OnSelectedWifiSecurityChanged(WifiSecurityOption value) => SchedulePreviewRefresh();
    partial void OnWifiHiddenChanged(bool value) => SchedulePreviewRefresh();
    partial void OnVCardFullNameChanged(string value) => SchedulePreviewRefresh();
    partial void OnVCardPhoneChanged(string value) => SchedulePreviewRefresh();
    partial void OnVCardEmailChanged(string value) => SchedulePreviewRefresh();
    partial void OnVCardOrganizationChanged(string value) => SchedulePreviewRefresh();
    partial void OnVCardTitleChanged(string value) => SchedulePreviewRefresh();
    partial void OnVCardWebsiteChanged(string value) => SchedulePreviewRefresh();
    partial void OnVCardAddressChanged(string value) => SchedulePreviewRefresh();
    partial void OnVietQrBinChanged(string value) => SchedulePreviewRefresh();
    partial void OnVietQrAccountChanged(string value) => SchedulePreviewRefresh();
    partial void OnVietQrAmountTextChanged(string value) => SchedulePreviewRefresh();
    partial void OnVietQrDescriptionChanged(string value) => SchedulePreviewRefresh();
    partial void OnPixelsPerModuleChanged(int value) => SchedulePreviewRefresh();
    partial void OnForegroundHexChanged(string value) => SchedulePreviewRefresh();
    partial void OnBackgroundHexChanged(string value) => SchedulePreviewRefresh();
    partial void OnSelectedEccLevelChanged(EccOption value) => SchedulePreviewRefresh();
    partial void OnSelectedStyleChanged(QrStyleOption value) => SchedulePreviewRefresh();

    partial void OnLogoPathChanged(string value)
    {
        OnPropertyChanged(nameof(HasLogo));
        OnPropertyChanged(nameof(CanChooseEcc));
        if (HasLogo)
        {
            SelectedEccLevel = EccLevels[3]; // Auto H
        }
        RefreshPreview();
    }

    [RelayCommand]
    private void SetForegroundPreset(string hex) => ForegroundHex = hex;

    [RelayCommand]
    private void BrowseLogo()
    {
        var dialog = new OpenFileDialog
        {
            Title = AppLanguageManager.T("Select center logo image for QR code", "Chọn ảnh logo chèn vào giữa mã QR"),
            Filter = AppLanguageManager.T("Image files|*.png;*.jpg;*.jpeg;*.webp", "Tệp ảnh|*.png;*.jpg;*.jpeg;*.webp")
        };

        if (dialog.ShowDialog() == true)
        {
            LogoPath = dialog.FileName;
        }
    }

    [RelayCommand]
    private void ClearLogo() => LogoPath = string.Empty;

    [RelayCommand]
    private void SavePng()
    {
        if (string.IsNullOrWhiteSpace(CurrentPayload) || _latestPngBytes is null)
        {
            StatusMessage = AppLanguageManager.T("No valid QR code to save.", "Chưa có mã QR hợp lệ để lưu.");
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = AppLanguageManager.T("Save QR code as PNG", "Lưu mã QR dạng PNG"),
            Filter = AppLanguageManager.T("PNG Image (*.png)|*.png", "Ảnh PNG (*.png)|*.png"),
            FileName = $"qr-{DateTime.Now:yyyyMMdd-HHmmss}.png"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var outputPath = FilePathHelper.GetUniqueFilePath(dialog.FileName);
        File.WriteAllBytes(outputPath, _latestPngBytes);
        StatusMessage = AppLanguageManager.T($"Saved PNG: {outputPath}", $"Đã lưu PNG: {outputPath}");
    }

    [RelayCommand]
    private void SaveSvg()
    {
        if (string.IsNullOrWhiteSpace(CurrentPayload))
        {
            StatusMessage = AppLanguageManager.T("No valid QR code to save.", "Chưa có mã QR hợp lệ để lưu.");
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = AppLanguageManager.T("Save QR code as SVG", "Lưu mã QR dạng SVG"),
            Filter = AppLanguageManager.T("SVG Vector (*.svg)|*.svg", "Đồ họa vector SVG (*.svg)|*.svg"),
            FileName = $"qr-{DateTime.Now:yyyyMMdd-HHmmss}.svg"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var svg = _renderService.RenderSvg(CurrentPayload, BuildOptions());
        var outputPath = FilePathHelper.GetUniqueFilePath(dialog.FileName);
        File.WriteAllText(outputPath, svg, Encoding.UTF8);
        StatusMessage = AppLanguageManager.T($"Saved SVG: {outputPath}", $"Đã lưu SVG: {outputPath}");
    }

    [RelayCommand]
    private void CopyToClipboard()
    {
        if (PreviewImage is null)
        {
            StatusMessage = AppLanguageManager.T("No QR image to copy.", "Chưa có ảnh QR để copy.");
            return;
        }

        Clipboard.SetImage(PreviewImage);
        StatusMessage = AppLanguageManager.T("Copied QR image to Clipboard.", "Đã copy ảnh mã QR vào Clipboard.");
    }

    [RelayCommand]
    private async Task BatchGenerateFromCsvAsync()
    {
        if (IsBatchRunning)
        {
            return;
        }

        var csvDialog = new OpenFileDialog
        {
            Title = "Chọn tệp CSV (cột: filename,content hoặc 1 cột content)",
            Filter = "Tệp CSV (*.csv)|*.csv|Tất cả tệp|*.*"
        };

        if (csvDialog.ShowDialog() != true)
        {
            return;
        }

        var folderDialog = new OpenFolderDialog
        {
            Title = "Chọn thư mục lưu các mã QR hàng loạt"
        };

        if (folderDialog.ShowDialog() != true)
        {
            return;
        }

        IsBatchRunning = true;
        BatchProgress = 0;
        StatusMessage = "Đang tạo mã QR hàng loạt từ CSV...";

        var progress = new Progress<(int Completed, int Total, string CurrentName)>(p =>
        {
            BatchMax = Math.Max(1, p.Total);
            BatchProgress = p.Completed;
            StatusMessage = $"Đang tạo {p.Completed}/{p.Total}: {p.CurrentName}.png";
        });

        try
        {
            var created = await _renderService.GenerateBatchFromCsvAsync(
                csvDialog.FileName,
                folderDialog.FolderName,
                BuildOptions(),
                progress);
            StatusMessage = $"Đã tạo xong {created.Count} mã QR tại: {folderDialog.FolderName}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Lỗi tạo hàng loạt từ CSV: {ex.Message}";
        }
        finally
        {
            IsBatchRunning = false;
        }
    }

    private void RefreshPreview()
    {
        var warning = ColorContrastHelper.GetScanContrastWarning(ForegroundHex, BackgroundHex);
        HasContrastWarning = !string.IsNullOrWhiteSpace(warning);
        ContrastWarningMessage = warning ?? string.Empty;

        try
        {
            var payload = BuildCurrentPayload();
            CurrentPayload = payload;

            if (string.IsNullOrWhiteSpace(payload))
            {
                _latestPngBytes = null;
                PreviewImage = null;
                StatusMessage = AppLanguageManager.T(
                    "Please enter all required fields to generate the QR code.",
                    "Vui lòng nhập đầy đủ thông tin bắt buộc để tạo mã QR.");
                return;
            }

            var bytes = _renderService.RenderPngBytes(payload, BuildOptions());
            _latestPngBytes = bytes;
            PreviewImage = _renderService.BytesToBitmapSource(bytes);
            StatusMessage = HasLogo
                ? AppLanguageManager.T(
                    "Preview ready (auto error correction level H for center logo).",
                    "Xem trước sẵn sàng (tự động dùng mức sửa lỗi H do có chèn logo).")
                : AppLanguageManager.T("Preview ready.", "Xem trước sẵn sàng.");
        }
        catch (Exception ex)
        {
            _latestPngBytes = null;
            PreviewImage = null;
            CurrentPayload = string.Empty;
            StatusMessage = ex.Message;
        }
    }

    private string BuildCurrentPayload()
    {
        return SelectedContentType.Type switch
        {
            QrContentType.TextOrUrl => QrPayloadBuilder.BuildTextPayload(PlainText),
            QrContentType.Wifi => string.IsNullOrWhiteSpace(WifiSsid)
                ? string.Empty
                : QrPayloadBuilder.BuildWifiPayload(WifiSsid, WifiPassword, SelectedWifiSecurity.Security, WifiHidden),
            QrContentType.VCard => string.IsNullOrWhiteSpace(VCardFullName)
                ? string.Empty
                : QrPayloadBuilder.BuildVCardPayload(VCardFullName, VCardPhone, VCardEmail, VCardOrganization, VCardTitle, VCardWebsite, VCardAddress),
            QrContentType.VietQr => BuildVietQrFromInputs(),
            _ => string.Empty
        };
    }

    private string BuildVietQrFromInputs()
    {
        if (string.IsNullOrWhiteSpace(VietQrBin) || string.IsNullOrWhiteSpace(VietQrAccount))
        {
            return string.Empty;
        }

        decimal? amount = null;
        if (!string.IsNullOrWhiteSpace(VietQrAmountText))
        {
            var cleanAmount = VietQrAmountText.Replace(",", "").Replace(".", "").Trim();
            if (decimal.TryParse(cleanAmount, out var parsed) && parsed > 0)
            {
                amount = parsed;
            }
        }

        return VietQrPayloadBuilder.BuildPayload(VietQrBin, VietQrAccount, amount, VietQrDescription);
    }

    private QrGenerationOptions BuildOptions() =>
        new(PixelsPerModule, ForegroundHex, BackgroundHex, SelectedEccLevel.Level, HasLogo ? LogoPath : null, SelectedStyle.Style);
}
