using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;
using Nullref.NpiData.DataStorage.Services.Core.Features.Area.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>
/// The full provider record: every field the database stores, a strict superset of
/// <see cref="ProviderListModel"/>.
/// </summary>
[ReadOnly(true)]
public class ProviderModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.Provider.MaxLengthValues.Npi)]
    public string Npi { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(ModelMaxLengthValues.DisplayName)]
    public string DisplayName { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(NpiEntityTypeConstants))]
    public NpiEntityTypeConstants EntityType { get; internal set; }

    [Required]
    public bool IsActive { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.LastName)]
    public string? LastName { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.FirstName)]
    public string? FirstName { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.MiddleName)]
    public string? MiddleName { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.NameSuffix)]
    public string? NameSuffix { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.OrganizationName)]
    public string? OrganizationName { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.Credential)]
    public string? Credential { get; internal set; }

    [Required]
    [EnumDataType(typeof(ProviderSexConstants))]
    public ProviderSexConstants Sex { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.OtherLastName)]
    public string? OtherLastName { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.OtherFirstName)]
    public string? OtherFirstName { get; internal set; }

    [EnumDataType(typeof(ProviderOtherNameTypeConstants))]
    public ProviderOtherNameTypeConstants? OtherNameType { get; internal set; }

    // practice location
    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticeAddressLine1)]
    public string? PracticeAddressLine1 { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticeAddressLine2)]
    public string? PracticeAddressLine2 { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticeCity)]
    public string? PracticeCity { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticeState)]
    public string? PracticeState { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticePostalCode)]
    public string? PracticePostalCode { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticeCountryCode)]
    public string? PracticeCountryCode { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticePhone)]
    public string? PracticePhone { get; internal set; }

    // mailing address
    [MaxLength(DbEntity.Provider.MaxLengthValues.MailingAddressLine1)]
    public string? MailingAddressLine1 { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.MailingAddressLine2)]
    public string? MailingAddressLine2 { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.MailingCity)]
    public string? MailingCity { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.MailingState)]
    public string? MailingState { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.MailingPostalCode)]
    public string? MailingPostalCode { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.MailingPhone)]
    public string? MailingPhone { get; internal set; }

    // authorized official (organizations)
    [MaxLength(DbEntity.Provider.MaxLengthValues.AuthorizedOfficialFirstName)]
    public string? AuthorizedOfficialFirstName { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.AuthorizedOfficialLastName)]
    public string? AuthorizedOfficialLastName { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.AuthorizedOfficialTitle)]
    public string? AuthorizedOfficialTitle { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.AuthorizedOfficialPhone)]
    public string? AuthorizedOfficialPhone { get; internal set; }

    // specialty
    [MaxLength(DbEntity.Provider.MaxLengthValues.PrimaryTaxonomyCode)]
    public string? PrimaryTaxonomyCode { get; internal set; }

    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.DisplayName)]
    public string? PrimaryTaxonomy { get; internal set; }

    /// <summary>Every taxonomy slot, primary first, then by slot.</summary>
    [Required]
    public List<ProviderTaxonomyModel> Taxonomies { get; internal set; } = [];

    // enrichment: CMS Doctors and Clinicians (sections are empty or null when CMS has no record of the NPI)
    /// <summary>Training and CMS specialty; null when CMS has no clinician record for the NPI.</summary>
    public ProviderTrainingModel? Training { get; internal set; }

    /// <summary>Group practices CMS lists the clinician with, one per group and address.</summary>
    [Required]
    public List<ProviderGroupModel> Groups { get; internal set; } = [];

    /// <summary>Hospitals and other facilities CMS lists the clinician as affiliated with.</summary>
    [Required]
    public List<ProviderFacilityModel> Facilities { get; internal set; } = [];

    /// <summary>Whether CMS lists the clinician as offering telehealth. Null means not published, which is not a "no".</summary>
    public bool? OffersTelehealth { get; internal set; }

    /// <summary>The clinician's Medicare assignment as CMS publishes it; <c>Unknown</c> when it is not published (never read as "does not accept").</summary>
    [Required]
    [EnumDataType(typeof(MedicareAssignmentConstants))]
    public MedicareAssignmentConstants AcceptsMedicareAssignment { get; internal set; }

    // enrichment: CMS Medicare utilization and Part D prescribing
    /// <summary>Medicare activity, top services and Part D prescribing, each with its data year. <c>null</c> when none of the three CMS files has the NPI.</summary>
    public PracticeActivityModel? PracticeActivity { get; internal set; }

    // enrichment: state license boards
    /// <summary>What the TX and CA boards' public files say about the licenses NPPES lists, one entry per license in a state whose board file is loaded. <c>null</c> when none applies: a license in another state, or a board not loaded, says nothing.</summary>
    public List<StateLicenseModel>? StateLicenses { get; internal set; }

    // enrichment: CMS Open Payments
    /// <summary>Open Payments totals per category (general, research, ownership), each with its program year. <c>null</c> when the NPI is in none of the files: not being listed says nothing about payments. Never searchable or sortable.</summary>
    public List<IndustryPaymentModel>? IndustryPayments { get; internal set; }

    // enrichment: CMS MIPS
    /// <summary>MIPS scores of the latest performance year, one per reporting source. <c>null</c> when the NPI is not in the file: no data, never a zero. Never searchable or sortable.</summary>
    public List<MipsScoreModel>? MipsScores { get; internal set; }

    // NPPES side files
    /// <summary>Secondary practice locations from the NPPES Practice Location Reference File, in file order. <c>null</c> when NPPES lists none.</summary>
    public List<ProviderLocationModel>? SecondaryLocations { get; internal set; }

    /// <summary>Additional organization names (doing business as, former legal name, other) from the NPPES Other Name Reference File. <c>null</c> when NPPES lists none.</summary>
    public List<ProviderOtherNameModel>? OtherOrganizationNames { get; internal set; }

    /// <summary>Electronic endpoints (Direct, HIE, FHIR and others) from the NPPES Endpoint Reference File, as published. <c>null</c> when NPPES lists none.</summary>
    public List<ProviderEndpointModel>? Endpoints { get; internal set; }

    // enrichment: HRSA shortage designations
    /// <summary>HRSA shortage designations (geographic and population) in the county of the practice ZIP code, each approximate (see <see cref="ShortageAreaModel"/>). <c>null</c> when the county is unknown or the data lists none: absence is never a statement about the area.</summary>
    public List<ShortageAreaModel>? ShortageAreas { get; internal set; }

    // enrichment: Census, supply and BLS wages
    /// <summary>The county of the practice ZIP code as a place: population, providers in the provider's field per 100,000 residents next to the state, and the metro wage of the occupation (see <see cref="ProviderAreaContextModel"/>). <c>null</c> when the ZIP maps to no county. It describes the area, never the provider.</summary>
    public ProviderAreaContextModel? AreaContext { get; internal set; }

    // enrichment: CMS Medicare enrollment
    /// <summary>Medicare enrollment, order and refer, opt-out and revocation. <c>null</c> when none of the four CMS files has the NPI: no data, never "not enrolled".</summary>
    public MedicareStatusModel? Medicare { get; internal set; }

    // enrichment: recruiter signals (executive release V6)
    /// <summary>Counts and dates for the "Licenses and billing" line. <c>null</c> while <c>Features:RecruiterSignals</c> is off or when no fact exists: no data, never zero.</summary>
    public ProviderSignalModel? Signals { get; internal set; }

    // enrichment: HHS-OIG exclusion list and SAM.gov exclusions
    /// <summary>True when at least one <see cref="Exclusions"/> entry is in effect (no reinstatement date) or at least one <see cref="SamExclusions"/> or <see cref="StateMedicaidExclusions"/> entry is current. Exact NPI match only.</summary>
    [Required]
    public bool IsExcluded { get; internal set; }

    /// <summary>
    /// True when the practice and/or mailing street address is withheld at the provider's documented request (plan W-D9): the street lines are
    /// <c>null</c> and the ZIP+4 is cut to five digits. City, state, phone, name, licenses and exclusions are unchanged.
    /// </summary>
    [Required]
    public bool AddressSuppressed { get; internal set; }

    /// <summary>Every OIG list entry for the NPI, current first. Empty for nearly every provider. Linked by exact NPI only.</summary>
    [Required]
    public List<ProviderExclusionModel> Exclusions { get; internal set; } = [];

    /// <summary>Every SAM.gov exclusion extract entry that names the NPI, current first. Empty for nearly every provider. Linked by exact NPI only: the extract has an NPI on about one row in nine, so an empty list never means "not on SAM".</summary>
    [Required]
    public List<SamExclusionModel> SamExclusions { get; internal set; } = [];

    /// <summary>Entries of the state Medicaid exclusion lists that name the NPI, current first, for the states whose lists are loaded. Empty for nearly every provider, and never proof that a state has not listed the NPI.</summary>
    [Required]
    public List<StateMedicaidExclusionModel> StateMedicaidExclusions { get; internal set; } = [];

    // dates
    [LocalDateRange]
    public LocalDate? EnumerationDate { get; internal set; }

    [LocalDateRange]
    public LocalDate? LastUpdateDate { get; internal set; }

    [LocalDateRange]
    public LocalDate? CertificationDate { get; internal set; }

    [LocalDateRange]
    public LocalDate? DeactivationDate { get; internal set; }

    [LocalDateRange]
    public LocalDate? ReactivationDate { get; internal set; }
}
