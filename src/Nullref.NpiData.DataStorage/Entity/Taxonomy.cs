namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// The NUCC Health Care Provider Taxonomy code set: code to specialty name. It is not part of the
/// NPPES file; <c>import-taxonomy</c> loads it from the NUCC CSV.
/// </summary>
/// <remarks>
/// <see cref="ProviderTaxonomy"/> deliberately has no foreign key to this table: an NPPES code can be
/// missing from a given NUCC version, and the provider data must load regardless. Services join on
/// <see cref="Code"/> and treat a miss as "no name".
/// </remarks>
public class Taxonomy : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Code = 10;
        public const int Grouping = 150;
        public const int Classification = 150;
        public const int Specialization = 150;
        public const int DisplayName = 300;
        public const int Section = 20;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.Code)]
    [Indexed(isUnique: true)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.Grouping)]
    public string? Grouping { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Classification)]
    public string Classification { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.Specialization)]
    public string? Specialization { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.DisplayName)]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>NUCC section: <c>Individual</c> or <c>Non-Individual</c>.</summary>
    [MaxLength(MaxLengthValues.Section)]
    public string? Section { get; set; }
}
