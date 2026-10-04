namespace Nullref.NpiData.Infrastructure.Tests;

public class NpiValidatorTests
{
    // 1234567893 is the worked example in the CMS NPI check digit specification.
    [Fact]
    public void IsValid_CmsExample_ReturnsTrue()
    {
        Assert.True(NpiValidator.IsValid("1234567893"));
    }

    [Theory]
    [InlineData("1234567890")]
    [InlineData("1234567894")]
    [InlineData("123456789")]
    [InlineData("12345678931")]
    [InlineData("12345X7893")]
    [InlineData("")]
    [InlineData(null)]
    public void IsValid_BadNpi_ReturnsFalse(string? npi)
    {
        Assert.False(NpiValidator.IsValid(npi));
    }

    [Theory]
    [InlineData("1234567893", true)]
    [InlineData("1234567890", true)]
    [InlineData("123456789", false)]
    [InlineData("abcdefghij", false)]
    public void IsTenDigits_Value_IgnoresTheCheckDigit(string npi, bool expected)
    {
        Assert.Equal(expected, NpiValidator.IsTenDigits(npi));
    }

    [Fact]
    public void ComputeCheckDigit_CmsExample_Is3()
    {
        Assert.Equal(3, NpiValidator.ComputeCheckDigit("123456789"));
    }

    [Fact]
    public void Complete_AnyNineDigits_ProducesAValidNpi()
    {
        for (var i = 0; i < 500; i++)
        {
            var nine = (100_000_000 + (i * 7_919)).ToString();

            Assert.True(NpiValidator.IsValid(NpiValidator.Complete(nine)), nine);
        }
    }

    [Fact]
    public void ComputeCheckDigit_NotNineDigits_Throws()
    {
        Assert.Throws<ArgumentException>(() => NpiValidator.ComputeCheckDigit("12345"));
    }
}

public class NpiNormalizationTests
{
    [Theory]
    [InlineData("M.D.", "MD")]
    [InlineData("md", "MD")]
    [InlineData("Ph.D., R.N.", "PHDRN")]
    [InlineData("...", null)]
    [InlineData(null, null)]
    public void CredentialNormalized_Value_UpperAlphanumeric(string? input, string? expected)
    {
        Assert.Equal(expected, NpiNormalization.CredentialNormalized(input));
    }

    [Theory]
    [InlineData("(404) 555-1234", "4045551234")]
    [InlineData("abc", null)]
    [InlineData(null, null)]
    public void PhoneDigits_Value_KeepsDigits(string? input, string? expected)
    {
        Assert.Equal(expected, NpiNormalization.PhoneDigits(input));
    }

    [Theory]
    [InlineData("A 012345", "A12345")]
    [InlineData("a12345", "A12345")]
    [InlineData("0050505", "50505")]
    [InlineData("000", "0")]
    [InlineData("0", "0")]
    [InlineData("G-98765", "G98765")]
    [InlineData("12-345", "12345")]
    [InlineData("A1B0023", "A1B0023")]
    [InlineData("A0", "A0")]
    [InlineData("--", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void LicenseNumberNormalized_Value_SameFormOnBothSides(string? input, string? expected)
    {
        Assert.Equal(expected, NpiNormalization.LicenseNumberNormalized(input));
    }

    [Fact]
    public void LicenseNumberNormalized_NeverJoinsDifferentNumbers()
    {
        Assert.NotEqual(NpiNormalization.LicenseNumberNormalized("A12345"), NpiNormalization.LicenseNumberNormalized("12345"));
        Assert.NotEqual(NpiNormalization.LicenseNumberNormalized("12345"), NpiNormalization.LicenseNumberNormalized("123450"));
    }
}
