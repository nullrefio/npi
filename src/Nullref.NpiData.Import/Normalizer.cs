using System.Globalization;
using System.Text;

namespace Nullref.NpiData.Import;

/// <summary>
/// The value clean-up rules of the importer, in one place. NPPES writes missing values as empty text and
/// sometimes as <c>&lt;UNAVAIL&gt;</c>; both become <c>null</c> here, so a missing value is never a string.
/// </summary>
internal static class Normalizer
{
    public const string Unavailable = "<UNAVAIL>";

    private const string DateFormat = "MM/dd/yyyy";

    /// <summary>Trimmed text, or <c>null</c> for empty and <c>&lt;UNAVAIL&gt;</c>.</summary>
    public static string? Clean(string? value)
    {
        if (value is null)
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length == 0 || string.Equals(trimmed, Unavailable, StringComparison.OrdinalIgnoreCase) ? null : trimmed;
    }

    /// <summary>Cleaned text cut to <paramref name="maxLength"/>; <paramref name="truncated"/> says whether it was cut.</summary>
    public static string? Clean(string? value, int maxLength, out bool truncated)
    {
        truncated = false;
        var cleaned = Clean(value);
        if (cleaned is not null && cleaned.Length > maxLength)
        {
            truncated = true;
            cleaned = cleaned[..maxLength].TrimEnd();
        }

        return cleaned;
    }

    /// <summary>
    /// A person's name with every special character removed, so <c>Melissa /molloy</c> becomes <c>Melissa molloy</c> and
    /// <c>Zazz -Byrd</c> becomes <c>Zazz Byrd</c> (such values are bad data in NPPES). Letters and spaces are kept. An
    /// apostrophe (<c>O'Brien</c>) or a hyphen (<c>Smith-Jones</c>) is kept only when it sits between two letters. With
    /// <paramref name="isSuffix"/> digits and periods are kept as well (<c>Jr.</c>, <c>2nd</c>). Spaces are collapsed;
    /// an empty result is <c>null</c>. Organization names and addresses do not go through this.
    /// </summary>
    public static string? Name(string? value, int maxLength, out bool truncated, bool isSuffix = false)
    {
        var cleaned = Clean(value);
        if (cleaned is null)
        {
            truncated = false;
            return null;
        }

        var sb = new StringBuilder(cleaned.Length);
        for (var i = 0; i < cleaned.Length; i++)
        {
            var c = cleaned[i];
            if (char.IsLetter(c))
            {
                sb.Append(c);
            }
            else if (char.IsWhiteSpace(c))
            {
                sb.Append(' ');
            }
            else if (c is '\'' or '\u2019' or '-')
            {
                var betweenLetters = i > 0 && i < cleaned.Length - 1 && char.IsLetter(cleaned[i - 1]) && char.IsLetter(cleaned[i + 1]);
                if (betweenLetters)
                {
                    sb.Append(c == '\u2019' ? '\'' : c);
                }
            }
            else if (isSuffix && (c == '.' || char.IsDigit(c)))
            {
                sb.Append(c);
            }
        }

        var singleSpaced = string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return Clean(singleSpaced, maxLength, out truncated);
    }

    /// <summary>The digits of a phone number, or <c>null</c> when there are none.</summary>
    public static string? Digits(string? value, int maxLength, out bool truncated)
    {
        truncated = false;
        var cleaned = Clean(value);
        if (cleaned is null)
        {
            return null;
        }

        var sb = new StringBuilder(cleaned.Length);
        foreach (var c in cleaned)
        {
            if (c is >= '0' and <= '9')
            {
                sb.Append(c);
            }
        }

        if (sb.Length == 0)
        {
            return null;
        }

        if (sb.Length > maxLength)
        {
            truncated = true;
            sb.Length = maxLength;
        }

        return sb.ToString();
    }

    /// <summary>An NPPES date (<c>MM/dd/yyyy</c>) as a UTC midnight; <c>null</c> for a missing value. Throws <see cref="FormatException"/> for anything else.</summary>
    public static DateTime? ParseDate(string? value)
    {
        var cleaned = Clean(value);
        if (cleaned is null)
        {
            return null;
        }

        if (!DateTime.TryParseExact(cleaned, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var date))
        {
            throw new FormatException($"'{cleaned}' is not a date in {DateFormat} format.");
        }

        return DateTime.SpecifyKind(date, DateTimeKind.Utc);
    }

    /// <summary>The credential in upper case with everything but letters and digits removed, so <c>M.D.</c> and <c>MD</c> match. Shared with the search (<see cref="NpiNormalization"/>).</summary>
    public static string? CredentialNormalized(string? credential, int maxLength) => NpiNormalization.CredentialNormalized(credential, maxLength);

    /// <summary>The first five digits of a US postal code (<c>ZIP</c> or <c>ZIP+4</c>, with or without a dash); <c>null</c> for a foreign or malformed one.</summary>
    public static string? PostalCode5(string? postalCode, string? countryCode)
    {
        if (postalCode is null || (countryCode is not null && !string.Equals(countryCode, "US", StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        if (postalCode.Length < 5)
        {
            return null;
        }

        for (var i = 0; i < 5; i++)
        {
            if (postalCode[i] is < '0' or > '9')
            {
                return null;
            }
        }

        return postalCode[..5];
    }
}
