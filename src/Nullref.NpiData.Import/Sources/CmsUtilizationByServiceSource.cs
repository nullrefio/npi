using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// CMS Medicare Physician &amp; Other Practitioners: by Provider and Service (latest data year only). About 9.8 million rows (one per NPI x HCPCS
/// code x place of service) are <b>reduced in the importer</b> to each NPI's ten most frequent codes before staging: rows of one NPI are
/// buffered, the services of one code are added across places of service, and the top ten are written when the NPI changes (the file is
/// sorted by NPI; if it is not, an NPI may be staged more than once, and the merge adds those up again, so the result is the same). The
/// stage table therefore holds about 11 million small rows at most, not 9.8 million descriptions of every code. Beneficiaries are
/// null for a code that appears at more than one place of service (the counts cannot be added). Needs <c>--DataYear</c>. Header
/// contract unverified against a real file.
/// </summary>
public sealed class CmsUtilizationByServiceSource : ISnapshotImportSource
{
    public const string Npi = "Rndrng_NPI";
    public const string Code = "HCPCS_Cd";
    public const string Description = "HCPCS_Desc";
    public const string Beneficiaries = "Tot_Benes";
    public const string Services = "Tot_Srvcs";
    public const int TopCount = 10;

    private const string StateKey = "cms-utilization-by-service";

    public static readonly CmsUtilizationByServiceSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CmsUtilizationByService;

    public string Name => nameof(ImportFileKindConstants.CmsUtilizationByService);

    public char Delimiter => ',';

    public bool RequiresDataYear => true;

    public string? DefaultSourceUrl => "https://data.cms.gov/provider-summary-by-type-of-service/medicare-physician-other-practitioners/medicare-physician-other-practitioners-by-provider-and-service";

    public SourceColumns Columns { get; } = new(
        [Npi, Code, Description, "Place_Of_Srvc", Beneficiaries, Services],
        mapped: [Npi, Code, Description, Beneficiaries, Services],
        optional: [Description, "Place_Of_Srvc", Beneficiaries],
        npiColumn: Npi,
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("service_row",
        [
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("hcpcs_code", NpgsqlDbType.Varchar, 5, NotNull: true),
            new StageField("description", NpgsqlDbType.Varchar, 300),
            new StageField("services", NpgsqlDbType.Bigint, NotNull: true),
            new StageField("beneficiaries", NpgsqlDbType.Integer),
        ]),
    ];

    public string? MatchTable => "service_row";

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-utilization-by-service.sql");

    /// <summary>Counts NPIs with more than ten staged rows: not an error, but it means the file is not sorted by NPI (the merge copes).</summary>
    public IReadOnlyDictionary<string, string> CounterQueries { get; } = new Dictionary<string, string>
    {
        ["service_codes_staged_more_than_once"] = "SELECT count(*) FROM (SELECT npi FROM stage.service_row GROUP BY npi, hcpcs_code HAVING count(*) > 1) x",
    };

    public void MapRow(SourceRow row, IStageSink sink)
    {
        // Everything that can reject the row comes first: rows added to the sink below belong to the previous NPI, and a rejected row must not lose them.
        var npi = row.Npi();
        var code = row.Code(Code, 20)?.ToUpperInvariant();
        if (code is null || code.Length != 5 || !code.All(char.IsAsciiLetterOrDigit))
        {
            throw new RowRejectedException($"'{(code is { Length: <= 12 } ? code : "(empty or too long)")}' is not a 5 character HCPCS code.", npi);
        }

        var description = row.Text(Description, 300);
        var benes = row.Count(Beneficiaries);
        var services = row.Count(Services);
        if (services is null)
        {
            row.Stats.Count("services_missing");
            return;
        }

        var buffer = row.Stats.State(StateKey, () => new Buffer());
        if (buffer.Npi is not null && buffer.Npi != npi)
        {
            buffer.Flush(sink);
        }

        buffer.Npi = npi;
        if (buffer.Codes.TryGetValue(code, out var entry))
        {
            entry.Services += services.Value;
            entry.Beneficiaries = null;
            entry.Description ??= description;
            row.Stats.Count("code_at_several_places");
        }
        else
        {
            buffer.Codes[code] = new Entry { Description = description, Services = services.Value, Beneficiaries = benes is null ? null : (int)Math.Min(benes.Value, int.MaxValue) };
        }
    }

    public void Complete(IStageSink sink, SourceStats stats) => stats.State(StateKey, () => new Buffer()).Flush(sink);

    private sealed class Entry
    {
        public string? Description { get; set; }

        public long Services { get; set; }

        public int? Beneficiaries { get; set; }
    }

    private sealed class Buffer
    {
        public string? Npi { get; set; }

        public Dictionary<string, Entry> Codes { get; } = new(StringComparer.Ordinal);

        public void Flush(IStageSink sink)
        {
            if (Npi is not null)
            {
                foreach (var (code, entry) in Codes.OrderByDescending(x => x.Value.Services).ThenBy(x => x.Key, StringComparer.Ordinal).Take(TopCount))
                {
                    sink.Add("service_row", Npi, code, entry.Description, entry.Services, entry.Beneficiaries);
                }
            }

            Npi = null;
            Codes.Clear();
        }
    }
}
