using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// The Census / OMB CBSA delineation file, "List 1" (plan W7.1): one row per county of each metropolitan and micropolitan area. Census publishes it
/// as a spreadsheet with two title lines above the header; save it as CSV and delete those two lines before importing (the importer reads CSV only).
/// Header verified against the July 2023 file. Replaces <c>county_cbsa</c> as one snapshot. Metropolitan division and combined statistical area columns are
/// not read: the BLS wage areas are CBSAs. A county listed twice (it cannot be) keeps the central listing. Not keyed by NPI.
/// </summary>
public sealed class CensusCbsaDelineationSource : ISnapshotImportSource
{
    public const string CbsaCode = "CBSA Code";
    public const string CbsaTitle = "CBSA Title";
    public const string AreaType = "Metropolitan/Micropolitan Statistical Area";
    public const string StateFips = "FIPS State Code";
    public const string CountyFips = "FIPS County Code";
    public const string Central = "Central/Outlying County";

    private static readonly string[] AllColumns =
    [
        CbsaCode, "Metropolitan Division Code", "CSA Code", CbsaTitle, AreaType, "Metropolitan Division Title", "CSA Title",
        "County/County Equivalent", "State Name", StateFips, CountyFips, Central,
    ];

    public static readonly CensusCbsaDelineationSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CensusCbsaDelineation;

    public string Name => nameof(ImportFileKindConstants.CensusCbsaDelineation);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://www.census.gov/geographies/reference-files/time-series/demo/metro-micro/delineation-files.html";

    public SourceColumns Columns { get; } = new(
        AllColumns,
        mapped: [CbsaCode, CbsaTitle, AreaType, StateFips, CountyFips, Central],
        optional: AllColumns.Where(x => x is not (CbsaCode or CbsaTitle or AreaType or StateFips or CountyFips)).ToArray(),
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("county_cbsa_row",
        [
            new StageField("county_fips", NpgsqlDbType.Varchar, 5, NotNull: true),
            new StageField("cbsa_code", NpgsqlDbType.Varchar, 5, NotNull: true),
            new StageField("cbsa_title", NpgsqlDbType.Varchar, 200, NotNull: true),
            new StageField("metro_type", NpgsqlDbType.Integer, NotNull: true),
            new StageField("is_central", NpgsqlDbType.Boolean, NotNull: true),
        ]),
    ];

    public string? MatchTable => null;

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("census-cbsa-delineation.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var state = row.Digits(StateFips, 2);
        var county = row.Digits(CountyFips, 3);
        if (state is null || county is null)
        {
            row.Stats.Count("no_county");
            return;
        }

        var fips = state.PadLeft(2, '0') + county.PadLeft(3, '0');
        var cbsa = row.Digits(CbsaCode, 5);
        if (cbsa is null || cbsa.Length != 5)
        {
            throw new RowRejectedException($"'{cbsa}' is not a five digit CBSA code (county {fips}).");
        }

        var title = row.Text(CbsaTitle, 200) ?? throw new RowRejectedException($"CBSA {cbsa} has no title.");
        var kind = row.Text(AreaType, 60)?.ToLowerInvariant() ?? string.Empty;
        var metro = kind.StartsWith("metropolitan", StringComparison.Ordinal)
            ? CbsaMetroTypeConstants.Metro
            : kind.StartsWith("micropolitan", StringComparison.Ordinal)
                ? CbsaMetroTypeConstants.Micro
                : throw new RowRejectedException($"'{kind}' is not a metropolitan or micropolitan statistical area.");

        var central = string.Equals(row.Text(Central, 20), "Central", StringComparison.OrdinalIgnoreCase);
        sink.Add("county_cbsa_row", fips, cbsa, title, (int)metro, central);
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}
