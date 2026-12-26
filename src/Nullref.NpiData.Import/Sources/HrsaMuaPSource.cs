using System.Globalization;
using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// HRSA Medically Underserved Areas and Populations (plan X7.1), the <c>MUA_DET.csv</c> download: one file row per designation component (a census
/// tract, a county subdivision or a whole county), 20,133 rows for about 4,900 designations on the profile of 2026-10-06. Not keyed by NPI
/// (<see cref="MatchTable"/> is null). Reduced by the merge to one row per MUA/P and county; where a county has components of several levels the
/// broadest wins (county, then minor civil division, then census tract). Withdrawn designations and rows without a county are skipped and counted.
/// The county is <c>Common State County FIPS Code</c> (identical to the county-component column in the profiled file). Header names verified against the real file.
/// </summary>
public sealed class HrsaMuaPSource : ISnapshotImportSource
{
    public const string MuaId = "MUA/P ID";
    public const string Name_ = "MUA/P Service Area Name";
    public const string DesignationTypeCode = "Designation Type Code";
    public const string Status = "MUA/P Status Description";
    public const string ImuScore = "IMU Score";
    public const string ComponentType = "Medically Underserved Area/Population (MUA/P) Component Geographic Type Description";
    public const string RuralStatus = "Rural Status Description";
    public const string CountyFips = "Common State County FIPS Code";

    private static readonly string[] Mapped = [MuaId, Name_, DesignationTypeCode, Status, ImuScore, ComponentType, RuralStatus, CountyFips];

    public static readonly HrsaMuaPSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.HrsaMuaP;

    public string Name => nameof(ImportFileKindConstants.HrsaMuaP);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://data.hrsa.gov/DataDownload/DD_Files/MUA_DET.csv";

    public SourceColumns Columns { get; } = new(
        Mapped,
        mapped: Mapped,
        optional: [ImuScore, RuralStatus],
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("underserved_area",
        [
            new StageField("mua_id", NpgsqlDbType.Varchar, 20, NotNull: true),
            new StageField("county_fips", NpgsqlDbType.Varchar, 5, NotNull: true),
            new StageField("designation_type", NpgsqlDbType.Integer, NotNull: true),
            new StageField("status", NpgsqlDbType.Varchar, 30, NotNull: true),
            new StageField("score", NpgsqlDbType.Double),
            new StageField("is_rural", NpgsqlDbType.Boolean),
            new StageField("geography_level", NpgsqlDbType.Varchar, 30, NotNull: true),
            new StageField("name", NpgsqlDbType.Varchar, 200, NotNull: true),
        ]),
    ];

    public string? MatchTable => null;

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("hrsa-mua-p.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var id = row.Code(MuaId, 20)?.ToUpperInvariant() ?? throw new RowRejectedException("Row has no MUA/P ID.");

        var statusText = row.Text(Status, 60) ?? string.Empty;
        var statusLower = statusText.ToLowerInvariant();
        if (statusLower.Contains("withdrawn", StringComparison.Ordinal) && !statusLower.Contains("proposed", StringComparison.Ordinal))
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
            throw new RowRejectedException($"MUA/P {id}: '{fips}' is not a 5 digit county FIPS code.");
        }

        var typeCode = (row.Code(DesignationTypeCode, 20) ?? string.Empty).ToUpperInvariant();
        var type = typeCode switch
        {
            "MUA" => MuaDesignationConstants.Mua,
            "MUP" => MuaDesignationConstants.Mup,
            "MUA-GE" => MuaDesignationConstants.GovernorsMua,
            "MUP-GE" => MuaDesignationConstants.GovernorsMup,
            _ => throw new RowRejectedException($"MUA/P {id}: '{typeCode}' is not a known designation type."),
        };

        var componentText = (row.Text(ComponentType, 100) ?? string.Empty).ToLowerInvariant();
        var level = componentText switch
        {
            _ when componentText.Contains("tract", StringComparison.Ordinal) => "census tract",
            _ when componentText.Contains("subdivision", StringComparison.Ordinal) => "minor civil division",
            _ when componentText.Contains("county", StringComparison.Ordinal) => "county",
            _ => "unknown",
        };

        var ruralText = (row.Text(RuralStatus, 40) ?? string.Empty).ToLowerInvariant();
        bool? rural = ruralText switch
        {
            "rural" => true,
            "non-rural" or "non rural" => false,
            _ => null,
        };

        double? score = null;
        var scoreText = row.Text(ImuScore, 20);
        if (scoreText is not null)
        {
            if (double.TryParse(scoreText, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) && parsed is >= 0 and <= 100)
            {
                score = parsed;
            }
            else
            {
                row.Stats.Count("score_unreadable");
            }
        }

        sink.Add(
            "underserved_area",
            id,
            fips,
            (int)type,
            statusLower.Contains("proposed", StringComparison.Ordinal) ? "Proposed for withdrawal" : "Designated",
            score,
            rural,
            level,
            row.Text(Name_, 200) ?? $"MUA/P {id}");
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}
