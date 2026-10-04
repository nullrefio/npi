using System.Globalization;
using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// CMS Open Payments (plan E7), one source per file type: general, research and ownership. All three have <see cref="ImportFileKindConstants.CmsOpenPayments"/>
/// as their kind and fill <c>provider_industry_payment</c>, each replacing only the rows of its own category. The file is streamed and reduced
/// to one total per NPI and program year in memory (sum of the cents, rounded once at the end); <b>no individual payment, payer or product is ever
/// staged or stored</b> (only the amount, the NPI, the program year and, for general payments, the nature of payment are mapped). Rows with no NPI
/// (teaching hospitals, non-physician recipients) are skipped and counted. When a file holds several program years only the latest is kept. Needs
/// <c>--DataYear</c>, used when the file has no program year column. Header contracts written from the published layouts and <b>unverified against
/// real files</b> (the research and ownership NPI column names are the least certain).
/// </summary>
public abstract class CmsOpenPaymentsSource : ISnapshotImportSource
{
    public const string ProgramYear = "Program_Year";

    private const string StateKey = "open-payments";

    private readonly string _npiColumn;
    private readonly string _amountColumn;
    private readonly string? _natureColumn;

    protected CmsOpenPaymentsSource(string name, IndustryPaymentCategoryConstants category, string npiColumn, string amountColumn, string? natureColumn, string[] npiAliases, string url)
    {
        Name = name;
        Category = category;
        _npiColumn = npiColumn;
        _amountColumn = amountColumn;
        _natureColumn = natureColumn;
        DefaultSourceUrl = url;

        string[] mapped = natureColumn is null ? [npiColumn, amountColumn, ProgramYear] : [npiColumn, amountColumn, natureColumn, ProgramYear];
        Columns = new SourceColumns(
            mapped,
            mapped: mapped,
            optional: natureColumn is null ? [ProgramYear] : [natureColumn, ProgramYear],
            aliases: npiAliases.ToDictionary(x => x, _ => npiColumn),
            npiColumn: npiColumn,
            allowUnknown: true);
    }

    public IndustryPaymentCategoryConstants Category { get; }

    public ImportFileKindConstants Kind => ImportFileKindConstants.CmsOpenPayments;

    public string Name { get; }

    public char Delimiter => ',';

    public bool RequiresDataYear => true;

    public string? DefaultSourceUrl { get; }

    public SourceColumns Columns { get; }

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("payment_row",
        [
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("category", NpgsqlDbType.Integer, NotNull: true),
            new StageField("program_year", NpgsqlDbType.Integer, NotNull: true),
            new StageField("total_dollars", NpgsqlDbType.Bigint, NotNull: true),
            new StageField("payment_count", NpgsqlDbType.Integer, NotNull: true),
            new StageField("top_nature", NpgsqlDbType.Varchar, 100),
        ]),
    ];

    public string? MatchTable => "payment_row";

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-open-payments.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var npi = Normalizer.Clean(row.Raw(_npiColumn));
        if (npi is not { Length: 10 } || !npi.All(char.IsAsciiDigit))
        {
            row.Stats.Count("no_npi");
            return;
        }

        var amountText = Normalizer.Clean(row.Raw(_amountColumn));
        if (amountText is null || !decimal.TryParse(amountText.TrimStart('$'), NumberStyles.Number, CultureInfo.InvariantCulture, out var amount))
        {
            throw new RowRejectedException($"Column '{_amountColumn}': not an amount.", npi);
        }

        var year = row.Int(ProgramYear) ?? 0;
        var nature = _natureColumn is null ? null : row.Text(_natureColumn, 100);

        var totals = row.Stats.State(StateKey, () => new Dictionary<(string Npi, int Year), Total>());
        if (!totals.TryGetValue((npi, year), out var total))
        {
            total = new Total();
            totals[(npi, year)] = total;
        }

        total.Amount += amount;
        total.Count++;
        if (nature is not null)
        {
            total.ByNature[nature] = total.ByNature.GetValueOrDefault(nature) + amount;
        }
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
        var totals = stats.State(StateKey, () => new Dictionary<(string Npi, int Year), Total>());
        var latest = totals.Count == 0 ? 0 : totals.Keys.Max(x => x.Year);
        foreach (var ((npi, year), total) in totals.OrderBy(x => x.Key.Npi, StringComparer.Ordinal))
        {
            if (year != latest)
            {
                stats.Count("other_program_year");
                continue;
            }

            var top = total.ByNature.Count == 0 ? null : total.ByNature.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).First().Key;
            sink.Add("payment_row", npi, (int)Category, year, (long)Math.Round(total.Amount, MidpointRounding.AwayFromZero), (int)Math.Min(total.Count, int.MaxValue), top);
        }
    }

    private sealed class Total
    {
        public decimal Amount { get; set; }

        public long Count { get; set; }

        public Dictionary<string, decimal> ByNature { get; } = new(StringComparer.Ordinal);
    }
}

/// <summary>Open Payments general payments (the largest file: consulting, meals, travel and similar).</summary>
public sealed class CmsOpenPaymentsGeneralSource() : CmsOpenPaymentsSource(
    "CmsOpenPaymentsGeneral",
    IndustryPaymentCategoryConstants.General,
    "Covered_Recipient_NPI",
    "Total_Amount_of_Payment_USDollars",
    "Nature_of_Payment_or_Transfer_of_Value",
    [],
    "https://openpaymentsdata.cms.gov/")
{
    public static readonly CmsOpenPaymentsGeneralSource Instance = new();
}

/// <summary>Open Payments research payments (first principal investigator only: a payment with several investigators counts for the first).</summary>
public sealed class CmsOpenPaymentsResearchSource() : CmsOpenPaymentsSource(
    "CmsOpenPaymentsResearch",
    IndustryPaymentCategoryConstants.Research,
    "Covered_Recipient_NPI_1",
    "Total_Amount_of_Payment_USDollars",
    null,
    ["Principal_Investigator_1_NPI"],
    "https://openpaymentsdata.cms.gov/")
{
    public static readonly CmsOpenPaymentsResearchSource Instance = new();
}

/// <summary>Open Payments ownership and investment interests.</summary>
public sealed class CmsOpenPaymentsOwnershipSource() : CmsOpenPaymentsSource(
    "CmsOpenPaymentsOwnership",
    IndustryPaymentCategoryConstants.Ownership,
    "Physician_NPI",
    "Total_Amount_Invested_USDollars",
    null,
    [],
    "https://openpaymentsdata.cms.gov/")
{
    public static readonly CmsOpenPaymentsOwnershipSource Instance = new();
}
