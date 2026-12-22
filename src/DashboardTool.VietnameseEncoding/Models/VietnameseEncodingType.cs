namespace DashboardTool.VietnameseEncoding.Models;

/// <summary>
/// Supported source encodings for converting Vietnamese text to precomposed Unicode (NFC).
/// </summary>
public enum VietnameseEncodingType
{
    AutoDetect,
    UnicodeComposed,
    UnicodeDecomposed,
    Tcvn3,
    VniWindows,
    Utf8AsWindows1252
}
