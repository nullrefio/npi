namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// A Medicare opt-out affidavit (CMS Opt-Out Affidavits file): the practitioner treats Medicare patients under private contracts for
/// the period. Names and addresses in the file are never imported. Written only by the <c>CmsOptOut</c> importer.
/// </summary>
public class ProviderOptOut : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Specialty = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ProviderId { get; set; }

    [Required]
    public DateTime OptOutEffectiveDate { get; set; }

    public DateTime? OptOutEndDate { get; set; }

    [MaxLength(MaxLengthValues.Specialty)]
    public string? Specialty { get; set; }

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
