using System.Text;
using DashboardTool.VietnameseEncoding;
using DashboardTool.VietnameseEncoding.Models;
using DashboardTool.VietnameseEncoding.Tables;
using Xunit;

namespace DashboardTool.VietnameseEncoding.Tests;

public sealed class VietnameseEncodingTests
{
    private readonly VietnameseEncodingConverter _converter = new();

    static VietnameseEncodingTests()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    [Fact]
    public void EncodingTables_AllVietnameseLetters_HasExactly134UniqueChars()
    {
        Assert.Equal(134, EncodingTables.AllVietnameseLetters.Length);
        Assert.Equal(134, EncodingTables.AllVietnameseLetters.Distinct().Count());
    }

    [Fact]
    public void UnicodeDecomposed_All134Letters_ConvertToExactNfc()
    {
        var nfd = EncodingTables.AllVietnameseLetters.Normalize(NormalizationForm.FormD);
        Assert.NotEqual(EncodingTables.AllVietnameseLetters, nfd);

        var result = _converter.Convert(nfd, VietnameseEncodingType.UnicodeDecomposed);
        Assert.Equal(EncodingTables.AllVietnameseLetters, result.OutputText);
        Assert.True(result.OutputText.IsNormalized(NormalizationForm.FormC));
        Assert.True(result.Changed);
        Assert.Equal(0, result.LostCharCount);

        // Auto-detect should also identify NFD correctly
        var autoResult = _converter.Convert(nfd, VietnameseEncodingType.AutoDetect);
        Assert.Equal(VietnameseEncodingType.UnicodeDecomposed, autoResult.DetectedEncoding);
        Assert.Equal(EncodingTables.AllVietnameseLetters, autoResult.OutputText);
    }

    [Fact]
    public void VniWindows_All134Letters_ConvertToExactNfc()
    {
        Assert.Equal(134, EncodingTables.VniToUnicode.Count);
        Assert.Equal(134, EncodingTables.VniToUnicode.Values.Distinct().Count());

        // Ensure every single one of the 134 canonical Vietnamese letters is covered
        var missing = EncodingTables.AllVietnameseLetters
            .Where(ch => !EncodingTables.VniToUnicode.Values.Contains(ch.ToString()))
            .ToList();
        Assert.Empty(missing);

        // Single-pass conversion of every mapped character individually and concatenated
        foreach (var (vni, expected) in EncodingTables.VniToUnicode)
        {
            var single = _converter.Convert(vni, VietnameseEncodingType.VniWindows);
            Assert.Equal(expected, single.OutputText);
            Assert.True(single.OutputText.IsNormalized(NormalizationForm.FormC));
        }

        var allVni = string.Concat(EncodingTables.VniToUnicode.Keys);
        var allExpected = string.Concat(EncodingTables.VniToUnicode.Values);
        var batch = _converter.Convert(allVni, VietnameseEncodingType.VniWindows);
        Assert.Equal(allExpected, batch.OutputText);
    }

    [Fact]
    public void Tcvn3_All74SupportedCharacters_ConvertToExactNfc()
    {
        Assert.Equal(74, EncodingTables.Tcvn3ToUnicode.Count);
        Assert.Equal(74, EncodingTables.Tcvn3ToUnicode.Values.Distinct().Count());

        // Verify all 67 lowercase Vietnamese letters + 7 uppercase (Ă Â Ê Ô Ơ Ư Đ) are present
        var expectedLower = EncodingTables.AllVietnameseLetters.Where(char.IsLower).Select(c => c.ToString());
        foreach (var ch in expectedLower)
        {
            Assert.Contains(ch, EncodingTables.Tcvn3ToUnicode.Values);
        }

        foreach (var upper in new[] { "Ă", "Â", "Ê", "Ô", "Ơ", "Ư", "Đ" })
        {
            Assert.Contains(upper, EncodingTables.Tcvn3ToUnicode.Values);
        }

        // Convert all 74 characters in a single pass (crucial: TCVN3 has overlapping Latin-1 code points)
        var allTcvn = string.Concat(EncodingTables.Tcvn3ToUnicode.Keys);
        var allExpected = string.Concat(EncodingTables.Tcvn3ToUnicode.Values);
        var result = _converter.Convert(allTcvn, VietnameseEncodingType.Tcvn3);
        Assert.Equal(allExpected, result.OutputText);
        Assert.NotNull(result.WarningMessage); // Reminds about .VnXXXH uppercase fonts
    }

    [Fact]
    public void Tcvn3_WithUpperCaseOption_HandlesVnXXXHFonts()
    {
        // "cộng hòa" in TCVN3 (.VnTimeH stores uppercase accented text using lowercase code points)
        var tcvnInput = "c\u00E9ng h\u00DFa"; // cộ + ng + hò + a
        var result = _converter.Convert(tcvnInput, VietnameseEncodingType.Tcvn3, convertToUpperCase: true);
        Assert.Equal("CỘNG HÒA", result.OutputText);
    }

    [Fact]
    public void Utf8AsWindows1252_All134LettersAndSentence_RoundTripCleanly()
    {
        var cp1252 = Encoding.GetEncoding(1252);
        var utf8 = new UTF8Encoding(false);

        var brokenAll = cp1252.GetString(utf8.GetBytes(EncodingTables.AllVietnameseLetters));
        var resultAll = _converter.Convert(brokenAll, VietnameseEncodingType.AutoDetect);
        Assert.Equal(VietnameseEncodingType.Utf8AsWindows1252, resultAll.DetectedEncoding);
        Assert.Equal(EncodingTables.AllVietnameseLetters, resultAll.OutputText);

        const string sentence = "Cộng hòa xã hội chủ nghĩa Việt Nam - Độc lập, Tự do, Hạnh phúc!";
        var brokenSentence = cp1252.GetString(utf8.GetBytes(sentence));
        var resultSentence = _converter.Convert(brokenSentence, VietnameseEncodingType.AutoDetect);
        Assert.Equal(sentence, resultSentence.OutputText);
    }

    [Fact]
    public void MixedText_EnglishNumbersSymbolsNewlines_PreservedIntact()
    {
        const string input = "Report #2026: Hello World! Price = $1,234.56 (50%)\r\nLine 2: C\u00E9ng h\u00DFa -> OK & [Done]";
        var result = _converter.Convert(input, VietnameseEncodingType.Tcvn3);
        Assert.Equal("Report #2026: Hello World! Price = $1,234.56 (50%)\r\nLine 2: Cộng hòa -> OK & [Done]", result.OutputText);
    }

    [Fact]
    public void EmptyAndWhitespace_ReturnsUnchangedWithoutWarnings()
    {
        var empty = _converter.Convert(string.Empty, VietnameseEncodingType.AutoDetect);
        Assert.Equal(string.Empty, empty.OutputText);
        Assert.False(empty.Changed);
        Assert.Equal(0, empty.LostCharCount);
        Assert.Null(empty.WarningMessage);

        var ws = _converter.Convert("   \r\n\t  ", VietnameseEncodingType.AutoDetect);
        Assert.Equal("   \r\n\t  ", ws.OutputText);
        Assert.False(ws.Changed);
        Assert.Null(ws.WarningMessage);
    }

    [Fact]
    public void ValidUnicodeNfc_RemainsUnchanged()
    {
        const string valid = "Xin chào Việt Nam! Hôm nay trời đẹp quá — Đã sẵn sàng kiểm tra 100%.";
        var result = _converter.Convert(valid, VietnameseEncodingType.AutoDetect);
        Assert.Equal(VietnameseEncodingType.UnicodeComposed, result.DetectedEncoding);
        Assert.Equal(valid, result.OutputText);
        Assert.False(result.Changed);
        Assert.Null(result.WarningMessage);
    }

    [Fact]
    public void LostCharacters_QuestionMarks_AreWarnedAndNotGuessed()
    {
        const string input = "Vi?t Nam - C?ng h?a";
        var result = _converter.Convert(input, VietnameseEncodingType.AutoDetect);
        Assert.Equal(input, result.OutputText);
        Assert.Equal(3, result.LostCharCount);
        Assert.NotNull(result.WarningMessage);
        Assert.Contains("3", result.WarningMessage);
    }

    [Fact]
    public void ManualEncodingOverride_TakesPrecedenceOverDetection()
    {
        // Force UnicodeComposed even if input contains TCVN3 bytes
        const string tcvn = "Vi\u00D6t Nam";
        var result = _converter.Convert(tcvn, VietnameseEncodingType.UnicodeComposed);
        Assert.Equal(VietnameseEncodingType.Tcvn3, result.DetectedEncoding);
        Assert.Equal(VietnameseEncodingType.UnicodeComposed, result.AppliedEncoding);
        Assert.Equal(tcvn, result.OutputText);
    }
}
