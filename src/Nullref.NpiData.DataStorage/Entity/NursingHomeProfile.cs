namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// One nursing home from the CMS Care Compare Provider Information file (plan executive phase 1, G6; source <c>CmsNursingHomeProviderInfo</c>, kind 61): chain, ratings,
/// turnover and the number of administrators who left. Keyed by CCN; the home's name and address are not stored (NPPES, <see cref="FacilityEnrollment"/> have them). Self-reported
/// to CMS, with CMS's own footnote codes dropped: a value CMS suppresses is null here. Replaced as a snapshot.
/// </summary>
public class NursingHomeProfile : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Ccn = 6;
        public const int OwnershipType = 60;
        public const int ChainName = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.Ccn)]
    [Indexed(isUnique: true)]
    public string Ccn { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.OwnershipType)]
    public string? OwnershipType { get; set; }

    public int? CertifiedBeds { get; set; }

    [Indexed]
    public int? ChainId { get; set; }

    [MaxLength(MaxLengthValues.ChainName)]
    public string? ChainName { get; set; }

    /// <summary>The number of facilities CMS lists in the chain.</summary>
    public int? ChainFacilityCount { get; set; }

    /// <summary>Overall five-star rating, 1 to 5.</summary>
    public int? OverallRating { get; set; }

    /// <summary>Staffing five-star rating, 1 to 5.</summary>
    public int? StaffingRating { get; set; }

    /// <summary>Reported total nurse staffing hours per resident per day.</summary>
    public decimal? TotalNurseHoursPerResidentDay { get; set; }

    /// <summary>Total nursing staff turnover, a percent.</summary>
    public decimal? TotalNursingTurnover { get; set; }

    /// <summary>Registered nurse turnover, a percent.</summary>
    public decimal? RnTurnover { get; set; }

    /// <summary>Number of administrators who have left the home.</summary>
    public int? AdministratorsLeft { get; set; }

    public bool? ChangedOwnershipLast12Months { get; set; }

    /// <summary>The file's processing date.</summary>
    public DateTime? ProcessingDate { get; set; }
}
