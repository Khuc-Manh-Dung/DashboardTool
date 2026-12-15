using System.Text;
using DashboardTool.Plugin.QrGenerator.Models;

namespace DashboardTool.Plugin.QrGenerator.Services;

/// <summary>
/// Builds standard QR payloads for Text/URL, Wi-Fi, and vCard (UTF-8).
/// </summary>
public static class QrPayloadBuilder
{
    public static string BuildTextPayload(string? text)
    {
        return text?.Trim() ?? string.Empty;
    }

    public static string BuildWifiPayload(
        string ssid,
        string? password,
        WifiSecurityType security,
        bool isHidden = false)
    {
        var cleanSsid = EscapeWifiField(ssid.Trim());
        var authType = security switch
        {
            WifiSecurityType.Wpa => "WPA",
            WifiSecurityType.Wep => "WEP",
            WifiSecurityType.None => "nopass",
            _ => "WPA"
        };

        var sb = new StringBuilder();
        sb.Append($"WIFI:T:{authType};S:{cleanSsid};");

        if (security != WifiSecurityType.None && !string.IsNullOrEmpty(password))
        {
            sb.Append($"P:{EscapeWifiField(password)};");
        }

        if (isHidden)
        {
            sb.Append("H:true;");
        }

        sb.Append(';');
        return sb.ToString();
    }

    public static string BuildVCardPayload(
        string fullName,
        string? phone,
        string? email,
        string? organization,
        string? title,
        string? website,
        string? address)
    {
        var sb = new StringBuilder();
        sb.AppendLine("BEGIN:VCARD");
        sb.AppendLine("VERSION:3.0");
        sb.AppendLine($"FN;CHARSET=UTF-8:{fullName.Trim()}");
        sb.AppendLine($"N;CHARSET=UTF-8:{fullName.Trim()};;;;");

        if (!string.IsNullOrWhiteSpace(organization))
        {
            sb.AppendLine($"ORG;CHARSET=UTF-8:{organization.Trim()}");
        }

        if (!string.IsNullOrWhiteSpace(title))
        {
            sb.AppendLine($"TITLE;CHARSET=UTF-8:{title.Trim()}");
        }

        if (!string.IsNullOrWhiteSpace(phone))
        {
            sb.AppendLine($"TEL;TYPE=CELL:{phone.Trim()}");
        }

        if (!string.IsNullOrWhiteSpace(email))
        {
            sb.AppendLine($"EMAIL:{email.Trim()}");
        }

        if (!string.IsNullOrWhiteSpace(website))
        {
            sb.AppendLine($"URL:{website.Trim()}");
        }

        if (!string.IsNullOrWhiteSpace(address))
        {
            sb.AppendLine($"ADR;CHARSET=UTF-8:;;{address.Trim()};;;;");
        }

        sb.Append("END:VCARD");
        return sb.ToString();
    }

    private static string EscapeWifiField(string value)
    {
        return value
            .Replace("\\", "\\\\")
            .Replace(";", "\\;")
            .Replace(",", "\\,")
            .Replace(":", "\\:");
    }
}
