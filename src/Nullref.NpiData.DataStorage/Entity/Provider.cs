namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// One NPPES provider, keyed by NPI: a person or an organization. About 9.55 million rows.
/// Only the 94 relevant NPPES columns are kept (see <c>docs/npi-profile.md</c> and <c>SCHEMA.md</c>).
/// </summary>
/// <remarks>
/// <para>
/// <b>Derived search columns</b> (<see cref="CredentialNormalized"/>, <see cref="PracticePostalCode5"/>,
/// <see cref="PrimaryTaxonomyCode"/>, <see cref="SourceHash"/>) are a documented denormalized cache,
/// the exception the standard allows (section 3, "Derived values"): the importer computes them while
/// parsing and writes them in the same statement as the values they come from, so they can never
/// disagree with their source. Do not compute them anywhere else.
/// </para>
/// <para>
/// A deactivated NPI that NPPES publishes with only its NPI and dates has no entity type, name or
/// address; every one of those properties is therefore nullable or defaults to Unknown.
/// </para>
/// </remarks>
public class Provider : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Npi = 10;
        public const int LastName = 35;
        public const int FirstName = 35;
        public const int MiddleName = 20;
        public const int NameSuffix = 5;
        public const int OrganizationName = 100;
        public const int Credential = 20;
        public const int CredentialNormalized = 20;
        public const int OtherLastName = 35;
        public const int OtherFirstName = 35;
        public const int PracticeAddressLine1 = 55;
        public const int PracticeAddressLine2 = 55;
        public const int PracticeCity = 40;
        public const int PracticeState = 40;
        public const int PracticePostalCode = 20;
        public const int PracticePostalCode5 = 5;
        public const int PracticeCountryCode = 2;
        public const int PracticePhone = 20;
        public const int MailingAddressLine1 = 55;
        public const int MailingAddressLine2 = 55;
        public const int MailingCity = 40;
        public const int MailingState = 40;
        public const int MailingPostalCode = 20;
        public const int MailingPhone = 20;
        public const int AuthorizedOfficialFirstName = 35;
        public const int AuthorizedOfficialLastName = 35;
        public const int AuthorizedOfficialTitle = 35;
        public const int AuthorizedOfficialPhone = 20;
        public const int PrimaryTaxonomyCode = 10;
        public const int SourceHash = 44;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.Npi)]
    [Indexed(isUnique: true)]
    public string Npi { get; set; } = string.Empty;

    [Required]
    [Indexed]
    [EnumConstraint(typeof(NpiEntityTypeConstants))]
    public NpiEntityTypeConstants EntityType { get; set; } = NpiEntityTypeConstants.Unknown;

    // ----- names -----

    [MaxLength(MaxLengthValues.LastName)]
    [Indexed(name: "ProviderName", columnIndex: 0)]
    public string? LastName { get; set; }

    [MaxLength(MaxLengthValues.FirstName)]
    [Indexed(name: "ProviderName", columnIndex: 1)]
    public string? FirstName { get; set; }

    [MaxLength(MaxLengthValues.MiddleName)]
    public string? MiddleName { get; set; }

    [MaxLength(MaxLengthValues.NameSuffix)]
    public string? NameSuffix { get; set; }

    [MaxLength(MaxLengthValues.OrganizationName)]
    [Indexed]
    public string? OrganizationName { get; set; }

    /// <summary>The credential as NPPES wrote it, for example <c>M.D.</c>.</summary>
    [MaxLength(MaxLengthValues.Credential)]
    public string? Credential { get; set; }

    /// <summary>Derived: <see cref="Credential"/> without punctuation and spaces, so <c>M.D.</c> and <c>MD</c> match.</summary>
    [MaxLength(MaxLengthValues.CredentialNormalized)]
    [Indexed]
    public string? CredentialNormalized { get; set; }

    [Required]
    [EnumConstraint(typeof(ProviderSexConstants))]
    public ProviderSexConstants Sex { get; set; } = ProviderSexConstants.Unknown;

    // ----- former / other name -----

    [MaxLength(MaxLengthValues.OtherLastName)]
    public string? OtherLastName { get; set; }

    [MaxLength(MaxLengthValues.OtherFirstName)]
    public string? OtherFirstName { get; set; }

    public ProviderOtherNameTypeConstants? OtherNameType { get; set; }

    // ----- practice location (the main address) -----

    [MaxLength(MaxLengthValues.PracticeAddressLine1)]
    public string? PracticeAddressLine1 { get; set; }

    [MaxLength(MaxLengthValues.PracticeAddressLine2)]
    public string? PracticeAddressLine2 { get; set; }

    [MaxLength(MaxLengthValues.PracticeCity)]
    [Indexed(name: "PracticeLocation", columnIndex: 1)]
    public string? PracticeCity { get; set; }

    /// <summary>A 2-letter code for US addresses, free text for foreign ones.</summary>
    [MaxLength(MaxLengthValues.PracticeState)]
    [Indexed(name: "PracticeLocation", columnIndex: 0)]
    public string? PracticeState { get; set; }

    /// <summary>As NPPES wrote it, for example <c>303421234</c>.</summary>
    [MaxLength(MaxLengthValues.PracticePostalCode)]
    public string? PracticePostalCode { get; set; }

    /// <summary>Derived: the first five digits of <see cref="PracticePostalCode"/> for a US address.</summary>
    [MaxLength(MaxLengthValues.PracticePostalCode5)]
    [Indexed]
    public string? PracticePostalCode5 { get; set; }

    [MaxLength(MaxLengthValues.PracticeCountryCode)]
    public string? PracticeCountryCode { get; set; }

    /// <summary>Digits only.</summary>
    [MaxLength(MaxLengthValues.PracticePhone)]
    public string? PracticePhone { get; set; }

    // ----- mailing address -----

    [MaxLength(MaxLengthValues.MailingAddressLine1)]
    public string? MailingAddressLine1 { get; set; }

    [MaxLength(MaxLengthValues.MailingAddressLine2)]
    public string? MailingAddressLine2 { get; set; }

    [MaxLength(MaxLengthValues.MailingCity)]
    [Indexed(name: "MailingLocation", columnIndex: 1)]
    public string? MailingCity { get; set; }

    [MaxLength(MaxLengthValues.MailingState)]
    [Indexed(name: "MailingLocation", columnIndex: 0)]
    public string? MailingState { get; set; }

    [MaxLength(MaxLengthValues.MailingPostalCode)]
    public string? MailingPostalCode { get; set; }

    /// <summary>Digits only.</summary>
    [MaxLength(MaxLengthValues.MailingPhone)]
    public string? MailingPhone { get; set; }

    // ----- authorized official (organizations) -----

    [MaxLength(MaxLengthValues.AuthorizedOfficialFirstName)]
    public string? AuthorizedOfficialFirstName { get; set; }

    [MaxLength(MaxLengthValues.AuthorizedOfficialLastName)]
    public string? AuthorizedOfficialLastName { get; set; }

    [MaxLength(MaxLengthValues.AuthorizedOfficialTitle)]
    public string? AuthorizedOfficialTitle { get; set; }

    [MaxLength(MaxLengthValues.AuthorizedOfficialPhone)]
    public string? AuthorizedOfficialPhone { get; set; }

    // ----- specialty -----

    /// <summary>
    /// Derived: the code of the taxonomy slot flagged primary. 78% of providers have one slot only,
    /// so most specialty searches never touch <see cref="ProviderTaxonomy"/>.
    /// </summary>
    [MaxLength(MaxLengthValues.PrimaryTaxonomyCode)]
    [Indexed]
    public string? PrimaryTaxonomyCode { get; set; }

    // ----- dates (UTC) -----

    public DateTime? EnumerationDate { get; set; }

    [Indexed]
    public DateTime? LastUpdateDate { get; set; }

    public DateTime? CertificationDate { get; set; }

    [Indexed]
    public DateTime? DeactivationDate { get; set; }

    public DateTime? ReactivationDate { get; set; }

    // ----- import bookkeeping -----

    /// <summary>
    /// Derived: Base64 SHA-256 of the normalized kept fields and taxonomy slots, in a fixed order.
    /// The importer's change detector: an unchanged hash means the row is not touched.
    /// </summary>
    [Required]
    [MaxLength(MaxLengthValues.SourceHash)]
    public string SourceHash { get; set; } = string.Empty;

    [Required]
    [Indexed]
    public Guid LastImportRunId { get; set; }

    // Navigation properties
    public virtual ImportRun LastImportRun { get; set; }
    public virtual List<ProviderTaxonomy> ProviderTaxonomyList { get; set; } = [];

    /// <summary>CMS Doctors and Clinicians data (training, Medicare assignment). Null when the NPI is not in that file.</summary>
    public virtual ProviderClinicianProfile? ClinicianProfile { get; set; }
    public virtual List<ProviderGroupAffiliation> GroupAffiliationList { get; set; } = [];
    public virtual List<ProviderFacilityAffiliation> FacilityAffiliationList { get; set; } = [];

    /// <summary>OIG LEIE entries matched by exact NPI. Empty for nearly every provider.</summary>
    public virtual List<ProviderExclusion> ExclusionList { get; set; } = [];

    /// <summary>Secondary practice locations from the NPPES Practice Location Reference File (plan X1), in file order.</summary>
    public virtual List<ProviderPracticeLocation> PracticeLocationList { get; set; } = [];

    /// <summary>Additional organization names from the NPPES Other Name Reference File (plan X1).</summary>
    public virtual List<ProviderOtherName> OtherNameList { get; set; } = [];

    /// <summary>Electronic endpoints from the NPPES Endpoint Reference File (plan X1).</summary>
    public virtual List<ProviderEndpoint> EndpointList { get; set; } = [];

    /// <summary>SAM.gov exclusion extract entries matched by exact NPI. Empty for nearly every provider.</summary>
    public virtual List<ProviderSamExclusion> SamExclusionList { get; set; } = [];

    /// <summary>State Medicaid exclusion list entries matched by exact NPI, from the states whose lists are loaded. Empty for nearly every provider, and never proof that a state has not listed the NPI.</summary>
    public virtual List<ProviderStateMedicaidExclusion> StateMedicaidExclusionList { get; set; } = [];

    /// <summary>Medicare enrollments (CMS Public Provider Enrollment). Empty means no data, not "not enrolled".</summary>
    public virtual List<ProviderMedicareEnrollment> MedicareEnrollmentList { get; set; } = [];

    /// <summary>What the provider may order or refer for Medicare patients. Null when the NPI is not in the Order and Referring file.</summary>
    public virtual ProviderOrderReferring? OrderReferring { get; set; }

    public virtual ProviderOtpEnrollment? OtpEnrollment { get; set; }

    public virtual List<ProviderMipsScore> MipsScoreList { get; set; } = [];
    public virtual List<ProviderOptOut> OptOutList { get; set; } = [];
    public virtual List<ProviderRevocation> RevocationList { get; set; } = [];

    /// <summary>Pending initial Medicare enrollment (CMS pending files), at most one row per category. Empty means not listed, which is not "enrolled".</summary>
    public virtual List<ProviderMedicarePending> PendingList { get; set; } = [];

    /// <summary>Revalidation due dates from the CMS Revalidation Due Date List (only enrollments that have a date).</summary>
    public virtual List<ProviderRevalidationDue> RevalidationDueList { get; set; } = [];

    /// <summary>Medicare activity of the latest data year. Null when the NPI is not in the CMS utilization file.</summary>
    public virtual ProviderPracticeSummary? PracticeSummary { get; set; }

    /// <summary>Operator-entered request to hide the practice and/or mailing address from display (W-D9). Null for nearly every provider.</summary>
    public virtual ProviderDisplaySuppression? DisplaySuppression { get; set; }

    /// <summary>Part D prescribing of the latest data year. Null when the NPI is not in the CMS Part D file.</summary>
    public virtual ProviderPartDSummary? PartDSummary { get; set; }
    public virtual List<ProviderTopService> TopServiceList { get; set; } = [];

    /// <summary>Open Payments totals, at most one row per category. Empty when the NPI is in none of the Open Payments files.</summary>
    public virtual List<ProviderIndustryPayment> IndustryPaymentList { get; set; } = [];

    /// <summary>Active unless deactivated and not reactivated after that deactivation.</summary>
    [NotMapped]
    public bool IsActive => DeactivationDate == null || ReactivationDate > DeactivationDate;
}
