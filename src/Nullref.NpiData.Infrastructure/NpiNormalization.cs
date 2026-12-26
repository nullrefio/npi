using System.Text;

namespace Nullref.NpiData.Infrastructure;

/// <summary>
/// Normalizations that the importer (when it writes a derived search column) and the search (when it
/// compares against that column) must apply identically. One implementation here, so they cannot drift.
/// </summary>
public static class NpiNormalization
{
    /// <summary>
    /// A credential in upper case with everything but letters and digits removed, so <c>M.D.</c>, <c>m.d.</c>
    /// and <c>MD</c> all become <c>MD</c>. <c>null</c> when nothing is left.
    /// </summary>
    public static string? CredentialNormalized(string? credential, int maxLength = int.MaxValue)
    {
        if (credential is null)
        {
            return null;
        }

        var sb = new StringBuilder(credential.Length);
        foreach (var c in credential)
        {
            if (char.IsLetterOrDigit(c))
            {
                sb.Append(char.ToUpperInvariant(c));
            }
        }

        if (sb.Length == 0)
        {
            return null;
        }

        if (sb.Length > maxLength)
        {
            sb.Length = maxLength;
        }

        return sb.ToString();
    }

    /// <summary>
    /// A state license number as the boards and NPPES both write it, brought to one form so the two can be compared: upper case, everything but
    /// letters and digits removed, and leading zeros of the numeric part dropped (<c>A 012345</c> and <c>a12345</c> both become <c>A12345</c>;
    /// <c>000123</c> becomes <c>123</c>; <c>0</c> stays <c>0</c>). The rule is the same for every state so far (TX and CA, plan E8) and is
    /// deliberately lenient: it never joins numbers that differ in letters or in non-zero digits. <c>null</c> when nothing is left.
    /// The importer (writing <c>state_license.license_number_normalized</c>) and the provider service (looking it up) both call this.
    /// </summary>
    public static string? LicenseNumberNormalized(string? licenseNumber, int maxLength = 30)
    {
        if (licenseNumber is null)
        {
            return null;
        }

        var cleaned = new string(licenseNumber.Where(char.IsAsciiLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
        var prefixLength = cleaned.TakeWhile(char.IsAsciiLetter).Count();
        var rest = cleaned[prefixLength..];
        if (rest.Length > 0 && rest.All(char.IsAsciiDigit))
        {
            rest = rest.TrimStart('0');
            if (rest.Length == 0)
            {
                rest = "0";
            }
        }

        var result = cleaned[..prefixLength] + rest;
        if (result.Length == 0)
        {
            return null;
        }

        return result.Length > maxLength ? result[..maxLength] : result;
    }

    /// <summary>
    /// The state-aware form of <see cref="LicenseNumberNormalized(string?, int)"/>: the importer and the provider service call this one, so a board
    /// whose numbers cannot be compared by the general rule gets its own. <b>Washington</b> (plan X5): the Department of Health changed its credential
    /// number in March 2026 to <c>XXXX.XX.00000000[.suffix]</c> and NPPES still holds both that and the older <c>XX00000000</c>. The 8 digits identify a
    /// <i>person</i>, not a credential (the same digits sit under RN, nursing assistant and health care assistant numbers), so the key is the two-character
    /// profession code in front of the digits plus the digits: <c>RN.RN.00174894</c>, <c>RN.RN.00174894.MSL</c> and <c>RN00174894</c> are all
    /// <c>RN00174894</c>. A number with no such code (digits only, four-letter code, other shapes) falls back to the general rule and so does not match.
    /// </summary>
    public static string? LicenseNumberNormalized(string? stateCode, string? licenseNumber, int maxLength = 30)
    {
        if (licenseNumber is not null && string.Equals(stateCode?.Trim(), "WA", StringComparison.OrdinalIgnoreCase) && WashingtonKey(licenseNumber) is { } key)
        {
            return key.Length > maxLength ? key[..maxLength] : key;
        }

        return LicenseNumberNormalized(licenseNumber, maxLength);
    }

    private static string? WashingtonKey(string licenseNumber)
    {
        var text = licenseNumber.Trim().ToUpperInvariant();
        string? core = null;
        var coreStart = -1;
        for (var i = 0; i + 8 <= text.Length; i++)
        {
            var isRun = text.AsSpan(i, 8).IndexOfAnyExceptInRange('0', '9') < 0
                && (i == 0 || !char.IsAsciiDigit(text[i - 1]))
                && (i + 8 == text.Length || !char.IsAsciiDigit(text[i + 8]));
            if (!isRun)
            {
                continue;
            }

            if (core is not null)
            {
                return null; // two 8-digit runs: not a Washington credential number
            }

            core = text.Substring(i, 8);
            coreStart = i;
        }

        if (core is null)
        {
            return null;
        }

        // the code is the last segment in front of the digits ("RN.RN.", "ATHL.A1.", or the glued "MD" of MD00174894): two characters, the first a letter
        var segments = text[..coreStart].Split([' ', '.', '-', '_'], StringSplitOptions.RemoveEmptyEntries);
        return segments.Length > 0 && segments[^1] is { Length: 2 } code && char.IsAsciiLetter(code[0]) && char.IsAsciiLetterOrDigit(code[1]) ? code + core : null;
    }

    /// <summary>The digits of a phone number, or <c>null</c> when there are none.</summary>
    public static string? PhoneDigits(string? phone)
    {
        if (phone is null)
        {
            return null;
        }

        var digits = new string(phone.Where(char.IsAsciiDigit).ToArray());
        return digits.Length == 0 ? null : digits;
    }
}
