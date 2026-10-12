using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// SAM.gov Exclusions public extract (<c>SAM_Exclusions_Public_Extract_V2_*.CSV</c>, refreshed daily). Replaces <c>provider_sam_exclusion</c> as a snapshot.
/// Linking is <b>exact NPI only</b> (plan E-D3 and X-principle 3): the extract's NPI column is filled on about one row in nine, and a blank or all-zero value
/// (<c>0000000000</c> is on 12,454 rows of the real file) means "no NPI". Rows without a usable NPI are counted (<c>no_npi</c>) and not staged, so
/// <c>Unmatched</c> means "an NPI the extract names that NPPES does not have". Names, addresses, UEI, CAGE, comments and cross-references are not mapped, so they
/// cannot be read. Profiled on the real file: <c>docs/profile-gsa-sam-exclusions.md</c>.
/// </summary>
public sealed class GsaSamExclusionsSource : ISnapshotImportSource
{
    public const string Classification = "Classification";
    public const string Program = "Exclusion Program";
    public const string Agency = "Excluding Agency";
    public const string Type = "Exclusion Type";
    public const string ActiveDate = "Active Date";
    public const string TerminationDate = "Termination Date";
    public const string SamNumber = "SAM Number";
    public const string Npi = "NPI";
    public const string CreationDate = "Creation_Date";

    private const string DateFormat = "yyyy-MM-dd";

    public static readonly GsaSamExclusionsSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.GsaSamExclusions;

    public string Name => nameof(ImportFileKindConstants.GsaSamExclusions);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://sam.gov/data-services/Exclusions/Public%20V2?privacy=Public";

    public SourceColumns Columns { get; } = new(
        [
            Classification, "Name", "Prefix", "First", "Middle", "Last", "Suffix", "Address 1", "Address 2", "Address 3", "Address 4", "City", "State / Province", "Country", "Zip Code",
            "Open Data Flag", "Blank (Deprecated)", "Unique Entity ID", Program, Agency, "CT Code", Type, "Additional Comments", ActiveDate, TerminationDate, "Record Status",
            "Cross-Reference", SamNumber, "CAGE", Npi, CreationDate,
        ],
        mapped: [Classification, Program, Agency, Type, ActiveDate, TerminationDate, SamNumber, Npi, CreationDate],
        optional:
        [
            "Name", "Prefix", "First", "Middle", "Last", "Suffix", "Address 1", "Address 2", "Address 3", "Address 4", "City", "State / Province", "Country", "Zip Code",
            "Open Data Flag", "Blank (Deprecated)", "Unique Entity ID", "CT Code", "Additional Comments", "Record Status", "Cross-Reference", "CAGE", Program, Agency, Type, CreationDate,
        ],
        aliases: new Dictionary<string, string>(),
        npiColumn: Npi,
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("sam_row",
        [
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("sam_number", NpgsqlDbType.Varchar, 40, NotNull: true),
            new StageField("classification", NpgsqlDbType.Varchar, 50, NotNull: true),
            new StageField("exclusion_program", NpgsqlDbType.Varchar, 100),
            new StageField("exclusion_type", NpgsqlDbType.Varchar, 100),
            new StageField("excluding_agency", NpgsqlDbType.Varchar, 100),
            new StageField("active_date", NpgsqlDbType.TimestampTz),
            new StageField("termination_date", NpgsqlDbType.TimestampTz),
            new StageField("is_indefinite", NpgsqlDbType.Boolean, NotNull: true),
            new StageField("created_in_sam_date", NpgsqlDbType.TimestampTz),
        ]),
    ];

    public string? MatchTable => "sam_row";

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("gsa-sam-exclusions.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var npi = SamNpi(row);
        if (npi is null)
        {
            row.Stats.Count("no_npi");
            return;
        }

        var samNumber = row.Code(SamNumber, 40) ?? throw new RowRejectedException("The SAM number is empty.", npi);
        var classification = row.Text(Classification, 50) ?? throw new RowRejectedException("The classification is empty.", npi);

        var termination = row.Code(TerminationDate, 20);
        var indefinite = termination is not null && termination.Equals("Indefinite", StringComparison.OrdinalIgnoreCase);
        var terminationDate = indefinite || termination is null ? null : row.Date(TerminationDate, DateFormat);

        sink.Add("sam_row", npi, samNumber, classification, row.Text(Program, 100), row.Text(Type, 100), row.Text(Agency, 100),
            row.Date(ActiveDate, DateFormat), terminationDate, indefinite, row.Date(CreationDate, DateFormat));
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }

    /// <summary>The NPI, or null when the row has none (blank or all zeros). A present but malformed NPI rejects the row.</summary>
    private static string? SamNpi(SourceRow row)
    {
        var value = row.Code(Npi, 20);
        if (value is null || value.All(c => c == '0'))
        {
            return null;
        }

        return value.Length == 10 && value.All(char.IsAsciiDigit)
            ? value
            : throw new RowRejectedException("The NPI is not 10 digits.", null);
    }
}
