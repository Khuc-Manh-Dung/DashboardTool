namespace DashboardTool.VietnameseEncoding.Models;

/// <summary>
/// Result returned after converting Vietnamese text to Unicode NFC.
/// </summary>
public sealed record ConversionResult(
    string OutputText,
    VietnameseEncodingType DetectedEncoding,
    VietnameseEncodingType AppliedEncoding,
    bool Changed,
    int LostCharCount,
    string? WarningMessage);
