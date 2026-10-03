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
