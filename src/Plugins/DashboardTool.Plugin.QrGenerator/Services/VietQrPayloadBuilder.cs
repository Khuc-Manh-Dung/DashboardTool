using System.Globalization;
using System.Text;
using DashboardTool.Plugin.QrGenerator.Models;

namespace DashboardTool.Plugin.QrGenerator.Services;

/// <summary>
/// Builds EMVCo / NAPAS VietQR compliant payloads and computes CRC-16/CCITT-FALSE checksums.
/// </summary>
public static class VietQrPayloadBuilder
{
    public const string NapasGuid = "A000000727";
    public const string ServiceTransferToAccount = "QRIBFTTA";
    public const string ServiceTransferToCard = "QRIBFTTC";
    public const string CurrencyVnd = "704";
    public const string CountryVietnam = "VN";

    public static IReadOnlyList<BankInfo> PopularBanks { get; } =
    [
        new("VCB", "Vietcombank", "970436"),
        new("TCB", "Techcombank", "970407"),
        new("MB", "MB Bank", "970422"),
        new("BIDV", "BIDV", "970418"),
        new("ICB", "VietinBank", "970415"),
        new("ACB", "ACB", "970416"),
        new("VPB", "VPBank", "970432"),
        new("TPB", "TPBank", "970423"),
        new("VBA", "Agribank", "970405"),
        new("STB", "Sacombank", "970403"),
        new("VIB", "VIB", "970441"),
        new("HDB", "HDBank", "970437"),
        new("MSB", "MSB", "970426"),
        new("OCB", "OCB", "970448"),
        new("SHB", "SHB", "970443"),
        new("SEAB", "SeABank", "970440"),
        new("EIB", "Eximbank", "970431"),
        new("LPB", "LPBank", "970449"),
        new("CAKE", "Cake by VPBank", "546034"),
        new("TIMO", "Timo", "963388")
    ];

    public static string FormatTlv(string tag, string value)
    {
        if (string.IsNullOrEmpty(tag) || tag.Length != 2)
        {
            throw new ArgumentException("EMVCo tag must be 2 characters.", nameof(tag));
        }

        var length = value.Length;
        if (length > 99)
        {
            throw new ArgumentException($"Value for tag '{tag}' exceeds 99 characters.", nameof(value));
        }

        return $"{tag}{length:D2}{value}";
    }

    public static string BuildPayload(
        string bankBin,
        string accountNumber,
        decimal? amountVnd = null,
        string? description = null,
        bool isCardNumber = false)
    {
        var cleanBin = (bankBin ?? string.Empty).Trim();
        var cleanAccount = (accountNumber ?? string.Empty).Trim();

        if (cleanBin.Length < 6 || !cleanBin.All(char.IsDigit))
        {
            throw new ArgumentException("Mã BIN ngân hàng phải gồm ít nhất 6 chữ số.", nameof(bankBin));
        }

        if (string.IsNullOrWhiteSpace(cleanAccount))
        {
            throw new ArgumentException("Số tài khoản không được để trống.", nameof(accountNumber));
        }

        var hasAmount = amountVnd.HasValue && amountVnd.Value > 0;

        // Tag 00: Payload Format Indicator ("01")
        // Tag 01: Point of Initiation Method ("11" = static, "12" = dynamic with amount)
        var sb = new StringBuilder();
        sb.Append(FormatTlv("00", "01"));
        sb.Append(FormatTlv("01", hasAmount ? "12" : "11"));

        // Tag 38: Merchant Account Information (NAPAS VietQR)
        var beneficiarySub = FormatTlv("00", cleanBin) + FormatTlv("01", cleanAccount);
        var serviceCode = isCardNumber ? ServiceTransferToCard : ServiceTransferToAccount;
        var merchantAccountInfo =
            FormatTlv("00", NapasGuid) +
            FormatTlv("01", beneficiarySub) +
            FormatTlv("02", serviceCode);
        sb.Append(FormatTlv("38", merchantAccountInfo));

        // Tag 53: Transaction Currency (704 = VND)
        sb.Append(FormatTlv("53", CurrencyVnd));

        // Tag 54: Transaction Amount (optional)
        if (hasAmount)
        {
            var amountText = decimal.Truncate(amountVnd!.Value) == amountVnd.Value
                ? decimal.Truncate(amountVnd.Value).ToString(CultureInfo.InvariantCulture)
                : amountVnd.Value.ToString("0.##", CultureInfo.InvariantCulture);
            sb.Append(FormatTlv("54", amountText));
        }

        // Tag 58: Country Code ("VN")
        sb.Append(FormatTlv("58", CountryVietnam));

        // Tag 62: Additional Data Field Template (subtag 08 = Purpose of Transaction)
        if (!string.IsNullOrWhiteSpace(description))
        {
            var trimmedDesc = description.Trim();
            if (trimmedDesc.Length > 95)
            {
                trimmedDesc = trimmedDesc[..95];
            }
            var additionalData = FormatTlv("08", trimmedDesc);
            sb.Append(FormatTlv("62", additionalData));
        }

        // Tag 63: CRC16-CCITT-FALSE over entire payload + "6304"
        var dataToCrc = sb.ToString() + "6304";
        var crc = ComputeCrc16CcittFalse(Encoding.UTF8.GetBytes(dataToCrc));
        return dataToCrc + crc;
    }

    /// <summary>
    /// Computes CRC-16/CCITT-FALSE (polynomial 0x1021, initial value 0xFFFF, no reflection, no final XOR).
    /// </summary>
    public static string ComputeCrc16CcittFalse(ReadOnlySpan<byte> data)
    {
        ushort crc = 0xFFFF;
        const ushort polynomial = 0x1021;

        foreach (var b in data)
        {
            crc ^= (ushort)(b << 8);
            for (var i = 0; i < 8; i++)
            {
                if ((crc & 0x8000) != 0)
                {
                    crc = (ushort)((crc << 1) ^ polynomial);
                }
                else
                {
                    crc <<= 1;
                }
            }
        }

        return crc.ToString("X4", CultureInfo.InvariantCulture);
    }
}
