using System.Text.RegularExpressions;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// The social-security-number guard of plan principle 4: a free-text value that looks like <c>123-45-6789</c> or
/// <c>123456789</c> is never imported. The CMS National Provider Directory leaked SSNs in April 2026 through exactly this kind
/// of field misuse. The row is rejected and the value is never logged or stored.
/// </summary>
/// <remarks>
/// Applied by <see cref="SourceRow.Text"/> only. Columns that legitimately hold nine digits (a ZIP+4 without the hyphen) are read
/// with <see cref="SourceRow.Code"/> or <see cref="SourceRow.Digits"/>, which are not guarded.
/// </remarks>
public static partial class SsnGuard
{
    [GeneratedRegex(@"^\d{3}-?\d{2}-?\d{4}$", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();

    public static bool LooksLikeSsn(string? value) => value is not null && Pattern().IsMatch(value.Trim());
}
