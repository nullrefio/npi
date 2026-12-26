using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// CMS Medicare Part D Prescribers: by Provider (latest data year only). Replaces <c>provider_part_d_summary</c> as a snapshot. Needs
/// <c>--DataYear</c>. A count CMS suppressed (empty) is null. Only the claim and beneficiary totals are mapped: opioid and per-drug columns
/// cannot be read (plan E5.1 keeps them out of the first release). Header contract unverified against a real file.
/// </summary>
public sealed class CmsPartDByProviderSource : ISnapshotImportSource
{
    public const string Npi = "PRSCRBR_NPI";
    public const string Claims = "Tot_Clms";
    public const string Beneficiaries = "Tot_Benes";

    public static readonly CmsPartDByProviderSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CmsPartDByProvider;

    public string Name => nameof(ImportFileKindConstants.CmsPartDByProvider);

    public char Delimiter => ',';

    public bool RequiresDataYear => true;

    public string? DefaultSourceUrl => "https://data.cms.gov/provider-summary-by-type-of-service/medicare-part-d-prescribers/medicare-part-d-prescribers-by-provider";

    public SourceColumns Columns { get; } = new(
        [Npi, Claims, Beneficiaries],
        mapped: [Npi, Claims, Beneficiaries],
        optional: [Claims, Beneficiaries],
        npiColumn: Npi,
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("part_d_row",
        [
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("claims", NpgsqlDbType.Integer),
            new StageField("beneficiaries", NpgsqlDbType.Integer),
        ]),
    ];

    public string? MatchTable => "part_d_row";

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-part-d-by-provider.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var npi = row.Npi();
        var claims = row.Count(Claims);
        var benes = row.Count(Beneficiaries);
        if (benes is null)
        {
            row.Stats.Count("beneficiaries_suppressed");
        }

        sink.Add("part_d_row", npi, claims is null ? null : (int)Math.Min(claims.Value, int.MaxValue), benes is null ? null : (int)Math.Min(benes.Value, int.MaxValue));
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}
