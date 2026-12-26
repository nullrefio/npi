namespace Nullref.NpiData.Import.Tests;

public class NormalizerTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("<UNAVAIL>", null)]
    [InlineData("<unavail>", null)]
    [InlineData("  Smith ", "Smith")]
    public void Clean_Value_ReturnsTrimmedOrNull(string? input, string? expected)
    {
        Assert.Equal(expected, Normalizer.Clean(input));
    }

    [Theory]
    [InlineData("Melissa /molloy", "Melissa molloy")]
    [InlineData("Zazz -Byrd", "Zazz Byrd")]
    [InlineData("-Byrd", "Byrd")]
    [InlineData("Byrd-", "Byrd")]
    [InlineData("O'Brien", "O'Brien")]
    [InlineData("O\u2019Brien", "O'Brien")]
    [InlineData("'Byrd", "Byrd")]
    [InlineData("Smith-Jones", "Smith-Jones")]
    [InlineData("Smith - Jones", "Smith Jones")]
    [InlineData("Jos\u00e9 M\u00fcller", "Jos\u00e9 M\u00fcller")]
    [InlineData("  Ann   Marie ", "Ann Marie")]
    [InlineData("Jo#hn (Jr)", "John Jr")]
    [InlineData("Smith2", "Smith")]
    [InlineData("---", null)]
    [InlineData("/", null)]
    [InlineData("<UNAVAIL>", null)]
    [InlineData(null, null)]
    public void Name_Value_KeepsOnlyLettersSpacesAndInnerApostropheHyphen(string? input, string? expected)
    {
        Assert.Equal(expected, Normalizer.Name(input, 50, out _));
    }

    [Theory]
    [InlineData("Jr.", "Jr.")]
    [InlineData("2nd", "2nd")]
    [InlineData("III", "III")]
    [InlineData("-Jr", "Jr")]
    [InlineData("/", null)]
    public void Name_Suffix_AlsoKeepsPeriodAndDigits(string input, string? expected)
    {
        Assert.Equal(expected, Normalizer.Name(input, 20, out _, isSuffix: true));
    }

    [Fact]
    public void Name_PeriodOutsideSuffix_IsRemoved()
    {
        Assert.Equal("Jr", Normalizer.Name("Jr.", 20, out _));
    }

    [Fact]
    public void Name_TooLong_IsCutAndFlagged()
    {
        var result = Normalizer.Name("/abcdefghij", 5, out var truncated);

        Assert.Equal("abcde", result);
        Assert.True(truncated);
    }

    [Fact]
    public void Clean_TooLong_IsCutAndFlagged()
    {
        var result = Normalizer.Clean("abcdefghij", 5, out var truncated);

        Assert.Equal("abcde", result);
        Assert.True(truncated);
    }

    [Fact]
    public void Clean_FitsExactly_IsNotFlagged()
    {
        var result = Normalizer.Clean("abcde", 5, out var truncated);

        Assert.Equal("abcde", result);
        Assert.False(truncated);
    }

    [Theory]
    [InlineData("(404) 555-1234", "4045551234")]
    [InlineData("404.555.1234 x12", "404555123412")]
    [InlineData("n/a", null)]
    [InlineData("", null)]
    public void Digits_Phone_KeepsOnlyDigits(string input, string? expected)
    {
        Assert.Equal(expected, Normalizer.Digits(input, 20, out _));
    }

    [Theory]
    [InlineData("01/15/2024", 2024, 1, 15)]
    [InlineData("12/31/1999", 1999, 12, 31)]
    public void ParseDate_Valid_ReturnsUtcMidnight(string input, int y, int m, int d)
    {
        var date = Normalizer.ParseDate(input);

        Assert.Equal(new DateTime(y, m, d, 0, 0, 0, DateTimeKind.Utc), date);
        Assert.Equal(DateTimeKind.Utc, date!.Value.Kind);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("<UNAVAIL>")]
    public void ParseDate_Missing_ReturnsNull(string? input)
    {
        Assert.Null(Normalizer.ParseDate(input));
    }

    [Theory]
    [InlineData("2024-01-15")]
    [InlineData("13/01/2024")]
    [InlineData("1/5/2024")]
    [InlineData("soon")]
    public void ParseDate_Malformed_Throws(string input)
    {
        Assert.Throws<FormatException>(() => Normalizer.ParseDate(input));
    }

    [Theory]
    [InlineData("M.D.", "MD")]
    [InlineData("Ph.D., R.N.", "PHDRN")]
    [InlineData("md", "MD")]
    [InlineData("...", null)]
    [InlineData(null, null)]
    public void CredentialNormalized_Value_UpperAlphanumericOnly(string? input, string? expected)
    {
        Assert.Equal(expected, Normalizer.CredentialNormalized(input, 20));
    }

    [Theory]
    [InlineData("303421234", "US", "30342")]
    [InlineData("30342-1234", null, "30342")]
    [InlineData("30342", "US", "30342")]
    [InlineData("123", "US", null)]
    [InlineData("M5V 2T6", "CA", null)]
    [InlineData("30342", "CA", null)]
    [InlineData("A0342", "US", null)]
    [InlineData(null, "US", null)]
    public void PostalCode5_Value_OnlyForUsDigits(string? postal, string? country, string? expected)
    {
        Assert.Equal(expected, Normalizer.PostalCode5(postal, country));
    }
}
