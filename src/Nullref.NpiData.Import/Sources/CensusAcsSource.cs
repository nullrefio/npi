using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// US Census American Community Survey 5-year <b>data profile</b> (tables DP02, DP03, DP05) for counties and ZCTAs (plan W7.1). The file is one CSV
/// the <c>fetch-acs</c> command writes from the Census API (which needs a key): <c>geo_type</c> (<c>county</c> or <c>zcta</c>), <c>geo_code</c>
/// (five digit county FIPS or ZCTA), <c>name</c>, and the seven estimate columns below (their Census variable names). The data year is the run's
/// <c>--DataYear</c> (the last year of the 5-year period). A value Census cannot estimate is a negative code (-666666666, -999999999, ...); every
/// negative value is stored as null. The margins of error are not kept. Replaces <c>area_demographics</c> as one snapshot. Not keyed by NPI. The variable
/// names were verified against the 2023 data profile variable list; the file itself has not been loaded from the live API (no key).
/// </summary>
public sealed class CensusAcsSource : ISnapshotImportSource
{
    public const string GeoType = "geo_type";
    public const string GeoCode = "geo_code";
    public const string NameColumn = "name";

    /// <summary>Total population.</summary>
    public const string Population = "DP05_0001E";

    /// <summary>Median age (years).</summary>
    public const string MedianAge = "DP05_0018E";

    /// <summary>Percent 65 years and over.</summary>
    public const string Percent65Plus = "DP05_0024PE";

    /// <summary>Median household income (dollars).</summary>
    public const string MedianIncome = "DP03_0062E";

    /// <summary>Percent with no health insurance coverage (civilian noninstitutionalized population).</summary>
    public const string PercentUninsured = "DP03_0099PE";

    /// <summary>Percent with a disability (civilian noninstitutionalized population).</summary>
    public const string PercentDisability = "DP02_0072PE";

    /// <summary>Percent speaking a language other than English at home (population 5 years and over).</summary>
    public const string PercentNonEnglish = "DP02_0114PE";

    /// <summary>The Census API variables the fetch command asks for, in file order.</summary>
    public static readonly string[] Variables = [Population, MedianAge, Percent65Plus, MedianIncome, PercentUninsured, PercentDisability, PercentNonEnglish];

    private static readonly string[] AllColumns = [GeoType, GeoCode, NameColumn, .. Variables];

    public static readonly CensusAcsSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CensusAcs;

    public string Name => nameof(ImportFileKindConstants.CensusAcs);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://www.census.gov/data/developers/data-sets/acs-5year.html";

    public bool RequiresDataYear => true;

    public SourceColumns Columns { get; } = new(AllColumns, mapped: AllColumns, optional: [NameColumn], allowUnknown: false);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("area_demographics_row",
        [
            new StageField("geography_type", NpgsqlDbType.Integer, NotNull: true),
            new StageField("geography_code", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("area_name", NpgsqlDbType.Varchar, 200),
            new StageField("population", NpgsqlDbType.Integer),
            new StageField("median_age", NpgsqlDbType.Numeric),
            new StageField("percent65plus", NpgsqlDbType.Numeric),
            new StageField("median_household_income", NpgsqlDbType.Integer),
            new StageField("percent_uninsured", NpgsqlDbType.Numeric),
            new StageField("percent_with_disability", NpgsqlDbType.Numeric),
            new StageField("percent_non_english_at_home", NpgsqlDbType.Numeric),
        ]),
    ];

    public string? MatchTable => null;

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("census-acs.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var type = row.Code(GeoType, 10)?.ToLowerInvariant();
        var geography = type switch
        {
            "county" => AreaGeographyConstants.County,
            "zcta" => AreaGeographyConstants.Zcta,
            _ => throw new RowRejectedException($"Geography type '{type}' is not 'county' or 'zcta'."),
        };

        var code = row.Digits(GeoCode, 10);
        if (code is null || code.Length != 5)
        {
            throw new RowRejectedException($"'{code}' is not a five digit {type} code.");
        }

        var unavailable = 0;
        decimal? Value(string column)
        {
            var value = row.Decimal(column);
            if (value is < 0)
            {
                unavailable++;
                return null;
            }

            return value;
        }

        var population = Value(Population);
        var age = Value(MedianAge);
        var over65 = Value(Percent65Plus);
        var income = Value(MedianIncome);
        var uninsured = Value(PercentUninsured);
        var disability = Value(PercentDisability);
        var language = Value(PercentNonEnglish);
        if (unavailable > 0)
        {
            row.Stats.Count("unavailable_values", unavailable);
        }

        if (population is null && age is null && over65 is null && income is null && uninsured is null && disability is null && language is null)
        {
            row.Stats.Count("no_figures");
            return;
        }

        sink.Add(
            "area_demographics_row",
            (int)geography,
            code,
            row.Text(NameColumn, 200),
            ToInt(population),
            age,
            over65,
            ToInt(income),
            uninsured,
            disability,
            language);
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }

    private static int? ToInt(decimal? value) => value is null ? null : (int)Math.Round(value.Value, MidpointRounding.AwayFromZero);
}
