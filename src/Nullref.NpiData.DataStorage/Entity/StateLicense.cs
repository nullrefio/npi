namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// A licence a state board publishes (plan E8). Keyed by licence, <b>not</b> by NPI: boards do not collect NPIs. No name, date of birth, address
/// or other personal detail of the licensee is stored; a provider is linked at read time by joining <c>provider_taxonomy.license_state_code</c> and
/// the normalised <c>license_number</c> (<c>NpiNormalization.LicenseNumberNormalized</c>, the same rule on both sides). Written only by the
/// <c>StateBoard*</c> importers, each of which replaces the rows of its own state. The board's own words (status, discipline text) are kept as
/// written and never paraphrased.
/// </summary>
public class StateLicense : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int StateCode = 2;
        public const int LicenseNumber = 30;
        public const int Board = 100;
        public const int LicenseType = 100;
        public const int Status = 50;
        public const int DisciplineSummary = 500;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.StateCode)]
    [Indexed(name: "StateLicenseKey", columnIndex: 0)]
    public string StateCode { get; set; } = string.Empty;

    /// <summary>As the board writes it.</summary>
    [Required]
    [MaxLength(MaxLengthValues.LicenseNumber)]
    public string LicenseNumber { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.LicenseNumber)]
    [Indexed(name: "StateLicenseKey", columnIndex: 1)]
    public string LicenseNumberNormalized { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.Board)]
    public string Board { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.LicenseType)]
    public string? LicenseType { get; set; }

    /// <summary>As the board reports it, for example "Active".</summary>
    [MaxLength(MaxLengthValues.Status)]
    public string? Status { get; set; }

    /// <summary>The board's own current/not current flag where it publishes one; null otherwise (no board file read so far has one).</summary>
    public bool? IsCurrent { get; set; }

    public DateTime? IssueDate { get; set; }

    public DateTime? ExpirationDate { get; set; }

    /// <summary>Whether the board's file says the licence has a public disciplinary action; null when the board does not publish it.</summary>
    public bool? HasPublicDiscipline { get; set; }

    /// <summary>The board's own text about the action, never paraphrased.</summary>
    [MaxLength(MaxLengthValues.DisciplineSummary)]
    public string? DisciplineSummary { get; set; }
}
