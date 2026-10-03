using Nullref.NpiData.DataStorage.Entity;

namespace Nullref.NpiData.Import;

/// <summary>One taxonomy slot of an <see cref="NppesProvider"/>.</summary>
internal sealed record NppesTaxonomy(int Slot, string TaxonomyCode, string? LicenseNumber, string? LicenseStateCode, bool IsPrimary);

/// <summary>
/// One NPPES row reduced to the columns the database keeps, already cleaned (see <see cref="NppesRowMapper"/>).
/// A plain record on purpose: the importer never goes through the EF entity for 9.5 million rows.
/// </summary>
internal sealed record NppesProvider
{
    public required string Npi { get; init; }
    public NpiEntityTypeConstants EntityType { get; init; }
    public string? LastName { get; init; }
    public string? FirstName { get; init; }
    public string? MiddleName { get; init; }
    public string? NameSuffix { get; init; }
    public string? OrganizationName { get; init; }
    public string? Credential { get; init; }
    public string? CredentialNormalized { get; init; }
    public ProviderSexConstants Sex { get; init; }
    public string? OtherLastName { get; init; }
    public string? OtherFirstName { get; init; }
    public ProviderOtherNameTypeConstants? OtherNameType { get; init; }
    public string? PracticeAddressLine1 { get; init; }
    public string? PracticeAddressLine2 { get; init; }
    public string? PracticeCity { get; init; }
    public string? PracticeState { get; init; }
    public string? PracticePostalCode { get; init; }
    public string? PracticePostalCode5 { get; init; }
    public string? PracticeCountryCode { get; init; }
    public string? PracticePhone { get; init; }
    public string? MailingAddressLine1 { get; init; }
    public string? MailingAddressLine2 { get; init; }
    public string? MailingCity { get; init; }
    public string? MailingState { get; init; }
    public string? MailingPostalCode { get; init; }
    public string? MailingPhone { get; init; }
    public string? AuthorizedOfficialFirstName { get; init; }
    public string? AuthorizedOfficialLastName { get; init; }
    public string? AuthorizedOfficialTitle { get; init; }
    public string? AuthorizedOfficialPhone { get; init; }
    public string? PrimaryTaxonomyCode { get; init; }
    public DateTime? EnumerationDate { get; init; }
    public DateTime? LastUpdateDate { get; init; }
    public DateTime? CertificationDate { get; init; }
    public DateTime? DeactivationDate { get; init; }
    public DateTime? ReactivationDate { get; init; }
    public IReadOnlyList<NppesTaxonomy> Taxonomies { get; init; } = [];
    public string SourceHash { get; init; } = string.Empty;
}
