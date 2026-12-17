using QRCoder;

namespace DashboardTool.Plugin.QrGenerator.Models;

public enum QrContentType
{
    TextOrUrl,
    Wifi,
    VCard,
    VietQr
}

public enum WifiSecurityType
{
    Wpa,
    Wep,
    None
}

public enum QrVisualStyle
{
    Square,
    Dots,
    Rounded,
    Fluid,
    ClassicEyesDots,
    Diamond,
    HorizontalBars,
    Gradient
}

public sealed record BankInfo(string Code, string Name, string Bin)
{
    public string DisplayName => $"{Code} - {Name} ({Bin})";
}

public sealed record QrGenerationOptions(
    int PixelsPerModule,
    string ForegroundHex,
    string BackgroundHex,
    QRCodeGenerator.ECCLevel EccLevel,
    string? LogoPath,
    QrVisualStyle Style = QrVisualStyle.Square);
