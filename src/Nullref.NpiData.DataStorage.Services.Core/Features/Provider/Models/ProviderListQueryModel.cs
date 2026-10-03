using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>
/// The provider search: every dimension can be combined with every other and all of them are ANDed. A list
/// filter (<c>StateFilter</c>, <c>TaxonomyFilter</c>, ...) is bound from repeated query keys
/// (<c>?stateFilter=GA&amp;stateFilter=FL</c>) and ORs within itself. <see cref="PagingCriteriaModel.Search"/>
/// is the one free-text box: exactly 10 digits is an NPI lookup, anything else is matched against names.
/// </summary>
/// <remarks>
/// At least one criterion is required (see <see cref="HasCriteria"/>), so an empty request can never become a
/// scan of the whole 9.5 million row table. Result paging is bounded to the first
/// <see cref="MaxResultWindow"/> rows: an <c>OFFSET</c> into the millions is slow and nobody pages that far.
/// </remarks>
public class ProviderListQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;

    /// <summary>The most rows reachable by paging: <c>PageNumber * PageSize</c> may not exceed this.</summary>
    public const int MaxResultWindow = 10_000;

    /// <summary>The longest list any filter accepts.</summary>
    public const int MaxFilterItems = 100;

    public const int MaxSearchTokens = 5;

    public ProviderListQueryModel()
    {
        PageSize = DefaultPageSize;
    }

    /// <summary>Exact NPIs (10 digits each).</summary>
    public List<string>? NpiFilter { get; set; }

    /// <summary>Starts with, case-insensitive.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.Provider.MaxLengthValues.LastName)]
    public string? LastName { get; set; }

    /// <summary>Starts with, case-insensitive.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.Provider.MaxLengthValues.FirstName)]
    public string? FirstName { get; set; }

    /// <summary>Contains, case-insensitive.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.Provider.MaxLengthValues.OrganizationName)]
    public string? OrganizationName { get; set; }

    public List<NpiEntityTypeConstants>? EntityTypeFilter { get; set; }

    /// <summary>Credentials as people write them (<c>M.D.</c>, <c>MD</c>); matched on the normalised form.</summary>
    public List<string>? CredentialFilter { get; set; }

    public List<ProviderSexConstants>? SexFilter { get; set; }

    /// <summary>Two-letter state codes of the address chosen by <see cref="AddressType"/>.</summary>
    public List<string>? StateFilter { get; set; }

    /// <summary>Exact, case-insensitive city of the address chosen by <see cref="AddressType"/>.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticeCity)]
    public string? City { get; set; }

    /// <summary>A US ZIP (<c>30342</c>) or ZIP+4; the first five digits are matched.</summary>
    [AutoTrim]
    [MaxLength(ModelMaxLengthValues.PostalCodeFilter)]
    public string? PostalCode { get; set; }

    /// <summary>Which address <see cref="StateFilter"/>, <see cref="City"/> and <see cref="PostalCode"/> apply to. Practice location by default.</summary>
    [Required]
    [EnumDataType(typeof(ProviderSearchAddressConstants))]
    public ProviderSearchAddressConstants AddressType { get; set; } = ProviderSearchAddressConstants.PracticeLocation;

    /// <summary>A phone number in any format; matches the practice, mailing or authorized-official phone.</summary>
    [AutoTrim]
    [MaxLength(ModelMaxLengthValues.PhoneFilter)]
    public string? Phone { get; set; }

    /// <summary>NUCC taxonomy codes. A provider matches when any of its taxonomy slots (or only the primary one, see <see cref="PrimaryTaxonomyOnly"/>) is listed.</summary>
    public List<string>? TaxonomyFilter { get; set; }

    /// <summary>Only the primary taxonomy counts for <see cref="TaxonomyFilter"/> and <see cref="Specialty"/>.</summary>
    [Required]
    public bool PrimaryTaxonomyOnly { get; set; }

    /// <summary>Specialty text such as <c>cardio</c>; resolved to NUCC codes, then applied like <see cref="TaxonomyFilter"/>.</summary>
    [AutoTrim]
    [MaxLength(ModelMaxLengthValues.SpecialtyText)]
    public string? Specialty { get; set; }

    [AutoTrim]
    [MaxLength(DbEntity.ProviderTaxonomy.MaxLengthValues.LicenseStateCode)]
    public string? LicenseStateCode { get; set; }

    /// <summary>Requires <see cref="LicenseStateCode"/>.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.ProviderTaxonomy.MaxLengthValues.LicenseNumber)]
    public string? LicenseNumber { get; set; }

    /// <summary>Active by default. Active means not deactivated, or reactivated after the deactivation.</summary>
    [Required]
    [EnumDataType(typeof(ProviderStatusFilterConstants))]
    public ProviderStatusFilterConstants Status { get; set; } = ProviderStatusFilterConstants.Active;

    [LocalDateRange]
    public LocalDate? EnumerationDateFrom { get; set; }

    [LocalDateRange]
    public LocalDate? EnumerationDateTo { get; set; }

    [LocalDateRange]
    public LocalDate? LastUpdateDateFrom { get; set; }

    [LocalDateRange]
    public LocalDate? LastUpdateDateTo { get; set; }

    /// <summary>Let the name filters and the free text also match the former / other name.</summary>
    [Required]
    public bool IncludeOtherNames { get; set; }

    /// <summary>Starts with, case-insensitive; organisations only.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.Provider.MaxLengthValues.AuthorizedOfficialLastName)]
    public string? AuthorizedOfficialLastName { get; set; }

    /// <summary>
    /// True when at least one criterion narrows the search. <see cref="Status"/>, <see cref="AddressType"/>,
    /// <see cref="IncludeOtherNames"/> and <see cref="PrimaryTaxonomyOnly"/> do not count: they refine other
    /// criteria and select nothing on their own.
    /// </summary>
    internal bool HasCriteria() =>
        !string.IsNullOrWhiteSpace(Search)
        || NpiFilter is { Count: > 0 }
        || !string.IsNullOrWhiteSpace(LastName)
        || !string.IsNullOrWhiteSpace(FirstName)
        || !string.IsNullOrWhiteSpace(OrganizationName)
        || EntityTypeFilter is { Count: > 0 }
        || CredentialFilter is { Count: > 0 }
        || SexFilter is { Count: > 0 }
        || StateFilter is { Count: > 0 }
        || !string.IsNullOrWhiteSpace(City)
        || !string.IsNullOrWhiteSpace(PostalCode)
        || !string.IsNullOrWhiteSpace(Phone)
        || TaxonomyFilter is { Count: > 0 }
        || !string.IsNullOrWhiteSpace(Specialty)
        || !string.IsNullOrWhiteSpace(LicenseStateCode)
        || EnumerationDateFrom is not null || EnumerationDateTo is not null
        || LastUpdateDateFrom is not null || LastUpdateDateTo is not null
        || !string.IsNullOrWhiteSpace(AuthorizedOfficialLastName);

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (!HasCriteria())
            yield return new ValidationResult("Enter a name, NPI, location or specialty to search.", [nameof(Search)]);

        if (PageNumber < 1)
            yield return new ValidationResult("The page number must be 1 or more.", [nameof(PageNumber)]);

        if (PageSize < 1 || PageSize > MaxPageSize)
            yield return new ValidationResult($"The page size must be between 1 and {MaxPageSize}.", [nameof(PageSize)]);

        if (PageNumber >= 1 && PageSize >= 1 && (long)PageNumber * PageSize > MaxResultWindow)
            yield return new ValidationResult($"Only the first {MaxResultWindow:N0} results can be paged through. Narrow the search with another filter.", [nameof(PageNumber)]);

        if (Search is { Length: > ModelMaxLengthValues.SearchText })
            yield return new ValidationResult($"The search text can be at most {ModelMaxLengthValues.SearchText} characters.", [nameof(Search)]);

        foreach (var error in CheckList(NpiFilter, nameof(NpiFilter), x => NpiValidator.IsTenDigits(x), "must be 10 digits"))
            yield return error;

        foreach (var error in CheckList(StateFilter, nameof(StateFilter), IsTwoLetters, "must be a 2-letter state code"))
            yield return error;

        foreach (var error in CheckList(CredentialFilter, nameof(CredentialFilter), x => x.Length <= DbEntity.Provider.MaxLengthValues.Credential && NpiNormalization.CredentialNormalized(x) is not null, "must be a credential such as MD or NP"))
            yield return error;

        foreach (var error in CheckList(TaxonomyFilter, nameof(TaxonomyFilter), x => x.Length == DbEntity.Taxonomy.MaxLengthValues.Code && x.All(char.IsAsciiLetterOrDigit), "must be a 10-character taxonomy code"))
            yield return error;

        if (EntityTypeFilter is { Count: > MaxFilterItems })
            yield return new ValidationResult($"{nameof(EntityTypeFilter)} can have at most {MaxFilterItems} entries.", [nameof(EntityTypeFilter)]);
        if (SexFilter is { Count: > MaxFilterItems })
            yield return new ValidationResult($"{nameof(SexFilter)} can have at most {MaxFilterItems} entries.", [nameof(SexFilter)]);

        if (!string.IsNullOrWhiteSpace(PostalCode) && !IsPostalCode(PostalCode))
            yield return new ValidationResult("The ZIP code must be 5 digits, optionally followed by 4 more (30342 or 30342-1234).", [nameof(PostalCode)]);

        if (!string.IsNullOrWhiteSpace(Phone) && (NpiNormalization.PhoneDigits(Phone)?.Length ?? 0) < 7)
            yield return new ValidationResult("A phone number needs at least 7 digits.", [nameof(Phone)]);

        if (!string.IsNullOrWhiteSpace(LicenseStateCode) && !IsTwoLetters(LicenseStateCode))
            yield return new ValidationResult("The license state must be a 2-letter state code.", [nameof(LicenseStateCode)]);

        if (!string.IsNullOrWhiteSpace(LicenseNumber) && string.IsNullOrWhiteSpace(LicenseStateCode))
            yield return new ValidationResult("A license number needs the license state.", [nameof(LicenseNumber)]);

        if (EnumerationDateFrom is { } ef && EnumerationDateTo is { } et && ef > et)
            yield return new ValidationResult("The enumeration date range must start on or before its end.", [nameof(EnumerationDateFrom), nameof(EnumerationDateTo)]);

        if (LastUpdateDateFrom is { } uf && LastUpdateDateTo is { } ut && uf > ut)
            yield return new ValidationResult("The last-update date range must start on or before its end.", [nameof(LastUpdateDateFrom), nameof(LastUpdateDateTo)]);
    }

    private static IEnumerable<ValidationResult> CheckList(List<string>? list, string name, Func<string, bool> isValid, string rule)
    {
        if (list is null)
            yield break;

        if (list.Count > MaxFilterItems)
            yield return new ValidationResult($"{name} can have at most {MaxFilterItems} entries.", [name]);

        if (list.Any(x => string.IsNullOrWhiteSpace(x) || !isValid(x.Trim())))
            yield return new ValidationResult($"Every {name} entry {rule}.", [name]);
    }

    private static bool IsTwoLetters(string value) => value.Length == 2 && value.All(char.IsAsciiLetter);

    internal static bool IsPostalCode(string value)
    {
        var v = value.Trim();
        return v.Length switch
        {
            5 => v.All(char.IsAsciiDigit),
            9 => v.All(char.IsAsciiDigit),
            10 => v[5] == '-' && v[..5].All(char.IsAsciiDigit) && v[6..].All(char.IsAsciiDigit),
            _ => false,
        };
    }
}
