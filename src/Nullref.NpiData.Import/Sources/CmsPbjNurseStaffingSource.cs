using System.Text.RegularExpressions;
using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// The CMS Payroll Based Journal (PBJ) daily nurse staffing file (plan executive phase 1, G6): one row per nursing home and day, about 1.3 million rows a quarter. <b>Daily rows
/// are never stored.</b> The mapper adds each day to a per-CCN, per-quarter total held in <see cref="SourceStats.State{T}"/> and <see cref="Complete"/> writes one stage row per
/// CCN and quarter: days reported, mean MDS census and employee and contract hours for registered nurses (RN, RN director of nursing, RN administrator), licensed practical nurses
/// (LPN, LPN administrator) and aides (certified nurse aides, nurse aide trainees, medication aides). The merge replaces the quarters in the file and keeps the latest four. Self-reported
/// to CMS. Profile: <c>docs/profile-cms-pbj.md</c>.
/// </summary>
public sealed class CmsPbjNurseStaffingSource : ISnapshotImportSource
{
    public const string ProviderNumber = "PROVNUM";
    public const string CalendarQuarter = "CY_Qtr";
    public const string WorkDate = "WorkDate";
    public const string Census = "MDScensus";

    private const string StateKey = "cms-pbj-nurse-staffing";

    private static readonly Regex QuarterPattern = new(@"^\d{4}Q[1-4]$", RegexOptions.Compiled);

    private static readonly string[] RnColumns = ["Hrs_RNDON", "Hrs_RNadmin", "Hrs_RN"];
    private static readonly string[] LpnColumns = ["Hrs_LPNadmin", "Hrs_LPN"];
    private static readonly string[] AideColumns = ["Hrs_CNA", "Hrs_NAtrn", "Hrs_MedAide"];

    private static readonly string[] Mapped =
    [
        ProviderNumber, CalendarQuarter, WorkDate, Census,
        .. RnColumns.SelectMany(x => new[] { x + "_emp", x + "_ctr" }),
        .. LpnColumns.SelectMany(x => new[] { x + "_emp", x + "_ctr" }),
        .. AideColumns.SelectMany(x => new[] { x + "_emp", x + "_ctr" }),
    ];

    public static readonly CmsPbjNurseStaffingSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CmsPbjNurseStaffing;

    public string Name => nameof(ImportFileKindConstants.CmsPbjNurseStaffing);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://data.cms.gov/quality-of-care/payroll-based-journal-daily-nurse-staffing";

    /// <summary>One file per quarter (<c>CmsPbjNurseStaffing_2026Q2.csv</c>): <c>refresh-all</c> loads every new one, oldest first, each its own run.</summary>
    public bool AcceptsSeveralFiles => true;

    public SourceColumns Columns { get; } = new(
        Mapped,
        mapped: Mapped,
        optional: Mapped.Where(x => x is not (ProviderNumber or CalendarQuarter or WorkDate)).ToList(),
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("pbj_row",
        [
            new StageField("ccn", NpgsqlDbType.Varchar, 6, NotNull: true),
            new StageField("quarter", NpgsqlDbType.Varchar, 6, NotNull: true),
            new StageField("days_reported", NpgsqlDbType.Integer, NotNull: true),
            new StageField("mean_census", NpgsqlDbType.Numeric, NotNull: true),
            new StageField("rn_employee_hours", NpgsqlDbType.Numeric, NotNull: true),
            new StageField("rn_contract_hours", NpgsqlDbType.Numeric, NotNull: true),
            new StageField("lpn_employee_hours", NpgsqlDbType.Numeric, NotNull: true),
            new StageField("lpn_contract_hours", NpgsqlDbType.Numeric, NotNull: true),
            new StageField("aide_employee_hours", NpgsqlDbType.Numeric, NotNull: true),
            new StageField("aide_contract_hours", NpgsqlDbType.Numeric, NotNull: true),
        ]),
    ];

    public string? MatchTable => null;

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-pbj-nurse-staffing.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var ccn = CmsHospitalCostReportSource.CcnOf(row.Code(ProviderNumber, 20));
        var quarter = row.Code(CalendarQuarter, 10)?.ToUpperInvariant();
        if (quarter is null || !QuarterPattern.IsMatch(quarter))
        {
            throw new RowRejectedException($"'{(quarter is { Length: <= 12 } ? quarter : "(empty or too long)")}' is not a calendar quarter such as 2026Q2.");
        }

        var date = row.Date(WorkDate, "yyyyMMdd", "yyyy-MM-dd", "MM/dd/yyyy") ?? throw new RowRejectedException($"The row of {ccn} has no work date.");
        var census = row.Decimal(Census);

        var totals = row.Stats.State(StateKey, () => new Totals()).Get(ccn, quarter);
        if (!totals.Days.Add(date))
        {
            row.Stats.Count("duplicate_days_ignored");
            return;
        }

        if (census is { } c)
        {
            totals.CensusSum += c;
            totals.CensusDays++;
        }

        totals.RnEmployee += Sum(row, RnColumns, "_emp");
        totals.RnContract += Sum(row, RnColumns, "_ctr");
        totals.LpnEmployee += Sum(row, LpnColumns, "_emp");
        totals.LpnContract += Sum(row, LpnColumns, "_ctr");
        totals.AideEmployee += Sum(row, AideColumns, "_emp");
        totals.AideContract += Sum(row, AideColumns, "_ctr");
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
        var totals = stats.State(StateKey, () => new Totals());
        foreach (var ((ccn, quarter), t) in totals.ByKey.OrderBy(x => x.Key.Ccn, StringComparer.Ordinal).ThenBy(x => x.Key.Quarter, StringComparer.Ordinal))
        {
            sink.Add(
                "pbj_row",
                ccn,
                quarter,
                t.Days.Count,
                t.CensusDays == 0 ? 0m : Math.Round(t.CensusSum / t.CensusDays, 2),
                t.RnEmployee,
                t.RnContract,
                t.LpnEmployee,
                t.LpnContract,
                t.AideEmployee,
                t.AideContract);
        }

        stats.Count("ccn_quarters", totals.ByKey.Count);
        totals.ByKey.Clear();
    }

    private static decimal Sum(SourceRow row, string[] columns, string suffix)
    {
        var sum = 0m;
        foreach (var column in columns)
        {
            sum += row.Decimal(column + suffix) ?? 0m;
        }

        return sum;
    }

    private sealed class Totals
    {
        public Dictionary<(string Ccn, string Quarter), Entry> ByKey { get; } = [];

        public Entry Get(string ccn, string quarter)
        {
            if (!ByKey.TryGetValue((ccn, quarter), out var entry))
            {
                entry = new Entry();
                ByKey[(ccn, quarter)] = entry;
            }

            return entry;
        }
    }

    private sealed class Entry
    {
        public HashSet<DateTime> Days { get; } = [];

        public decimal CensusSum { get; set; }

        public int CensusDays { get; set; }

        public decimal RnEmployee { get; set; }

        public decimal RnContract { get; set; }

        public decimal LpnEmployee { get; set; }

        public decimal LpnContract { get; set; }

        public decimal AideEmployee { get; set; }

        public decimal AideContract { get; set; }
    }
}
