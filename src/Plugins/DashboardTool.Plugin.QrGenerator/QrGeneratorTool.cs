using System.Windows;
using DashboardTool.Core.Interfaces;
using DashboardTool.Plugin.QrGenerator.Views;

namespace DashboardTool.Plugin.QrGenerator;

public sealed class QrGeneratorTool : ITool
{
    public string Id => "qr-generator";
    public string Name => "QR Generator";
    public string Category => "Images & Documents";
    public string Icon => "QrCode24";
    public string Description => "Generate QR codes offline (Text, Wi-Fi, vCard, VietQR), add logo, export PNG/SVG and batch CSV.";

    public FrameworkElement CreateView() => new QrGeneratorView();
}
