namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// One run of the importer over one file. Written by <c>Nullref.NpiData.Import</c> (through EF),
/// read by the API (<c>import-run</c>) so the website can say when the data is current.
/// </summary>
/// <remarks>
/// The counters are updated per merge chunk while the run is <see cref="ImportRunStatusConstants.Running"/>.
/// A crash leaves a run that never finished; the importer marks such runs
/// <see cref="ImportRunStatusConstants.Failed"/> on its next start, so there is never a stuck Running row for long.
/// </remarks>
public class ImportRun : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int FileName = 260;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.FileName)]
    public string FileName { get; set; } = string.Empty;

    [Required]
    [EnumConstraint(typeof(ImportFileKindConstants))]
    public ImportFileKindConstants FileKind { get; set; } = ImportFileKindConstants.Unknown;

    [Required]
    public long FileSizeBytes { get; set; }

    [Required]
    public DateTime StartedTimestamp { get; set; } = DateTime.UtcNow;

    public DateTime? FinishedTimestamp { get; set; }

    [Required]
    [Indexed]
    [EnumConstraint(typeof(ImportRunStatusConstants))]
    public ImportRunStatusConstants Status { get; set; } = ImportRunStatusConstants.Unknown;

    [Required]
    public int RowsRead { get; set; }

    [Required]
    public int Inserted { get; set; }

    [Required]
    public int Updated { get; set; }

    [Required]
    public int Unchanged { get; set; }

    [Required]
    public int Rejected { get; set; }

    /// <summary>
    /// Providers in the database when the run finished (all of them, not just this file's). Counted once per
    /// run so the website can show the size of the registry without counting millions of rows per request.
    /// </summary>
    [Required]
    public int TotalProviders { get; set; }

    /// <summary>Of <see cref="TotalProviders"/>, the individuals (entity type 1).</summary>
    [Required]
    public int IndividualCount { get; set; }

    /// <summary>Of <see cref="TotalProviders"/>, the organizations (entity type 2).</summary>
    [Required]
    public int OrganizationCount { get; set; }

    [MaxLengthUnbounded]
    public string? Message { get; set; }

    // Navigation properties
    public virtual List<ImportRunError> ImportRunErrorList { get; set; } = [];
    public virtual List<Provider> ProviderList { get; set; } = [];
}
