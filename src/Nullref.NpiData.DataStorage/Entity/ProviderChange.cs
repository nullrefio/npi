namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// One detected change to a provider's public record (plan W3): the append-only history behind the change feed. Written only by
/// the importers, inside the transaction that applies the change, so a rolled back import leaves no events. Never updated.
/// </summary>
/// <remarks>
/// <para>
/// <b>The feed cursor is <see cref="Sequence"/></b>, a database identity. The feed pages by <c>Sequence &gt; after</c>, so it
/// never skips or repeats a row while it grows. That holds because one importer runs at a time (a run in progress blocks the next);
/// two concurrent writers could commit out of order and a reader could pass a row that commits later.
/// </para>
/// <para>
/// <b>No street addresses.</b> <see cref="Summary"/>, <see cref="OldValue"/> and <see cref="NewValue"/> carry only city, state and
/// five digit ZIP for an address change, so a street hidden by <see cref="ProviderDisplaySuppression"/> cannot leak through the feed.
/// </para>
/// <para>
/// The first full NPPES load, and the first load of each source, write no events (they would add one row per provider).
/// Rows older than 24 months are pruned after each NPPES import (plan W-D3).
/// </para>
/// </remarks>
public class ProviderChange : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Npi = 10;
        public const int Summary = 300;
        public const int Value = 500;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>The feed cursor: ever increasing, assigned by the database.</summary>
    [Required]
    [Indexed(isUnique: true)]
    public long Sequence { get; internal set; }

    [Required]
    [Indexed]
    public Guid ProviderId { get; set; }

    /// <summary>Copied from the provider so the feed needs no join.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Npi)]
    [Indexed]
    public string Npi { get; set; } = string.Empty;

    [Required]
    [Indexed]
    public ProviderChangeTypeConstants ChangeType { get; set; } = ProviderChangeTypeConstants.Unknown;

    [Required]
    public Guid ImportRunId { get; set; }

    [Required]
    [Indexed]
    public DateTime DetectedTimestamp { get; set; }

    /// <summary>Human readable, built from the new values only, for example "Practice address changed to Atlanta, GA 30342".</summary>
    [Required]
    [MaxLength(MaxLengthValues.Summary)]
    public string Summary { get; set; } = string.Empty;

    /// <summary>Compact JSON of the changed fields as they were. Null for a change with no earlier value.</summary>
    [MaxLength(MaxLengthValues.Value)]
    public string? OldValue { get; set; }

    /// <summary>Compact JSON of the changed fields as they are now.</summary>
    [MaxLength(MaxLengthValues.Value)]
    public string? NewValue { get; set; }

    // Navigation properties
    public virtual Provider Provider { get; set; }
    public virtual ImportRun ImportRun { get; set; }
}
