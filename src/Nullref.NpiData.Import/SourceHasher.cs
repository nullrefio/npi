using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Nullref.NpiData.Import;

/// <summary>
/// Computes <c>provider.source_hash</c>: Base64 SHA-256 over every kept, normalised value (derived columns
/// included) and every taxonomy slot, in a fixed order. Two imports of the same row give the same hash, so
/// the merge can skip it. <b>Changing the field list or its order changes every hash</b> and makes the next
/// import rewrite all rows: do it deliberately, and update the golden test.
/// </summary>
internal static class SourceHasher
{
    private const char FieldSeparator = '\u001F';
    private const char SlotSeparator = '\u001E';

    public static string Compute(NppesProvider p)
    {
        var sb = new StringBuilder(512);
        void Add(string? value) => sb.Append(value).Append(FieldSeparator);
        void AddDate(DateTime? value) => Add(value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        Add(p.Npi);
        Add(((int)p.EntityType).ToString(CultureInfo.InvariantCulture));
        Add(p.LastName);
        Add(p.FirstName);
        Add(p.MiddleName);
        Add(p.NameSuffix);
        Add(p.OrganizationName);
        Add(p.Credential);
        Add(p.CredentialNormalized);
        Add(((int)p.Sex).ToString(CultureInfo.InvariantCulture));
        Add(p.OtherLastName);
        Add(p.OtherFirstName);
        Add(p.OtherNameType is { } t ? ((int)t).ToString(CultureInfo.InvariantCulture) : null);
        Add(p.PracticeAddressLine1);
        Add(p.PracticeAddressLine2);
        Add(p.PracticeCity);
        Add(p.PracticeState);
        Add(p.PracticePostalCode);
        Add(p.PracticePostalCode5);
        Add(p.PracticeCountryCode);
        Add(p.PracticePhone);
        Add(p.MailingAddressLine1);
        Add(p.MailingAddressLine2);
        Add(p.MailingCity);
        Add(p.MailingState);
        Add(p.MailingPostalCode);
        Add(p.MailingPhone);
        Add(p.AuthorizedOfficialFirstName);
        Add(p.AuthorizedOfficialLastName);
        Add(p.AuthorizedOfficialTitle);
        Add(p.AuthorizedOfficialPhone);
        Add(p.PrimaryTaxonomyCode);
        AddDate(p.EnumerationDate);
        AddDate(p.LastUpdateDate);
        AddDate(p.CertificationDate);
        AddDate(p.DeactivationDate);
        AddDate(p.ReactivationDate);

        foreach (var x in p.Taxonomies)
        {
            sb.Append(SlotSeparator);
            Add(x.Slot.ToString(CultureInfo.InvariantCulture));
            Add(x.TaxonomyCode);
            Add(x.LicenseNumber);
            Add(x.LicenseStateCode);
            Add(x.IsPrimary ? "1" : "0");
        }

        return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }
}
