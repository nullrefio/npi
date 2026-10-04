using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// HRSA Health Professional Shortage Area detail data (plan E6.3), one row per HPSA component (a county of the HPSA). Not keyed by NPI
/// (<see cref="MatchTable"/> is null). The discipline is read from a file column, so one combined file or one file per discipline both work; the
/// merge replaces <c>shortage_area</c> only for the disciplines present in the staged rows (a deliberate narrowing of "full snapshot" so that a
/// per-discipline file does not wipe the others). Withdrawn designations and rows without a county are skipped and counted. Header contract
/// written from the published layout and <b>unverified against a real file</b>.
/// </summary>
public sealed class HrsaHpsaSource : ISnapshotImportSource
{
    public const string HpsaName = "HPSA Name";
    public const string HpsaId = "HPSA ID";
    public const string DesignationType = "Designation Type";
    public const string Discipline = "HPSA Discipline Class";
    public const string Score = "HPSA Score";
    public const string Status = "HPSA Status";
    public const string RuralStatus = "Rural Status";
    public const string CountyFips = "Common State County FIPS Code";

    private static readonly string[] Mapped = [HpsaName, HpsaId, DesignationType, Discipline, Score, Status, RuralStatus, CountyFips];

    public static readonly HrsaHpsaSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.HrsaHpsa;

    public string Name => nameof(ImportFileKindConstants.HrsaHpsa);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://data.hrsa.gov/data/download";

    public SourceColumns Columns { get; } = new(
        Mapped,
        mapped: Mapped,
        optional: [Score, RuralStatus],
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("shortage_area",
        [
            new StageField("hpsa_id", NpgsqlDbType.Varchar, 20, NotNull: true),
            new StageField("county_fips", NpgsqlDbType.Varchar, 5, NotNull: true),
            new StageField("discipline", NpgsqlDbType.Integer, NotNull: true),
            new StageField("designation_type", NpgsqlDbType.Integer, NotNull: true),
            new StageField("status", NpgsqlDbType.Integer, NotNull: true),
            new StageField("score", NpgsqlDbType.Integer),
            new StageField("is_rural", NpgsqlDbType.Boolean),
            new StageField("name", NpgsqlDbType.Varchar, 200, NotNull: true),
        ]),
    ];

    public string? MatchTable => null;

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("hrsa-hpsa.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var id = row.Code(HpsaId, 20)?.ToUpperInvariant() ?? throw new RowRejectedException("Row has no HPSA ID.");

        var status = (row.Text(Status, 60) ?? string.Empty).ToLowerInvariant();
        if (status.Contains("withdrawn", StringComparison.Ordinal) && !status.Contains("proposed", StringComparison.Ordinal))
        {
            row.Stats.Count("withdrawn");
            return;
        }

        var fips = row.Digits(CountyFips, 5);
        if (fips is null)
        {
            row.Stats.Count("no_county");
            return;
        }

        if (fips.Length != 5)
        {
            throw new RowRejectedException($"HPSA {id}: '{fips}' is not a 5 digit county FIPS code.");
        }

        var disciplineText = (row.Text(Discipline, 60) ?? string.Empty).ToLowerInvariant();
        var discipline = disciplineText switch
        {
            _ when disciplineText.Contains("primary", StringComparison.Ordinal) => HpsaDisciplineConstants.PrimaryCare,
            _ when disciplineText.Contains("mental", StringComparison.Ordinal) => HpsaDisciplineConstants.MentalHealth,
            _ when disciplineText.Contains("dental", StringComparison.Ordinal) => HpsaDisciplineConstants.Dental,
            _ => throw new RowRejectedException($"HPSA {id}: '{disciplineText}' is not a known discipline."),
        };

        var typeText = (row.Text(DesignationType, 100) ?? string.Empty).ToLowerInvariant();
        var type = typeText switch
        {
            _ when typeText.Contains("geographic", StringComparison.Ordinal) => HpsaDesignationTypeConstants.Geographic,
            _ when typeText.Contains("population", StringComparison.Ordinal) => HpsaDesignationTypeConstants.Population,
            _ => HpsaDesignationTypeConstants.Facility,
        };

        var ruralText = (row.Text(RuralStatus, 40) ?? string.Empty).ToLowerInvariant();
        bool? rural = ruralText switch
        {
            "rural" => true,
            "non-rural" or "non rural" or "not rural" => false,
            _ => null,
        };

        int? score = row.Count(Score) is { } s and >= 0 and <= 99 ? (int)s : null;
        var name = row.Text(HpsaName, 200) ?? $"HPSA {id}";

        sink.Add(
            "shortage_area",
            id,
            fips,
            (int)discipline,
            (int)type,
            (int)(status.Contains("proposed", StringComparison.Ordinal) ? HpsaStatusConstants.ProposedForWithdrawal : HpsaStatusConstants.Designated),
            score,
            rural,
            name);
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}
