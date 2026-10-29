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
/// No criterion is required: a request with nothing set is valid and lists every provider with the chosen
/// <see cref="Status"/> (active by default), sorted by last name. Paging is the same
/// <c>Mapper / ApplySort / ToPagedModel(cacher)</c> as every other list, so the total is an exact count, cached
/// for a few minutes. Result paging is bounded to the first <see cref="MaxResultWindow"/> rows: an <c>OFFSET</c>
/// into the millions is slow and nobody pages that far.
/// </remarks>
public class ProviderListQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;

    /// <summary>The most rows reachable by paging: <c>PageNumber * PageSize</c> may not exceed this.</summary>
    public const int MaxResultWindow = 10_000;

    /// <summary>The longest list any filter accepts.</summary>
    public const int MaxFilterItems = 100;

    /// <summary>The most HCPCS codes one search may ask for.</summary>
    public const int MaxHcpcsFilterItems = 20;
    public const int MaxCountyFipsFilterItems = 20;

    /// <summary>The most Medicare provider type codes one search may ask for.</summary>
    public const int MaxMedicareSpecialtyFilterItems = 20;

    public const int MaxSearchTokens = 5;

    /// <summary>Recruiter signal limits (executive release, V6). The windows and percentiles are fixed lists so each choice is a documented, testable preset.</summary>
    public const int MinLicenseStateCountLowest = 2;
    public const int MinLicenseStateCountHighest = 15;
    public const int MinBillingOrganizationCountLowest = 2;
    public const int MinBillingOrganizationCountHighest = 10;
    public const int MaxGroupSizeHighest = 1000;
    public static readonly int[] OutOfStateLicenseDays = [30, 90, 180, 365];
    public static readonly int[] MedicareVolumePercentiles = [50, 75, 90];
    public static readonly int[] PracticeAddressChangedDays = [30, 90, 180];

    /// <summary>NPPES has six endpoint types.</summary>
    public const int MaxEndpointTypeFilterItems = 10;

    /// <summary>The radius used when <see cref="NearPostalCode"/> is given without <see cref="RadiusMiles"/>.</summary>
    public const int DefaultRadiusMiles = 25;

    /// <summary>The largest radius a distance search accepts.</summary>
    public const int MaxRadiusMiles = 100;

    public const int MinGraduationYear = 1900;
    public const int MaxGraduationYear = 2100;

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

    /// <summary>Credentials as people write them (<c>M.D.</c>, <c>MD</c>); matched on the normalized form.</summary>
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

    /// <summary>
    /// Distance search: a US ZIP (or ZIP+4) whose center the practice locations are measured from. Combines with every other filter. Only
    /// providers whose practice ZIP has coordinates can match, and the distance is from ZIP center to ZIP center (a ZIP is not a point). Needs
    /// the geolocation gateway for a ZIP not seen before: 503 when it is down, 422 when it does not know the ZIP.
    /// </summary>
    [AutoTrim]
    [MaxLength(ModelMaxLengthValues.PostalCodeFilter)]
    public string? NearPostalCode { get; set; }

    /// <summary>Miles from <see cref="NearPostalCode"/> (1 to <see cref="MaxRadiusMiles"/>); <see cref="DefaultRadiusMiles"/> when not given. Needs <see cref="NearPostalCode"/>.</summary>
    public int? RadiusMiles { get; set; }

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

    /// <summary>HCPCS codes (five characters, at most 20). A provider matches when one of the codes is among their ten most frequent Medicare services of the latest data year.</summary>
    public List<string>? PerformsHcpcsFilter { get; set; }

    /// <summary><c>true</c> keeps providers in the CMS Part D prescribers file. <c>false</c> or unset applies no filter: not being in the file is not a "no".</summary>
    public bool? PrescribesInPartD { get; set; }

    /// <summary>Disciplines (at most three, no repeats). A provider matches when the county of their practice ZIP code has a HRSA geographic or population shortage designation in any of them. Approximate: many designations cover only part of a county, and facility designations are not linked.</summary>
    public List<HpsaDisciplineConstants>? InShortageCountyFilter { get; set; }

    /// <summary><c>true</c> keeps providers whose practice ZIP code is in a county with a HRSA medically underserved area or population (MUA/P) designation. <c>false</c> or unset applies no filter. Approximate: many designations cover only part of a county.</summary>
    public bool? InUnderservedCounty { get; set; }

    /// <summary><c>true</c> keeps providers with a Medicare enrollment in the CMS Public Provider Enrollment file. <c>false</c> or unset applies no filter: not being in the file is not a "no".</summary>
    public bool? MedicareEnrolled { get; set; }

    /// <summary><c>true</c> keeps providers with a Medicare opt-out period in effect today (no end date counts as open-ended). <c>false</c> or unset applies no filter.</summary>
    public bool? MedicareOptedOut { get; set; }

    /// <summary><c>true</c> keeps providers listed in the CMS Opioid Treatment Program Providers file. <c>false</c> or unset applies no filter: not being in the file is not a "no".</summary>
    public bool? IsOpioidTreatmentProgram { get; set; }

    /// <summary><c>true</c> keeps providers listed in a CMS pending initial enrollment file (an application received and not finished). <c>false</c> or unset applies no filter.</summary>
    public bool? MedicareEnrollmentPending { get; set; }

    /// <summary><c>true</c> keeps providers CMS lists as eligible to order or refer in at least one category. <c>false</c> or unset applies no filter.</summary>
    public bool? CanOrderAndRefer { get; set; }

    /// <summary>Any (no filter) by default. ExcludedOnly keeps providers with an HHS-OIG exclusion in effect; NotExcluded drops them. Matching is by exact NPI.</summary>
    [Required]
    [EnumDataType(typeof(ExclusionFilterConstants))]
    public ExclusionFilterConstants ExclusionStatus { get; set; } = ExclusionFilterConstants.Any;

    [LocalDateRange]
    public LocalDate? EnumerationDateFrom { get; set; }

    [LocalDateRange]
    public LocalDate? EnumerationDateTo { get; set; }

    [LocalDateRange]
    public LocalDate? LastUpdateDateFrom { get; set; }

    [LocalDateRange]
    public LocalDate? LastUpdateDateTo { get; set; }

    /// <summary>
    /// Let the name filters and the free text also match the former / other name. For an organization this also matches its additional names from the
    /// NPPES Other Name Reference File (doing business as, former legal business name).
    /// </summary>
    [Required]
    public bool IncludeOtherNames { get; set; }

    /// <summary>
    /// Let the state, city, ZIP and distance filters also match the secondary practice locations NPPES lists, not only the main practice address (default
    /// false: the extra <c>OR EXISTS</c> on <c>provider_practice_location</c> keeps PostgreSQL from using the ZIP and state indexes alone, which timed out on the full database). A distance search then measures to the nearest of the provider's locations. <see cref="AddressType"/> <c>Mailing</c> ignores secondary locations.
    /// </summary>
    [Required]
    public bool IncludeSecondaryLocations { get; set; }

    /// <summary>
    /// The 10-digit NPI of an organization: the clinicians who bill Medicare through it (CMS PPEF reassignments). <b>Billing is not employment</b>; a clinician
    /// who does not bill Medicare never matches. An NPI nobody bills through matches no one.
    /// </summary>
    [MaxLength(DbEntity.Provider.MaxLengthValues.Npi)]
    public string? ReassignsToNpi { get; set; }

    /// <summary>
    /// CMS provider type codes such as <c>14-08</c>: providers with an enrollment of that primary type or that secondary specialty (CMS PPEF), at most
    /// <see cref="MaxMedicareSpecialtyFilterItems"/>.
    /// </summary>
    public List<string>? MedicareSpecialtyFilter { get; set; }

    /// <summary>
    /// Recruiter signal: providers whose NPPES license fields name at least this many states (2 to 15). A dated fact from a named source, not a prediction.
    /// Ignored unless <c>Features:RecruiterSignals</c> is on.
    /// </summary>
    public int? MinLicenseStateCount { get; set; }

    /// <summary>
    /// Recruiter signal: providers with a state board license issued in a state other than the practice state within this many days (30, 90, 180 or 365), among states
    /// whose board file is loaded. Ignored unless <c>Features:RecruiterSignals</c> is on.
    /// </summary>
    public int? OutOfStateLicenseWithinDays { get; set; }

    /// <summary>Recruiter signal: providers who bill Medicare through at least this many organizations (2 to 10). Billing is not employment. Ignored unless <c>Features:RecruiterSignals</c> is on.</summary>
    public int? MinBillingOrganizationCount { get; set; }

    /// <summary>Recruiter signal: providers whose largest listed group has at most this many members (1 to 1,000; 1 means solo). Ignored unless <c>Features:RecruiterSignals</c> is on.</summary>
    public int? MaxGroupSize { get; set; }

    /// <summary>Recruiter signal: providers at or above this Medicare volume percentile (50, 75 or 90) within their primary taxonomy and practice state. Ignored unless <c>Features:RecruiterSignals</c> is on.</summary>
    public int? MinMedicareVolumePercentile { get; set; }

    /// <summary>
    /// Recruiter signal: providers whose practice address changed in the NPPES record within this many days (30, 90 or 180). Applied only when the change feed has at
    /// least 90 days of history and <c>Features:RecruiterSignals</c> is on.
    /// </summary>
    public int? PracticeAddressChangedWithinDays { get; set; }

    /// <summary>NPPES endpoint types (DIRECT, CONNECT, SOAP, FHIR, REST, OTHERS): providers with an endpoint of any of them.</summary>
    public List<string>? EndpointTypeFilter { get; set; }

    /// <summary>Starts with, case-insensitive; organizations only.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.Provider.MaxLengthValues.AuthorizedOfficialLastName)]
    public string? AuthorizedOfficialLastName { get; set; }

    /// <summary>Medical school graduation year, from (inclusive). A clinician without a published year never matches a year filter.</summary>
    public int? GraduationYearFrom { get; set; }

    /// <summary>Medical school graduation year, to (inclusive).</summary>
    public int? GraduationYearTo { get; set; }

    /// <summary>Contains, case-insensitive, on the medical school as CMS writes it.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.ProviderClinicianProfile.MaxLengthValues.MedicalSchool)]
    public string? MedicalSchool { get; set; }

    /// <summary>CMS Certification Numbers (six characters). A provider matches when affiliated with any of them.</summary>
    public List<string>? FacilityCcnFilter { get; set; }

    /// <summary>County FIPS codes (five digits). A provider matches when the county of their practice ZIP code (the approximate ZIP to county link) is any of them. Used by the shortage map's "Find providers in this county".</summary>
    public List<string>? CountyFipsFilter { get; set; }

    /// <summary>The group's Medicare PECOS associate ID (digits); lists the clinicians of one group.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.ProviderGroupAffiliation.MaxLengthValues.GroupPacId)]
    public string? GroupPacId { get; set; }

    /// <summary><c>true</c> keeps clinicians CMS lists as offering telehealth. <c>false</c> or unset applies no filter: CMS does not publish a "no", so absence is not matched.</summary>
    public bool? OffersTelehealth { get; set; }

    /// <summary><c>true</c> keeps clinicians whose Medicare assignment is <c>Yes</c> (not <c>Maybe</c>, which CMS means as case by case, and not an unpublished value). <c>false</c> or unset applies no filter: an unpublished value is not a "no".</summary>
    public bool? AcceptsMedicareAssignment { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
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

        if (EndpointTypeFilter is { Count: > MaxEndpointTypeFilterItems })
            yield return new ValidationResult($"{nameof(EndpointTypeFilter)} can have at most {MaxEndpointTypeFilterItems} entries.", [nameof(EndpointTypeFilter)]);

        foreach (var error in CheckList(EndpointTypeFilter, nameof(EndpointTypeFilter), x => x.Length <= DbEntity.ProviderEndpoint.MaxLengthValues.EndpointType && x.All(char.IsAsciiLetter), "must be an endpoint type such as DIRECT or FHIR"))
            yield return error;

        if (!string.IsNullOrWhiteSpace(ReassignsToNpi) && !NpiValidator.IsTenDigits(ReassignsToNpi.Trim()))
            yield return new ValidationResult("The organization NPI must be 10 digits.", [nameof(ReassignsToNpi)]);

        if (MinLicenseStateCount is { } licenseStates && (licenseStates < MinLicenseStateCountLowest || licenseStates > MinLicenseStateCountHighest))
            yield return new ValidationResult($"The minimum number of license states must be between {MinLicenseStateCountLowest} and {MinLicenseStateCountHighest}.", [nameof(MinLicenseStateCount)]);

        if (OutOfStateLicenseWithinDays is { } outOfState && !OutOfStateLicenseDays.Contains(outOfState))
            yield return new ValidationResult($"The out-of-state license window must be one of {string.Join(", ", OutOfStateLicenseDays)} days.", [nameof(OutOfStateLicenseWithinDays)]);

        if (MinBillingOrganizationCount is { } organizations && (organizations < MinBillingOrganizationCountLowest || organizations > MinBillingOrganizationCountHighest))
            yield return new ValidationResult($"The minimum number of billing organizations must be between {MinBillingOrganizationCountLowest} and {MinBillingOrganizationCountHighest}.", [nameof(MinBillingOrganizationCount)]);

        if (MaxGroupSize is { } groupSize && (groupSize < 1 || groupSize > MaxGroupSizeHighest))
            yield return new ValidationResult($"The largest group size must be between 1 and {MaxGroupSizeHighest}.", [nameof(MaxGroupSize)]);

        if (MinMedicareVolumePercentile is { } percentile && !MedicareVolumePercentiles.Contains(percentile))
            yield return new ValidationResult($"The Medicare volume percentile must be one of {string.Join(", ", MedicareVolumePercentiles)}.", [nameof(MinMedicareVolumePercentile)]);

        if (PracticeAddressChangedWithinDays is { } moved && !PracticeAddressChangedDays.Contains(moved))
            yield return new ValidationResult($"The practice address change window must be one of {string.Join(", ", PracticeAddressChangedDays)} days.", [nameof(PracticeAddressChangedWithinDays)]);

        if (MedicareSpecialtyFilter is { Count: > MaxMedicareSpecialtyFilterItems })
            yield return new ValidationResult($"{nameof(MedicareSpecialtyFilter)} can have at most {MaxMedicareSpecialtyFilterItems} entries.", [nameof(MedicareSpecialtyFilter)]);

        foreach (var error in CheckList(MedicareSpecialtyFilter, nameof(MedicareSpecialtyFilter), x => x.Length <= DbEntity.MedicareEnrollmentSpecialty.MaxLengthValues.ProviderTypeCode && x.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'), "must be a CMS provider type code such as 14-08"))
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

        if (!string.IsNullOrWhiteSpace(NearPostalCode) && !IsPostalCode(NearPostalCode))
            yield return new ValidationResult("The ZIP code to search near must be 5 digits, optionally followed by 4 more (30342 or 30342-1234).", [nameof(NearPostalCode)]);

        if (RadiusMiles is { } radius && (radius < 1 || radius > MaxRadiusMiles))
            yield return new ValidationResult($"The radius must be between 1 and {MaxRadiusMiles} miles.", [nameof(RadiusMiles)]);

        if (RadiusMiles is not null && string.IsNullOrWhiteSpace(NearPostalCode))
            yield return new ValidationResult("A radius needs the ZIP code to search near.", [nameof(RadiusMiles)]);

        if (!string.IsNullOrWhiteSpace(Phone) && (NpiNormalization.PhoneDigits(Phone)?.Length ?? 0) < 7)
            yield return new ValidationResult("A phone number needs at least 7 digits.", [nameof(Phone)]);

        if (!string.IsNullOrWhiteSpace(LicenseStateCode) && !IsTwoLetters(LicenseStateCode))
            yield return new ValidationResult("The license state must be a 2-letter state code.", [nameof(LicenseStateCode)]);

        // A first name alone matches millions of rows and has no index to read them from; it only refines a last name search.
        if (!string.IsNullOrWhiteSpace(FirstName) && string.IsNullOrWhiteSpace(LastName))
            yield return new ValidationResult("A first name needs the last name; it only narrows a last name search.", [nameof(FirstName)]);

        if (!string.IsNullOrWhiteSpace(LicenseNumber) && string.IsNullOrWhiteSpace(LicenseStateCode))
            yield return new ValidationResult("A license number needs the license state.", [nameof(LicenseNumber)]);

        if (GraduationYearFrom is < MinGraduationYear or > MaxGraduationYear)
            yield return new ValidationResult($"The graduation year must be between {MinGraduationYear} and {MaxGraduationYear}.", [nameof(GraduationYearFrom)]);

        if (GraduationYearTo is < MinGraduationYear or > MaxGraduationYear)
            yield return new ValidationResult($"The graduation year must be between {MinGraduationYear} and {MaxGraduationYear}.", [nameof(GraduationYearTo)]);

        if (GraduationYearFrom is { } gf && GraduationYearTo is { } gt && gf > gt)
            yield return new ValidationResult("The graduation year range must start on or before its end.", [nameof(GraduationYearFrom), nameof(GraduationYearTo)]);

        if (InShortageCountyFilter is { Count: > 3 } || (InShortageCountyFilter is not null && InShortageCountyFilter.Any(x => !Enum.IsDefined(x))))
            yield return new ValidationResult("InShortageCountyFilter can have at most three known disciplines.", [nameof(InShortageCountyFilter)]);

        if (PerformsHcpcsFilter is { Count: > MaxHcpcsFilterItems })
            yield return new ValidationResult($"PerformsHcpcsFilter can have at most {MaxHcpcsFilterItems} entries.", [nameof(PerformsHcpcsFilter)]);

        if (PerformsHcpcsFilter is not null && PerformsHcpcsFilter.Any(x => string.IsNullOrWhiteSpace(x) || x.Trim().Length != DbEntity.ProviderTopService.MaxLengthValues.HcpcsCode || !x.Trim().All(char.IsAsciiLetterOrDigit)))
            yield return new ValidationResult("Every PerformsHcpcsFilter entry must be a 5 character HCPCS code.", [nameof(PerformsHcpcsFilter)]);

        if (CountyFipsFilter is { Count: > MaxCountyFipsFilterItems })
            yield return new ValidationResult($"CountyFipsFilter can have at most {MaxCountyFipsFilterItems} entries.", [nameof(CountyFipsFilter)]);

        foreach (var error in CheckList(CountyFipsFilter, nameof(CountyFipsFilter), x => x.Length == DbEntity.ZipCounty.MaxLengthValues.CountyFips && x.All(char.IsAsciiDigit), "must be a 5 digit county FIPS code"))
            yield return error;

        foreach (var error in CheckList(FacilityCcnFilter, nameof(FacilityCcnFilter), x => x.Length == DbEntity.Facility.MaxLengthValues.Ccn && x.All(char.IsAsciiLetterOrDigit), "must be a 6 character CCN"))
            yield return error;

        if (!string.IsNullOrWhiteSpace(GroupPacId) && !GroupPacId.Trim().All(char.IsAsciiDigit))
            yield return new ValidationResult("The group PAC ID must be digits.", [nameof(GroupPacId)]);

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
