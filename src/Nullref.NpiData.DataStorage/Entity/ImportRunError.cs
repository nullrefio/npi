namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// One row the importer rejected. The importer keeps at most 1,000 of these per run (the run's
/// <c>Rejected</c> counter still counts every one), so a badly broken file cannot flood the table.
/// </summary>
public class ImportRunError : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Npi = 10;
        public const int Message = 2000;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ImportRunId { get; set; }

    /// <summary>1-based data row number in the file (the header is not counted).</summary>
    [Required]
    public int RowNumber { get; set; }

    [MaxLength(MaxLengthValues.Npi)]
    public string? Npi { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Message)]
    public string Message { get; set; } = string.Empty;

    // Navigation properties
    public virtual ImportRun ImportRun { get; set; }
}
