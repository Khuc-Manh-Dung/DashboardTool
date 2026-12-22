namespace DashboardTool.VietnameseEncoding.Tables;

/// <summary>
/// Authoritative legacy Vietnamese character encoding tables.
///
/// Sources &amp; Licenses:
/// - TCVN3 (ABC / TCVN 5712:1993 VN3): Vietnamese National Standard TCVN 5712:1993,
///   cross-referenced with the public mapping tables from VietUnicode
///   (https://vietunicode.sourceforge.net/) and UniKey (Phạm Kim Long, GPL/public reference).
///   NOTE: Standard TCVN3 encodes 67 lowercase Vietnamese letters plus only 7 uppercase
///   modified letters (Ă, Â, Ê, Ô, Ơ, Ư, Đ) — 74 characters total. Uppercase letters with
///   tone marks depend on the font face (.VnXXXH) which stores them using lowercase code points.
/// - VNI Windows: VNI Software Co. legacy encoding table, cross-referenced with VietUnicode
///   (https://vietunicode.sourceforge.net/) and UniKey reference mappings (all 134 letters:
///   67 lowercase + 67 uppercase).
/// - Unicode NFD -&gt; NFC: Unicode Standard Annex #15 (UAX #15), Unicode License v3,
///   implemented via .NET's built-in <see cref="string.Normalize(System.Text.NormalizationForm)"/>.
/// - UTF-8 misread as Windows-1252: Microsoft Code Page 1252 (CP1252), via .NET's built-in
///   <see cref="System.Text.CodePagesEncodingProvider"/> (MIT License).
/// </summary>
public static class EncodingTables
{
    /// <summary>
    /// All 134 precomposed Vietnamese letters (67 lowercase + 67 uppercase, including đ/Đ).
    /// </summary>
    public const string AllVietnameseLetters =
        "àảãáạăằẳẵắặâầẩẫấậèẻẽéẹêềểễếệìỉĩíịòỏõóọôồổỗốộơờởỡớợùủũúụưừửữứựỳỷỹýỵđ" +
        "ÀẢÃÁẠĂẰẲẴẮẶÂẦẨẪẤẬÈẺẼÉẸÊỀỂỄẾỆÌỈĨÍỊÒỎÕÓỌÔỒỔỖỐỘƠỜỞỠỚỢÙỦŨÚỤƯỪỬỮỨỰỲỶỸÝỴĐ";

    /// <summary>
    /// TCVN3 (ABC / TCVN 5712:1993) to Unicode NFC mapping (74 characters: 67 lowercase + 7 uppercase).
    /// Keys are represented as the Unicode characters corresponding to their CP1252/Latin-1 byte values.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Tcvn3ToUnicode { get; } = new Dictionary<string, string>
    {
        // 7 uppercase special letters
        ["\u00A1"] = "Ă", // 0xA1 ¡
        ["\u00A2"] = "Â", // 0xA2 ¢
        ["\u00A3"] = "Ê", // 0xA3 £
        ["\u00A4"] = "Ô", // 0xA4 ¤
        ["\u00A5"] = "Ơ", // 0xA5 ¥
        ["\u00A6"] = "Ư", // 0xA6 ¦
        ["\u00A7"] = "Đ", // 0xA7 §

        // 7 lowercase special letters
        ["\u00A8"] = "ă", // 0xA8 ¨
        ["\u00A9"] = "â", // 0xA9 ©
        ["\u00AA"] = "ê", // 0xAA ª
        ["\u00AB"] = "ô", // 0xAB «
        ["\u00AC"] = "ơ", // 0xAC ¬
        ["\u00AD"] = "ư", // 0xAD (soft hyphen)
        ["\u00AE"] = "đ", // 0xAE ®

        // a
        ["\u00B5"] = "à", // 0xB5 µ
        ["\u00B6"] = "ả", // 0xB6 ¶
        ["\u00B7"] = "ã", // 0xB7 ·
        ["\u00B8"] = "á", // 0xB8 ¸
        ["\u00B9"] = "ạ", // 0xB9 ¹

        // ă
        ["\u00BB"] = "ằ", // 0xBB »
        ["\u00BC"] = "ẳ", // 0xBC ¼
        ["\u00BD"] = "ẵ", // 0xBD ½
        ["\u00BE"] = "ắ", // 0xBE ¾
        ["\u00C6"] = "ặ", // 0xC6 Æ

        // â
        ["\u00C7"] = "ầ", // 0xC7 Ç
        ["\u00C8"] = "ẩ", // 0xC8 È
        ["\u00C9"] = "ẫ", // 0xC9 É
        ["\u00CA"] = "ấ", // 0xCA Ê
        ["\u00CB"] = "ậ", // 0xCB Ë

        // e
        ["\u00CC"] = "è", // 0xCC Ì
        ["\u00CE"] = "ẻ", // 0xCE Î
        ["\u00CF"] = "ẽ", // 0xCF Ï
        ["\u00D0"] = "é", // 0xD0 Ð
        ["\u00D1"] = "ẹ", // 0xD1 Ñ

        // ê
        ["\u00D2"] = "ề", // 0xD2 Ò
        ["\u00D3"] = "ể", // 0xD3 Ó
        ["\u00D4"] = "ễ", // 0xD4 Ô
        ["\u00D5"] = "ế", // 0xD5 Õ
        ["\u00D6"] = "ệ", // 0xD6 Ö

        // i
        ["\u00D7"] = "ì", // 0xD7 ×
        ["\u00D8"] = "ỉ", // 0xD8 Ø
        ["\u00DC"] = "ĩ", // 0xDC Ü
        ["\u00DD"] = "í", // 0xDD Ý
        ["\u00DE"] = "ị", // 0xDE Þ

        // o
        ["\u00DF"] = "ò", // 0xDF ß
        ["\u00E1"] = "ỏ", // 0xE1 á
        ["\u00E2"] = "õ", // 0xE2 â
        ["\u00E3"] = "ó", // 0xE3 ã
        ["\u00E4"] = "ọ", // 0xE4 ä

        // ô
        ["\u00E5"] = "ồ", // 0xE5 å
        ["\u00E6"] = "ổ", // 0xE6 æ
        ["\u00E7"] = "ỗ", // 0xE7 ç
        ["\u00E8"] = "ố", // 0xE8 è
        ["\u00E9"] = "ộ", // 0xE9 é

        // ơ
        ["\u00EA"] = "ờ", // 0xEA ê
        ["\u00EB"] = "ở", // 0xEB ë
        ["\u00EC"] = "ỡ", // 0xEC ì
        ["\u00ED"] = "ớ", // 0xED í
        ["\u00EE"] = "ợ", // 0xEE î

        // u
        ["\u00EF"] = "ù", // 0xEF ï
        ["\u00F1"] = "ủ", // 0xF1 ñ
        ["\u00F2"] = "ũ", // 0xF2 ò
        ["\u00F3"] = "ú", // 0xF3 ó
        ["\u00F4"] = "ụ", // 0xF4 ô

        // ư
        ["\u00F5"] = "ừ", // 0xF5 õ
        ["\u00F6"] = "ử", // 0xF6 ö
        ["\u00F7"] = "ữ", // 0xF7 ÷
        ["\u00F8"] = "ứ", // 0xF8 ø
        ["\u00F9"] = "ự", // 0xF9 ù

        // y
        ["\u00FA"] = "ỳ", // 0xFA ú
        ["\u00FB"] = "ỷ", // 0xFB û
        ["\u00FC"] = "ỹ", // 0xFC ü
        ["\u00FD"] = "ý", // 0xFD ý
        ["\u00FE"] = "ỵ"  // 0xFE þ
    };

    /// <summary>
    /// VNI Windows to Unicode NFC mapping (all 134 characters: 67 lowercase + 67 uppercase).
    /// Must be applied in a single pass with longest-match-first priority.
    /// </summary>
    public static IReadOnlyDictionary<string, string> VniToUnicode { get; } = new Dictionary<string, string>
    {
        // đ / Đ
        ["\u00F1"] = "đ", // ñ
        ["\u00D1"] = "Đ", // Ñ

        // a (lowercase)
        ["a\u00F8"] = "à", // aø
        ["a\u00FB"] = "ả", // aû
        ["a\u00F5"] = "ã", // aõ
        ["a\u00F9"] = "á", // aù
        ["a\u00EF"] = "ạ", // aï

        // A (uppercase)
        ["A\u00D8"] = "À", // AØ
        ["A\u00DB"] = "Ả", // AÛ
        ["A\u00D5"] = "Ã", // AÕ
        ["A\u00D9"] = "Á", // AÙ
        ["A\u00CF"] = "Ạ", // AÏ

        // ă (lowercase)
        ["a\u00EA"] = "ă", // aê
        ["a\u00E8"] = "ằ", // aè
        ["a\u00FA"] = "ẳ", // aú
        ["a\u00FC"] = "ẵ", // aü
        ["a\u00E9"] = "ắ", // aé
        ["a\u00EB"] = "ặ", // aë

        // Ă (uppercase)
        ["A\u00CA"] = "Ă", // AÊ
        ["A\u00C8"] = "Ằ", // AÈ
        ["A\u00DA"] = "Ẳ", // AÚ
        ["A\u00DC"] = "Ẵ", // AÜ
        ["A\u00C9"] = "Ắ", // AÉ
        ["A\u00CB"] = "Ặ", // AË

        // â (lowercase)
        ["a\u00E2"] = "â", // aâ
        ["a\u00E0"] = "ầ", // aà
        ["a\u00E5"] = "ẩ", // aå
        ["a\u00E3"] = "ẫ", // aã
        ["a\u00E1"] = "ấ", // aá
        ["a\u00E4"] = "ậ", // aä

        // Â (uppercase)
        ["A\u00C2"] = "Â", // AÂ
        ["A\u00C0"] = "Ầ", // AÀ
        ["A\u00C5"] = "Ẩ", // AÅ
        ["A\u00C3"] = "Ẫ", // AÃ
        ["A\u00C1"] = "Ấ", // AÁ
        ["A\u00C4"] = "Ậ", // AÄ

        // e (lowercase)
        ["e\u00F8"] = "è", // eø
        ["e\u00FB"] = "ẻ", // eû
        ["e\u00F5"] = "ẽ", // eõ
        ["e\u00F9"] = "é", // eù
        ["e\u00EF"] = "ẹ", // eï

        // E (uppercase)
        ["E\u00D8"] = "È", // EØ
        ["E\u00DB"] = "Ẻ", // EÛ
        ["E\u00D5"] = "Ẽ", // EÕ
        ["E\u00D9"] = "É", // EÙ
        ["E\u00CF"] = "Ẹ", // EÏ

        // ê (lowercase)
        ["e\u00E2"] = "ê", // eâ
        ["e\u00E0"] = "ề", // eà
        ["e\u00E5"] = "ể", // eå
        ["e\u00E3"] = "ễ", // eã
        ["e\u00E1"] = "ế", // eá
        ["e\u00E4"] = "ệ", // eä

        // Ê (uppercase)
        ["E\u00C2"] = "Ê", // EÂ
        ["E\u00C0"] = "Ề", // EÀ
        ["E\u00C5"] = "Ể", // EÅ
        ["E\u00C3"] = "Ễ", // EÃ
        ["E\u00C1"] = "Ế", // EÁ
        ["E\u00C4"] = "Ệ", // EÄ

        // i (lowercase)
        ["\u00EC"] = "ì", // ì
        ["\u00E6"] = "ỉ", // æ
        ["\u00F3"] = "ĩ", // ó
        ["\u00ED"] = "í", // í
        ["\u00F2"] = "ị", // ò

        // I (uppercase)
        ["\u00CC"] = "Ì", // Ì
        ["\u00C6"] = "Ỉ", // Æ
        ["\u00D3"] = "Ĩ", // Ó
        ["\u00CD"] = "Í", // Í
        ["\u00D2"] = "Ị", // Ò

        // o (lowercase)
        ["o\u00F8"] = "ò", // oø
        ["o\u00FB"] = "ỏ", // oû
        ["o\u00F5"] = "õ", // oõ
        ["o\u00F9"] = "ó", // où
        ["o\u00EF"] = "ọ", // oï

        // O (uppercase)
        ["O\u00D8"] = "Ò", // OØ
        ["O\u00DB"] = "Ỏ", // OÛ
        ["O\u00D5"] = "Õ", // OÕ
        ["O\u00D9"] = "Ó", // OÙ
        ["O\u00CF"] = "Ọ", // OÏ

        // ô (lowercase)
        ["o\u00E2"] = "ô", // oâ
        ["o\u00E0"] = "ồ", // oà
        ["o\u00E5"] = "ổ", // oå
        ["o\u00E3"] = "ỗ", // oã
        ["o\u00E1"] = "ố", // oá
        ["o\u00E4"] = "ộ", // oä

        // Ô (uppercase)
        ["O\u00C2"] = "Ô", // OÂ
        ["O\u00C0"] = "Ồ", // OÀ
        ["O\u00C5"] = "Ổ", // OÅ
        ["O\u00C3"] = "Ỗ", // OÃ
        ["O\u00C1"] = "Ố", // OÁ
        ["O\u00C4"] = "Ộ", // OÄ

        // ơ (lowercase)
        ["\u00F4"] = "ơ",       // ô
        ["\u00F4\u00F8"] = "ờ", // ôø
        ["\u00F4\u00FB"] = "ở", // ôû
        ["\u00F4\u00F5"] = "ỡ", // ôõ
        ["\u00F4\u00F9"] = "ớ", // ôù
        ["\u00F4\u00EF"] = "ợ", // ôï

        // Ơ (uppercase)
        ["\u00D4"] = "Ơ",       // Ô
        ["\u00D4\u00D8"] = "Ờ", // ÔØ
        ["\u00D4\u00DB"] = "Ở", // ÔÛ
        ["\u00D4\u00D5"] = "Ỡ", // ÔÕ
        ["\u00D4\u00D9"] = "Ớ", // ÔÙ
        ["\u00D4\u00CF"] = "Ợ", // ÔÏ

        // u (lowercase)
        ["u\u00F8"] = "ù", // uø
        ["u\u00FB"] = "ủ", // uû
        ["u\u00F5"] = "ũ", // uõ
        ["u\u00F9"] = "ú", // uù
        ["u\u00EF"] = "ụ", // uï

        // U (uppercase)
        ["U\u00D8"] = "Ù", // UØ
        ["U\u00DB"] = "Ủ", // UÛ
        ["U\u00D5"] = "Ũ", // UÕ
        ["U\u00D9"] = "Ú", // UÙ
        ["U\u00CF"] = "Ụ", // UÏ

        // ư (lowercase)
        ["\u00F6"] = "ư",       // ö
        ["\u00F6\u00F8"] = "ừ", // öø
        ["\u00F6\u00FB"] = "ử", // öû
        ["\u00F6\u00F5"] = "ữ", // öõ
        ["\u00F6\u00F9"] = "ứ", // öù
        ["\u00F6\u00EF"] = "ự", // öï

        // Ư (uppercase)
        ["\u00D6"] = "Ư",       // Ö
        ["\u00D6\u00D8"] = "Ừ", // ÖØ
        ["\u00D6\u00DB"] = "Ử", // ÖÛ
        ["\u00D6\u00D5"] = "Ữ", // ÖÕ
        ["\u00D6\u00D9"] = "Ứ", // ÖÙ
        ["\u00D6\u00CF"] = "Ự", // ÖÏ

        // y (lowercase)
        ["y\u00F8"] = "ỳ", // yø
        ["y\u00FB"] = "ỷ", // yû
        ["y\u00F5"] = "ỹ", // yõ
        ["y\u00F9"] = "ý", // yù
        ["\u00EE"] = "ỵ", // î

        // Y (uppercase)
        ["Y\u00D8"] = "Ỳ", // YØ
        ["Y\u00DB"] = "Ỷ", // YÛ
        ["Y\u00D5"] = "Ỹ", // YÕ
        ["Y\u00D9"] = "Ý", // YÙ
        ["\u00CE"] = "Ỵ"  // Î
    };
}
