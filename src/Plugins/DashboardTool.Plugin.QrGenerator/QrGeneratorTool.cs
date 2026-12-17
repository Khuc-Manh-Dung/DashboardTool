using System.Windows;
using DashboardTool.Core.Interfaces;
using DashboardTool.Core.Services;
using DashboardTool.Plugin.QrGenerator.Views;

namespace DashboardTool.Plugin.QrGenerator;

public sealed class QrGeneratorTool : ITool
{
    public string Id => "qr-generator";
    public string Name => AppLanguageManager.T("QR Generator", "Tạo mã QR");
    public string Category => AppLanguageManager.T("Images & Documents", "Hình ảnh & Tài liệu");
    public string Icon => "QrCode24";
    public string Description => AppLanguageManager.T(
        "Create QR codes for links, Wi-Fi, contacts, and bank transfers.",
        "Tạo mã QR cho liên kết, Wi-Fi, danh thiếp và chuyển khoản.");

    public FrameworkElement CreateView() => new QrGeneratorView();
}
