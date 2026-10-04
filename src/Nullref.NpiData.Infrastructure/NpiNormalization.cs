using System.Text;

namespace Nullref.NpiData.Infrastructure;

/// <summary>
/// Normalisations that the importer (when it writes a derived search column) and the search (when it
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
    /// A state licence number as the boards and NPPES both write it, brought to one form so the two can be compared: upper case, everything but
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
