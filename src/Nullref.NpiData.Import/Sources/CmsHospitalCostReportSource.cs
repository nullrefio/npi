using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// The CMS Hospital Provider Cost Report public use file (plan executive phase 1, G6): one yearly file with a report per hospital (a CCN can have two when it changed
/// its fiscal year). The file does not say its own year and the year is not the fiscal year (the 2024 file holds fiscal years ending in 2023, 2024 and 2025), so the run
/// needs <c>--DataYear</c> and both are stored. The merge keeps one report per CCN: the latest fiscal year end, then the longest period. Whitelist: the identity and
/// control codes, bed and FTE counts, salaries (adjusted), contract labor for direct patient care and a few totals, in whole dollars. The hospital's name and address are
/// never read (<c>facility</c> and NPPES have them). Self-reported to CMS. Profile: <c>docs/profile-cms-hospital-cost-report.md</c>.
/// </summary>
public sealed class CmsHospitalCostReportSource : ISnapshotImportSource
{
    public const string ReportRecordNumber = "rpt_rec_num";
    public const string Ccn = "Provider CCN";
    public const string RuralVersusUrban = "Rural Versus Urban";
    public const string ProviderType = "Provider Type";
    public const string TypeOfControl = "Type of Control";
    public const string FiscalYearBegin = "Fiscal Year Begin Date";
    public const string FiscalYearEnd = "Fiscal Year End Date";
    public const string Fte = "FTE - Employees on Payroll";
    public const string InternResidentFte = "Number of Interns and Residents (FTE)";
    public const string Beds = "Number of Beds";
    public const string Salaries = "Total Salaries (adjusted)";
    public const string ContractLabor = "Contract Labor: Direct Patient Care";
    public const string TotalPatientRevenue = "Total Patient Revenue";
    public const string NetPatientRevenue = "Net Patient Revenue";
    public const string NetIncome = "Net Income";
    public const string TotalCosts = "Total Costs";
    public const string UncompensatedCare = "Cost of Uncompensated Care";

    private static readonly string[] Mapped =
    [
        ReportRecordNumber, Ccn, RuralVersusUrban, ProviderType, TypeOfControl, FiscalYearBegin, FiscalYearEnd, Fte, InternResidentFte, Beds, Salaries, ContractLabor,
        TotalPatientRevenue, NetPatientRevenue, NetIncome, TotalCosts, UncompensatedCare,
    ];

    public static readonly CmsHospitalCostReportSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CmsHospitalCostReport;

    public string Name => nameof(ImportFileKindConstants.CmsHospitalCostReport);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://data.cms.gov/provider-compliance/cost-report/hospital-provider-cost-report";

    public bool RequiresDataYear => true;

    public SourceColumns Columns { get; } = new(
        Mapped,
        mapped: Mapped,
        optional: Mapped.Where(x => x is not (ReportRecordNumber or Ccn or FiscalYearBegin or FiscalYearEnd)).ToList(),
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("cost_report_row",
        [
            new StageField("ccn", NpgsqlDbType.Varchar, 6, NotNull: true),
            new StageField("report_record_number", NpgsqlDbType.Bigint, NotNull: true),
            new StageField("fiscal_year_begin", NpgsqlDbType.TimestampTz, NotNull: true),
            new StageField("fiscal_year_end", NpgsqlDbType.TimestampTz, NotNull: true),
            new StageField("provider_type_code", NpgsqlDbType.Integer),
            new StageField("type_of_control_code", NpgsqlDbType.Integer),
            new StageField("is_rural", NpgsqlDbType.Boolean),
            new StageField("beds", NpgsqlDbType.Integer),
            new StageField("fte_employees", NpgsqlDbType.Numeric),
            new StageField("intern_resident_fte", NpgsqlDbType.Numeric),
            new StageField("total_salaries", NpgsqlDbType.Bigint),
            new StageField("contract_labor", NpgsqlDbType.Bigint),
            new StageField("total_patient_revenue", NpgsqlDbType.Bigint),
            new StageField("net_patient_revenue", NpgsqlDbType.Bigint),
            new StageField("net_income", NpgsqlDbType.Bigint),
            new StageField("total_costs", NpgsqlDbType.Bigint),
            new StageField("uncompensated_care", NpgsqlDbType.Bigint),
        ]),
    ];

    public string? MatchTable => null;

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-hospital-cost-report.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var ccn = CcnOf(row.Code(Ccn, 20));
        var number = row.Long(ReportRecordNumber) ?? throw new RowRejectedException($"The report of {ccn} has no record number.");
        var begin = row.Date(FiscalYearBegin, "MM/dd/yyyy", "M/d/yyyy", "yyyy-MM-dd") ?? throw new RowRejectedException($"The report of {ccn} has no fiscal year begin date.");
        var end = row.Date(FiscalYearEnd, "MM/dd/yyyy", "M/d/yyyy", "yyyy-MM-dd") ?? throw new RowRejectedException($"The report of {ccn} has no fiscal year end date.");
        if (end < begin)
        {
            throw new RowRejectedException($"The report of {ccn} ends before it begins.");
        }

        bool? rural = row.Code(RuralVersusUrban, 5)?.ToUpperInvariant() switch
        {
            "R" => true,
            "U" => false,
            _ => null,
        };

        sink.Add(
            "cost_report_row",
            ccn,
            number,
            begin,
            end,
            row.Int(ProviderType),
            row.Int(TypeOfControl),
            rural,
            row.Int(Beds),
            row.Decimal(Fte),
            row.Decimal(InternResidentFte),
            row.Dollars(Salaries),
            row.Dollars(ContractLabor),
            row.Dollars(TotalPatientRevenue),
            row.Dollars(NetPatientRevenue),
            row.Dollars(NetIncome),
            row.Dollars(TotalCosts),
            row.Dollars(UncompensatedCare));
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }

    /// <summary>A CMS Certification Number: six letters or digits; a number of four or five digits that lost its leading zeros is padded.</summary>
    internal static string CcnOf(string? value)
    {
        var ccn = value?.ToUpperInvariant();
        if (ccn is { Length: >= 4 and < 6 } && ccn.All(char.IsAsciiDigit))
        {
            ccn = ccn.PadLeft(6, '0');
        }

        return ccn is { Length: 6 } && ccn.All(char.IsAsciiLetterOrDigit)
            ? ccn
            : throw new RowRejectedException($"'{(ccn is { Length: <= 12 } ? ccn : "(empty or too long)")}' is not a 6 character CCN.");
    }
}
