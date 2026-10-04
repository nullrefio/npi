using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// CMS Order and Referring file: the providers eligible to order or refer for Medicare patients, with one Y/N column per category
/// (Part B, DME, home health, power mobility devices, hospice). Replaces <c>provider_order_referring</c> as a snapshot. A blank
/// category is stored as "not eligible for that category" and counted; the file lists only eligible providers, so a provider
/// without a row is "no data", never "not eligible". Names are never read. Header contract unverified against a real file.
/// </summary>
public sealed class CmsOrderReferringSource : ISnapshotImportSource
{
    public const string Npi = "NPI";
    public const string PartB = "PARTB";
    public const string Dme = "DME";
    public const string HomeHealth = "HHA";
    public const string PowerMobility = "PMD";
    public const string Hospice = "HOSPICE";

    public static readonly CmsOrderReferringSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CmsOrderReferring;

    public string Name => nameof(ImportFileKindConstants.CmsOrderReferring);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://data.cms.gov/provider-characteristics/medicare-provider-supplier-enrollment/order-and-referring";

    public SourceColumns Columns { get; } = new(
        [Npi, "LAST_NAME", "FIRST_NAME", PartB, Dme, HomeHealth, PowerMobility, Hospice],
        mapped: [Npi, PartB, Dme, HomeHealth, PowerMobility, Hospice],
        optional: ["LAST_NAME", "FIRST_NAME", PartB, Dme, HomeHealth, PowerMobility, Hospice],
        npiColumn: Npi,
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("order_referring_row",
        [
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("part_b", NpgsqlDbType.Boolean, NotNull: true),
            new StageField("dme", NpgsqlDbType.Boolean, NotNull: true),
            new StageField("home_health", NpgsqlDbType.Boolean, NotNull: true),
            new StageField("power_mobility", NpgsqlDbType.Boolean, NotNull: true),
            new StageField("hospice", NpgsqlDbType.Boolean, NotNull: true),
        ]),
    ];

    public string? MatchTable => "order_referring_row";

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-order-referring.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var npi = row.Npi();
        sink.Add("order_referring_row", npi, Flag(row, PartB), Flag(row, Dme), Flag(row, HomeHealth), Flag(row, PowerMobility), Flag(row, Hospice));
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }

    private static bool Flag(SourceRow row, string column)
    {
        var value = row.Bool(column);
        if (value is null)
        {
            row.Stats.Count("blank_flag");
        }

        return value ?? false;
    }
}
