using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// BLS Occupational Employment and Wage Statistics (OEWS), the May estimates by metropolitan and nonmetropolitan area (plan W7.3), from the BLS
/// "all data" or area file saved as CSV. Kept: metropolitan (area type 4) and nonmetropolitan (area type 6) areas, detailed occupations in SOC
/// major groups 29 and 31 only, cross-industry rows only. A figure BLS suppresses (<c>*</c>, <c>**</c>, <c>~</c>) or caps (<c>#</c>) is null. These are
/// market wages for an occupation in a place and are never shown as a provider's pay. The data year is the run's <c>--DataYear</c>. Replaces
/// <c>occupation_wage</c> as one snapshot. Not keyed by NPI. <b>The header was written from the published layout and not verified against a real
/// file</b>: bls.gov refuses downloads from the build VM (HTTP 403), so profile the real file first.
/// </summary>
public sealed class BlsOewsSource : ISnapshotImportSource
{
    public const string Area = "AREA";
    public const string AreaTitle = "AREA_TITLE";
    public const string AreaType = "AREA_TYPE";
    public const string IndustryGroup = "I_GROUP";
    public const string OccCode = "OCC_CODE";
    public const string OccTitle = "OCC_TITLE";
    public const string OccGroup = "O_GROUP";
    public const string TotalEmployment = "TOT_EMP";
    public const string HourlyMedian = "H_MEDIAN";
    public const string AnnualP10 = "A_PCT10";
    public const string AnnualP25 = "A_PCT25";
    public const string AnnualMedian = "A_MEDIAN";
    public const string AnnualP75 = "A_PCT75";
    public const string AnnualP90 = "A_PCT90";

    private static readonly string[] Mapped =
    [
        Area, AreaTitle, AreaType, IndustryGroup, OccCode, OccTitle, OccGroup, TotalEmployment, HourlyMedian, AnnualP10, AnnualP25, AnnualMedian, AnnualP75, AnnualP90,
    ];

    public static readonly BlsOewsSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.BlsOews;

    public string Name => nameof(ImportFileKindConstants.BlsOews);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://www.bls.gov/oes/tables.htm";

    public bool RequiresDataYear => true;

    public SourceColumns Columns { get; } = new(
        Mapped,
        mapped: Mapped,
        optional: [IndustryGroup],
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("occupation_wage_row",
        [
            new StageField("area_code", NpgsqlDbType.Varchar, 7, NotNull: true),
            new StageField("area_name", NpgsqlDbType.Varchar, 200),
            new StageField("soc_code", NpgsqlDbType.Varchar, 7, NotNull: true),
            new StageField("occupation_title", NpgsqlDbType.Varchar, 200),
            new StageField("employment", NpgsqlDbType.Integer),
            new StageField("hourly_median", NpgsqlDbType.Numeric),
            new StageField("annual_p10", NpgsqlDbType.Numeric),
            new StageField("annual_p25", NpgsqlDbType.Numeric),
            new StageField("annual_median", NpgsqlDbType.Numeric),
            new StageField("annual_p75", NpgsqlDbType.Numeric),
            new StageField("annual_p90", NpgsqlDbType.Numeric),
        ]),
    ];

    public string? MatchTable => null;

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("bls-oews.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var areaType = row.Code(AreaType, 4);
        if (areaType is not ("4" or "6"))
        {
            row.Stats.Count("not_metro_or_nonmetro_area");
            return;
        }

        var industry = row.Code(IndustryGroup, 30);
        if (industry is not null && !string.Equals(industry, "cross-industry", StringComparison.OrdinalIgnoreCase))
        {
            row.Stats.Count("not_cross_industry");
            return;
        }

        var soc = row.Code(OccCode, 7);
        if (soc is null || soc.Length != 7 || soc[2] != '-')
        {
            row.Stats.Count("no_soc_code");
            return;
        }

        if (!soc.StartsWith("29-", StringComparison.Ordinal) && !soc.StartsWith("31-", StringComparison.Ordinal))
        {
            row.Stats.Count("not_health_occupation");
            return;
        }

        if (!string.Equals(row.Code(OccGroup, 20), "detailed", StringComparison.OrdinalIgnoreCase))
        {
            row.Stats.Count("not_detailed_occupation");
            return;
        }

        var area = row.Code(Area, 7) ?? throw new RowRejectedException("The row has no area code.");

        sink.Add(
            "occupation_wage_row",
            area,
            row.Text(AreaTitle, 200),
            soc,
            row.Text(OccTitle, 200),
            Employment(row),
            Money(row, HourlyMedian),
            Money(row, AnnualP10),
            Money(row, AnnualP25),
            Money(row, AnnualMedian),
            Money(row, AnnualP75),
            Money(row, AnnualP90));
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }

    /// <summary>BLS writes <c>*</c>, <c>**</c>, <c>~</c> and <c>#</c> for a suppressed, unavailable or capped figure; those are null.</summary>
    private static bool IsSymbol(string? value) => value is "*" or "**" or "~" or "#";

    private static decimal? Money(SourceRow row, string column) => IsSymbol(row.Code(column, 20)) ? null : row.Decimal(column);

    private static int? Employment(SourceRow row)
    {
        if (IsSymbol(row.Code(TotalEmployment, 20)))
        {
            return null;
        }

        var value = row.Long(TotalEmployment);
        return value is null ? null : checked((int)value.Value);
    }
}
