namespace Nullref.NpiData.Infrastructure;

/// <summary>
/// The NPI format rules: ten digits, the last one a Luhn check digit computed over the number with the
/// ISO prefix <c>80840</c> in front (CMS "NPI check digit" specification).
/// </summary>
public static class NpiValidator
{
    public const int Length = 10;

    private const string Prefix = "80840";

    /// <summary>True for exactly 10 ASCII digits, whatever the check digit.</summary>
    public static bool IsTenDigits(string? value)
        => value is { Length: Length } && value.All(char.IsAsciiDigit);

    /// <summary>True for 10 digits whose check digit is correct.</summary>
    public static bool IsValid(string? value)
        => IsTenDigits(value) && ComputeCheckDigit(value![..9]) == value[9] - '0';

    /// <summary>The check digit for the first nine digits of an NPI.</summary>
    public static int ComputeCheckDigit(string firstNineDigits)
    {
        if (firstNineDigits is not { Length: 9 } || !firstNineDigits.All(char.IsAsciiDigit))
        {
            throw new ArgumentException("Exactly nine digits are required.", nameof(firstNineDigits));
        }

        // Luhn over prefix + nine digits; the digit to the left of the check digit is doubled first.
        var digits = Prefix + firstNineDigits;
        var sum = 0;
        var double_ = true;
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var d = digits[i] - '0';
            if (double_)
            {
                d *= 2;
                if (d > 9)
                {
                    d -= 9;
                }
            }

            sum += d;
            double_ = !double_;
        }

        return (10 - (sum % 10)) % 10;
    }

    /// <summary>The full NPI for nine digits: the digits plus their check digit.</summary>
    public static string Complete(string firstNineDigits) => firstNineDigits + ComputeCheckDigit(firstNineDigits);
}
