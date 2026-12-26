using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// CMS Medicare Physician &amp; Other Practitioners: by Provider (latest data year only, plan E-D4). Replaces <c>provider_practice_summary</c> as a
/// snapshot. The file does not state its year, so the run needs <c>--DataYear</c>. A count CMS suppressed (empty) is null. Names, addresses
/// and every other column are never mapped. Header contract unverified against a real file.
/// </summary>
public sealed class CmsUtilizationByProviderSource : ISnapshotImportSource
{
    public const string Npi = "Rndrng_NPI";
    public const string Beneficiaries = "Tot_Benes";
    public const string Services = "Tot_Srvcs";
    public const string Payment = "Tot_Mdcr_Pymt_Amt";

    public static readonly CmsUtilizationByProviderSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CmsUtilizationByProvider;

    public string Name => nameof(ImportFileKindConstants.CmsUtilizationByProvider);

    public char Delimiter => ',';

    public bool RequiresDataYear => true;

    public string? DefaultSourceUrl => "https://data.cms.gov/provider-summary-by-type-of-service/medicare-physician-other-practitioners/medicare-physician-other-practitioners-by-provider";

    public SourceColumns Columns { get; } = new(
        [Npi, Beneficiaries, Services, Payment],
        mapped: [Npi, Beneficiaries, Services, Payment],
        optional: [Beneficiaries, Services, Payment],
        npiColumn: Npi,
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("summary_row",
        [
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("beneficiaries", NpgsqlDbType.Integer),
            new StageField("services", NpgsqlDbType.Bigint),
            new StageField("payment_dollars", NpgsqlDbType.Bigint),
        ]),
    ];

    public string? MatchTable => "summary_row";

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-utilization-by-provider.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var npi = row.Npi();
        var benes = row.Count(Beneficiaries);
        var services = row.Count(Services);
        var payment = row.Dollars(Payment);
        if (benes is null)
        {
            row.Stats.Count("beneficiaries_suppressed");
        }

        sink.Add("summary_row", npi, benes is null ? null : (int)Math.Min(benes.Value, int.MaxValue), services, payment);
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}
