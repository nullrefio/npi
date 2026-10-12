using System.Globalization;
using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// CMS Clinician Public Reporting: Overall MIPS Performance (<c>ec_score_file.csv</c> of the Provider Data Catalog, plan X8): one row per clinician and
/// reporting source, 520,011 rows for 461,358 NPIs in the PY 2024 file (a clinician can have up to 14 rows: individual plus several groups or APMs).
/// Needs <c>--DataYear</c> (the performance year; the file itself carries none). Replaces <c>provider_mips_score</c> as a snapshot. Only the NPI,
/// organization PAC ID, source and the five scores are mapped: names and the facility-based scoring columns cannot be read. An empty score is null,
/// a score outside 0 to 100 is dropped and counted. Header names verified against the real file (its header has spaces after the commas; the reader trims them).
/// </summary>
public sealed class CmsMipsClinicianSource : ISnapshotImportSource
{
    public const string Npi = "NPI";
    public const string OrgPacId = "Org_PAC_ID";
    public const string Source = "source";
    public const string Quality = "Quality_category_score";
    public const string PromotingInteroperability = "PI_category_score";
    public const string ImprovementActivities = "IA_category_score";
    public const string Cost = "Cost_category_score";
    public const string FinalScore = "final_MIPS_score";

    private static readonly string[] Mapped = [Npi, OrgPacId, Source, Quality, PromotingInteroperability, ImprovementActivities, Cost, FinalScore];

    public static readonly CmsMipsClinicianSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CmsMipsClinician;

    public string Name => nameof(ImportFileKindConstants.CmsMipsClinician);

    public char Delimiter => ',';

    public bool RequiresDataYear => true;

    public string? DefaultSourceUrl => "https://data.cms.gov/provider-data/dataset/a174-a962";

    public SourceColumns Columns { get; } = new(
        Mapped,
        mapped: Mapped,
        optional: [OrgPacId, Quality, PromotingInteroperability, ImprovementActivities, Cost],
        npiColumn: Npi,
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("mips_row",
        [
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("reporting_source", NpgsqlDbType.Varchar, 20, NotNull: true),
            new StageField("org_pac_id", NpgsqlDbType.Varchar, 10),
            new StageField("final_score", NpgsqlDbType.Double),
            new StageField("quality_score", NpgsqlDbType.Double),
            new StageField("pi_score", NpgsqlDbType.Double),
            new StageField("ia_score", NpgsqlDbType.Double),
            new StageField("cost_score", NpgsqlDbType.Double),
        ]),
    ];

    public string? MatchTable => "mips_row";

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-mips-clinician.sql");

    private static double? Score(SourceRow row, string column)
    {
        var text = row.Text(column, 20);
        if (text is null)
        {
            return null;
        }

        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value is >= 0 and <= 100)
        {
            return value;
        }

        row.Stats.Count("score_unreadable");
        return null;
    }

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var npi = row.Npi();
        var source = row.Text(Source, 20) ?? throw new RowRejectedException("The reporting source is empty.", npi);
        sink.Add(
            "mips_row",
            npi,
            source.ToLowerInvariant(),
            row.Digits(OrgPacId, 10),
            Score(row, FinalScore),
            Score(row, Quality),
            Score(row, PromotingInteroperability),
            Score(row, ImprovementActivities),
            Score(row, Cost));
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}
