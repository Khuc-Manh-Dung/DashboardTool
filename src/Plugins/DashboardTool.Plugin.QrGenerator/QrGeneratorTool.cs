using System.Windows;
using DashboardTool.Core.Interfaces;
using DashboardTool.Plugin.QrGenerator.Views;

namespace DashboardTool.Plugin.QrGenerator;

public sealed class QrGeneratorTool : ITool
{
    public string Id => "qr-generator";
    public string Name => "Tạo mã QR";
    public string Category => "Hình ảnh & Tài liệu";
    public string Icon => "QrCode24";
    public string Description => "Tạo mã QR (Văn bản, Wi-Fi, vCard, VietQR) offline, chèn logo, xuất PNG/SVG và tạo hàng loạt từ CSV.";

    public FrameworkElement CreateView() => new QrGeneratorView();
}
