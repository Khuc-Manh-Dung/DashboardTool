using System.Globalization;
using System.Text;
using DashboardTool.VietnameseEncoding.Models;

namespace DashboardTool.VietnameseEncoding;

/// <summary>
/// Heuristic detector that suggests the most likely Vietnamese source encoding.
/// Intended purely as a user-facing hint; callers should always allow manual override.
/// </summary>
public static class VietnameseEncodingDetector
{
    private static readonly HashSet<char> CombiningDiacritics =
    [
        '\u0300', // grave
        '\u0301', // acute
        '\u0302', // circumflex
        '\u0303', // tilde
        '\u0306', // breve
        '\u0309', // hook above
        '\u031B', // horn
        '\u0323'  // dot below
    ];

    private static readonly HashSet<char> VietnameseOnlyUnicodeChars =
    [
        'ă', 'Ă', 'đ', 'Đ', 'ơ', 'Ơ', 'ư', 'Ư',
        'ả', 'Ả', 'ạ', 'Ạ', 'ằ', 'Ằ', 'ẳ', 'Ẳ', 'ẵ', 'Ẵ', 'ắ', 'Ắ', 'ặ', 'Ặ',
        'ầ', 'Ầ', 'ẩ', 'Ẩ', 'ẫ', 'Ẫ', 'ấ', 'Ấ', 'ậ', 'Ậ',
        'ẻ', 'Ẻ', 'ẽ', 'Ẽ', 'ẹ', 'Ẹ', 'ề', 'Ề', 'ể', 'Ể', 'ễ', 'Ễ', 'ế', 'Ế', 'ệ', 'Ệ',
        'ỉ', 'Ỉ', 'ĩ', 'Ĩ', 'ị', 'Ị',
        'ỏ', 'Ỏ', 'ọ', 'Ọ', 'ồ', 'Ồ', 'ổ', 'Ổ', 'ỗ', 'Ỗ', 'ố', 'Ố', 'ộ', 'Ộ',
        'ờ', 'Ờ', 'ở', 'Ở', 'ỡ', 'Ỡ', 'ớ', 'Ớ', 'ợ', 'Ợ',
        'ủ', 'Ủ', 'ũ', 'Ũ', 'ụ', 'Ụ', 'ừ', 'Ừ', 'ử', 'Ử', 'ữ', 'Ữ', 'ứ', 'Ứ', 'ự', 'Ự',
        'ỳ', 'Ỳ', 'ỷ', 'Ỷ', 'ỹ', 'Ỹ', 'ỵ', 'Ỵ'
    ];

    private static readonly HashSet<char> Tcvn3ExclusiveChars =
    [
        '\u00A1', '\u00A2', '\u00A3', '\u00A4', '\u00A5', '\u00A6', '\u00A7',
        '\u00A8', '\u00A9', '\u00AA', '\u00AB', '\u00AC', '\u00AD', '\u00AE',
        '\u00B5', '\u00B6', '\u00B7', '\u00B8', '\u00B9',
        '\u00BB', '\u00BC', '\u00BD', '\u00BE',
        '\u00C6', '\u00C7', '\u00C8', '\u00C9', '\u00CA', '\u00CB', '\u00CC',
        '\u00CE', '\u00CF', '\u00D0', '\u00D1', '\u00D2', '\u00D3', '\u00D4',
        '\u00D5', '\u00D6', '\u00D7', '\u00D8', '\u00DC', '\u00DD', '\u00DE',
        '\u00DF', '\u00E4', '\u00E5', '\u00E6', '\u00E7', '\u00EB', '\u00EF',
        '\u00F1', '\u00F2', '\u00F3', '\u00F4', '\u00F5', '\u00F6', '\u00F7',
        '\u00F8', '\u00F9', '\u00FA', '\u00FB', '\u00FC', '\u00FD', '\u00FE'
    ];

    private static readonly string[] VniBigramMarkers =
    [
        "a\u00F8", "a\u00F9", "a\u00FB", "a\u00F5", "a\u00EF",
        "a\u00EA", "a\u00E8", "a\u00E9", "a\u00FA", "a\u00FC", "a\u00EB",
        "a\u00E2", "a\u00E0", "a\u00E1", "a\u00E5", "a\u00E3", "a\u00E4",
        "e\u00F8", "e\u00F9", "e\u00FB", "e\u00F5", "e\u00EF",
        "e\u00E2", "e\u00E0", "e\u00E1", "e\u00E5", "e\u00E3", "e\u00E4",
        "o\u00F8", "o\u00F9", "o\u00FB", "o\u00F5", "o\u00EF",
        "o\u00E2", "o\u00E0", "o\u00E1", "o\u00E5", "o\u00E3", "o\u00E4",
        "\u00F4\u00F8", "\u00F4\u00F9", "\u00F4\u00FB", "\u00F4\u00F5", "\u00F4\u00EF",
        "u\u00F8", "u\u00F9", "u\u00FB", "u\u00F5", "u\u00EF",
        "\u00F6\u00F8", "\u00F6\u00F9", "\u00F6\u00FB", "\u00F6\u00F5", "\u00F6\u00EF",
        "y\u00F8", "y\u00F9", "y\u00FB", "y\u00F5",
        "A\u00D8", "A\u00D9", "A\u00DB", "A\u00D5", "A\u00CF",
        "A\u00CA", "A\u00C8", "A\u00C9", "A\u00DA", "A\u00DC", "A\u00CB",
        "A\u00C2", "A\u00C0", "A\u00C1", "A\u00C5", "A\u00C3", "A\u00C4",
        "E\u00D8", "E\u00D9", "E\u00DB", "E\u00D5", "E\u00CF",
        "E\u00C2", "E\u00C0", "E\u00C1", "E\u00C5", "E\u00C3", "E\u00C4",
        "O\u00D8", "O\u00D9", "O\u00DB", "O\u00D5", "O\u00CF",
        "O\u00C2", "O\u00C0", "O\u00C1", "O\u00C5", "O\u00C3", "O\u00C4",
        "\u00D4\u00D8", "\u00D4\u00D9", "\u00D4\u00DB", "\u00D4\u00D5", "\u00D4\u00CF",
        "U\u00D8", "U\u00D9", "U\u00DB", "U\u00D5", "U\u00CF",
        "\u00D6\u00D8", "\u00D6\u00D9", "\u00D6\u00DB", "\u00D6\u00D5", "\u00D6\u00CF",
        "Y\u00D8", "Y\u00D9", "Y\u00DB", "Y\u00D5"
    ];

    public static VietnameseEncodingType Detect(string input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return VietnameseEncodingType.UnicodeComposed;
        }

        // 1. Check for UTF-8 misread as Windows-1252 (e.g. "Ã ", "á»", "Ä‘", "Æ°", "Æ¡")
        var mojibakeScore = CountUtf8AsCp1252Markers(input);
        if (mojibakeScore >= 2 || (mojibakeScore >= 1 && VietnameseEncodingConverter.TryFixUtf8AsWindows1252(input, out var fixedText) && fixedText != input && ContainsVietnameseUnicode(fixedText)))
        {
            return VietnameseEncodingType.Utf8AsWindows1252;
        }

        // 2. Check for Unicode Decomposed (NFD) combining marks
        var combiningCount = 0;
        var unicodeVnCount = 0;
        foreach (var ch in input)
        {
            if (CombiningDiacritics.Contains(ch))
            {
                combiningCount++;
            }
            else if (VietnameseOnlyUnicodeChars.Contains(ch))
            {
                unicodeVnCount++;
            }
        }

        if (combiningCount > 0)
        {
            return VietnameseEncodingType.UnicodeDecomposed;
        }

        // 3. Score VNI vs TCVN3 vs already-valid Unicode NFC
        var vniScore = 0;
        foreach (var bigram in VniBigramMarkers)
        {
            var idx = 0;
            while ((idx = input.IndexOf(bigram, idx, StringComparison.Ordinal)) >= 0)
            {
                vniScore += 3;
                idx += bigram.Length;
            }
        }

        var tcvnScore = 0;
        foreach (var ch in input)
        {
            if (Tcvn3ExclusiveChars.Contains(ch))
            {
                tcvnScore++;
            }
            if (ch is '\u00F1' or '\u00D1' or '\u00F4' or '\u00D4' or '\u00F6' or '\u00D6')
            {
                vniScore++;
            }
        }

        // If text already contains clear Vietnamese-specific Unicode NFC chars and no strong legacy pattern
        if (unicodeVnCount > 0 && vniScore < unicodeVnCount * 2 && tcvnScore < unicodeVnCount * 2)
        {
            return VietnameseEncodingType.UnicodeComposed;
        }

        if (vniScore >= 2 && vniScore >= tcvnScore)
        {
            return VietnameseEncodingType.VniWindows;
        }

        if (tcvnScore >= 1)
        {
            return VietnameseEncodingType.Tcvn3;
        }

        return VietnameseEncodingType.UnicodeComposed;
    }

    private static int CountUtf8AsCp1252Markers(string input)
    {
        var score = 0;
        for (var i = 0; i < input.Length - 1; i++)
        {
            var c1 = input[i];
            var c2 = input[i + 1];

            // Common 2-byte UTF-8 prefixes in CP1252: Ã (0xC3), Ä (0xC4), Æ (0xC6), á (0xE1 + »/º)
            if (c1 is 'Ã' or 'Ä' or 'Å' or 'Æ')
            {
                if (c2 is >= '\u0080' and <= '\u00BF' or '\u2018' or '\u2019' or '\u201C' or '\u201D' or '\u0152' or '\u0153' or '\u0160' or '\u0161' or '\u0178' or '\u017D' or '\u017E' or '\u0192' or '\u02C6' or '\u02DC' or '\u2013' or '\u2014' or '\u201A' or '\u201E' or '\u2020' or '\u2021' or '\u2022' or '\u2026' or '\u2030' or '\u2039' or '\u203A' or '\u20AC' or '\u2122')
                {
                    score += 2;
                }
            }
            else if (c1 == 'á' && (c2 is 'º' or '»'))
            {
                score += 3;
            }
        }

        return score;
    }

    private static bool ContainsVietnameseUnicode(string text)
    {
        foreach (var ch in text)
        {
            if (VietnameseOnlyUnicodeChars.Contains(ch))
            {
                return true;
            }
        }

        return false;
    }
}
