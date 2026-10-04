using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// US Census ZCTA-to-county relationship file (2020 layout, pipe delimited): one row per ZCTA x county overlap. Reduced in the importer to one county
/// per ZCTA, the one holding the largest part of the ZCTA's land area (ties go to the lower FIPS), and replaces <c>zip_county</c> as a
/// snapshot. Used for <b>county only</b>: the geolocation gateway returns no county (plan E6.0). Rows with no ZCTA (counties without one) are
/// skipped and counted. Not keyed by NPI. Header contract written from the published 2020 layout and <b>unverified against a real file</b>.
/// </summary>
public sealed class CensusZctaCountySource : ISnapshotImportSource
{
    public const string Zcta = "GEOID_ZCTA5_20";
    public const string CountyFips = "GEOID_COUNTY_20";
    public const string CountyName = "NAMELSAD_COUNTY_20";
    public const string ZctaLand = "AREALAND_ZCTA5_20";
    public const string PartLand = "AREALAND_PART";

    private const string StateKey = "census-zcta-county";

    public static readonly CensusZctaCountySource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CensusZctaCounty;

    public string Name => nameof(ImportFileKindConstants.CensusZctaCounty);

    public char Delimiter => '|';

    public string? DefaultSourceUrl => "https://www.census.gov/geographies/reference-files/time-series/geo/relationship-files.html";

    public SourceColumns Columns { get; } = new(
        [Zcta, CountyFips, CountyName, ZctaLand, PartLand],
        mapped: [Zcta, CountyFips, CountyName, ZctaLand, PartLand],
        optional: [CountyName, ZctaLand],
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("zip_county_row",
        [
            new StageField("zip5", NpgsqlDbType.Varchar, 5, NotNull: true),
            new StageField("county_fips", NpgsqlDbType.Varchar, 5, NotNull: true),
            new StageField("county_name", NpgsqlDbType.Varchar, 100),
            new StageField("area_share", NpgsqlDbType.Double),
        ]),
    ];

    public string? MatchTable => null;

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("census-zcta-county.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var zip = row.Digits(Zcta, 5);
        if (zip is null)
        {
            row.Stats.Count("no_zcta");
            return;
        }

        if (zip.Length != 5)
        {
            throw new RowRejectedException($"'{zip}' is not a 5 digit ZCTA.");
        }

        var fips = row.Digits(CountyFips, 5);
        if (fips is null || fips.Length != 5)
        {
            throw new RowRejectedException($"'{fips}' is not a 5 digit county FIPS code (ZCTA {zip}).");
        }

        var part = row.Long(PartLand) ?? 0;
        var total = row.Long(ZctaLand);
        var name = row.Text(CountyName, 100);

        var best = row.Stats.State(StateKey, () => new Dictionary<string, Candidate>(StringComparer.Ordinal));
        var candidate = new Candidate(fips, name, part, total);
        if (!best.TryGetValue(zip, out var current) || part > current.Part || (part == current.Part && string.CompareOrdinal(fips, current.Fips) < 0))
        {
            best[zip] = candidate;
        }
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
        foreach (var (zip, c) in stats.State(StateKey, () => new Dictionary<string, Candidate>(StringComparer.Ordinal)).OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            double? share = c.Total is > 0 ? Math.Round(Math.Min(1.0, (double)c.Part / c.Total.Value), 4) : null;
            sink.Add("zip_county_row", zip, c.Fips, c.Name, share);
        }
    }

    private sealed record Candidate(string Fips, string? Name, long Part, long? Total);
}
