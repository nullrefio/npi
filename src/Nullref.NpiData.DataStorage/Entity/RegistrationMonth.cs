namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// NPI registrations per month (plan executive phase 1, G1): how many NPIs were enumerated in a month, for the last 120 months, by current primary taxonomy and
/// practice state. <b>Includes NPIs deactivated since</b>: a registration happened either way, and the charts say so. An empty <see cref="TaxonomyCode"/> is all
/// specialties and an empty <see cref="State"/> is the whole country (foreign addresses included); a provider without a primary taxonomy counts only in the
/// all-specialty rows. Recomputed with the landing tables, never imported.
/// </summary>
public class RegistrationMonth : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int TaxonomyCode = 10;
        public const int State = 2;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required(AllowEmptyStrings = true)]
    [MaxLength(MaxLengthValues.TaxonomyCode)]
    [Indexed(name: "CodeStateTypeMonth", columnIndex: 0)]
    public string TaxonomyCode { get; set; } = string.Empty;

    [Required(AllowEmptyStrings = true)]
    [MaxLength(MaxLengthValues.State)]
    [Indexed(name: "CodeStateTypeMonth", columnIndex: 1)]
    public string State { get; set; } = string.Empty;

    [Required]
    [EnumConstraint(typeof(NpiEntityTypeConstants))]
    [Indexed(name: "CodeStateTypeMonth", columnIndex: 2)]
    public NpiEntityTypeConstants EntityType { get; set; } = NpiEntityTypeConstants.Unknown;

    /// <summary>The first day of the month (UTC).</summary>
    [Required]
    [Indexed(name: "CodeStateTypeMonth", columnIndex: 3)]
    public DateTime Month { get; set; }

    [Required]
    public int Count { get; set; }

    public Guid? ComputedFromRunId { get; set; }

    [Required]
    public DateTime ComputedTimestamp { get; set; }
}
