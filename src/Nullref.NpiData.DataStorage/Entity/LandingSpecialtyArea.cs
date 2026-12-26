namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// How many active individual providers have a taxonomy as their <b>primary</b> one in a state, or in a city of it (plan W9). A state row has an empty
/// <see cref="CitySlug"/>, and the state row with an empty <see cref="TaxonomyCode"/> is the state's total over all specialties. State rows exist for every count, city rows only from the indexing threshold (5), so a missing city row means "fewer than that",
/// not zero. Computed after every NPPES import, never imported.
/// </summary>
public class LandingSpecialtyArea : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int TaxonomyCode = 10;
        public const int State = 2;
        public const int CitySlug = 80;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>Empty for the state total row (all specialties). <c>AllowEmptyStrings</c>: an empty value is meaningful here, and the plain attribute makes the validator reject it.</summary>
    [Required(AllowEmptyStrings = true)]
    [MaxLength(MaxLengthValues.TaxonomyCode)]
    [Indexed(name: "CodeState", columnIndex: 0)]
    public string TaxonomyCode { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.State)]
    [Indexed(name: "CodeState", columnIndex: 1)]
    [Indexed(name: "StateCity", columnIndex: 0)]
    public string State { get; set; } = string.Empty;

    /// <summary>Empty for a state row.</summary>
    [Required(AllowEmptyStrings = true)]
    [MaxLength(MaxLengthValues.CitySlug)]
    [Indexed(name: "StateCity", columnIndex: 1)]
    public string CitySlug { get; set; } = string.Empty;

    [Required]
    public int ProviderCount { get; set; }

    public Guid? ComputedFromRunId { get; set; }

    [Required]
    public DateTime ComputedTimestamp { get; set; }
}
