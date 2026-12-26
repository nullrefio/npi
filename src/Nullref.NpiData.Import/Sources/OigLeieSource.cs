using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// HHS-OIG List of Excluded Individuals/Entities, full database (<c>UPDATED.csv</c>). Replaces <c>provider_exclusion</c> as a snapshot.
/// Linking is <b>exact NPI only</b> (plan E-D3): a row with a blank or all-zero NPI, or with an NPI that is not in <c>provider</c>, is
/// counted as Unmatched and linked to nobody. Names, UPIN, date of birth and address columns are not mapped, so they cannot be read.
/// </summary>
public sealed class OigLeieSource : ISnapshotImportSource
{
    public const string Npi = "NPI";
    public const string Type = "EXCLTYPE";
    public const string ExclusionDate = "EXCLDATE";
    public const string ReinstatementDate = "REINDATE";
    public const string WaiverDate = "WAIVERDATE";
    public const string WaiverState = "WVRSTATE";
    public const string General = "GENERAL";
    public const string Specialty = "SPECIALTY";

    private const string DateFormat = "yyyyMMdd";

    public static readonly OigLeieSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.OigLeie;

    public string Name => nameof(ImportFileKindConstants.OigLeie);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://oig.hhs.gov/exclusions/exclusions_list.asp";

    public SourceColumns Columns { get; } = new(
        ["LASTNAME", "FIRSTNAME", "MIDNAME", "BUSNAME", General, Specialty, "UPIN", Npi, "DOB", "ADDRESS", "CITY", "STATE", "ZIP", Type, ExclusionDate, ReinstatementDate, WaiverDate, WaiverState],
        mapped: [General, Specialty, Npi, Type, ExclusionDate, ReinstatementDate, WaiverDate, WaiverState],
        optional: ["LASTNAME", "FIRSTNAME", "MIDNAME", "BUSNAME", General, Specialty, "UPIN", "DOB", "ADDRESS", "CITY", "STATE", "ZIP", ReinstatementDate, WaiverDate, WaiverState],
        aliases: new Dictionary<string, string>(),
        npiColumn: Npi,
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("leie_row",
        [
            new StageField("npi", NpgsqlDbType.Varchar, 10),
            new StageField("exclusion_type_code", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("exclusion_date", NpgsqlDbType.TimestampTz, NotNull: true),
            new StageField("reinstatement_date", NpgsqlDbType.TimestampTz),
            new StageField("waiver_date", NpgsqlDbType.TimestampTz),
            new StageField("waiver_state", NpgsqlDbType.Varchar, 2),
            new StageField("listed_general", NpgsqlDbType.Varchar, 50),
            new StageField("listed_specialty", NpgsqlDbType.Varchar, 50),
        ]),
    ];

    public string? MatchTable => "leie_row";

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("oig-leie.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var npi = LeieNpi(row);
        if (npi is null)
        {
            row.Stats.Count("no_npi");
        }

        var type = row.Code(Type, 10)?.ToLowerInvariant();
        if (type is null)
        {
            throw new RowRejectedException("The exclusion type is empty.", npi);
        }

        var excluded = LeieDate(row, ExclusionDate) ?? throw new RowRejectedException("The exclusion date is empty.", npi);
        var waiverState = row.Code(WaiverState, 20)?.ToUpperInvariant();
        if (waiverState is { Length: not 2 } || waiverState?.All(char.IsAsciiLetter) == false)
        {
            throw new RowRejectedException($"Column '{WaiverState}' is not a two letter state code.", npi);
        }

        sink.Add("leie_row", npi, type, excluded, LeieDate(row, ReinstatementDate), LeieDate(row, WaiverDate), waiverState, row.Text(General, 50), row.Text(Specialty, 50));
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }

    /// <summary>The NPI, or null when the row has none (blank or <c>0000000000</c>). A present but malformed NPI rejects the row.</summary>
    private static string? LeieNpi(SourceRow row)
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

    /// <summary>LEIE dates are <c>yyyyMMdd</c>; blank and all-zero (<c>00000000</c>) both mean no date.</summary>
    private static DateTime? LeieDate(SourceRow row, string column)
    {
        var raw = row.Code(column, 20);
        return raw is null || raw.All(c => c == '0') ? null : row.Date(column, DateFormat);
    }
}
