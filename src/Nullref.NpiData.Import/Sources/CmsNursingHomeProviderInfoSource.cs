using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// The CMS Care Compare nursing home Provider Information file (plan executive phase 1, G6; provider-data dataset <c>4pq5-n9py</c>): one row per Medicare and Medicaid nursing
/// home, keyed by CCN. Whitelist: ownership type, certified beds, chain, the overall and staffing star ratings, reported nurse hours per resident per day, nursing turnover,
/// administrators who left, whether the home changed ownership in the last 12 months and the processing date. The home's name, address, telephone, inspection results, fines
/// and CMS's footnote columns are never read. Replaced as a snapshot. Profile: <c>docs/profile-cms-nh-provider-info.md</c>.
/// </summary>
public sealed class CmsNursingHomeProviderInfoSource : ISnapshotImportSource
{
    public const string Ccn = "CMS Certification Number (CCN)";
    public const string Ownership = "Ownership Type";
    public const string CertifiedBeds = "Number of Certified Beds";
    public const string ChainName = "Chain Name";
    public const string ChainId = "Chain ID";
    public const string ChainFacilityCount = "Number of Facilities in Chain";
    public const string OverallRating = "Overall Rating";
    public const string StaffingRating = "Staffing Rating";
    public const string TotalNurseHours = "Reported Total Nurse Staffing Hours per Resident per Day";
    public const string TotalTurnover = "Total nursing staff turnover";
    public const string RnTurnover = "Registered Nurse turnover";
    public const string AdministratorsLeft = "Number of administrators who have left the nursing home";
    public const string ChangedOwnership = "Provider Changed Ownership in Last 12 Months";
    public const string ProcessingDate = "Processing Date";

    private static readonly string[] Mapped =
    [
        Ccn, Ownership, CertifiedBeds, ChainName, ChainId, ChainFacilityCount, OverallRating, StaffingRating, TotalNurseHours, TotalTurnover, RnTurnover, AdministratorsLeft,
        ChangedOwnership, ProcessingDate,
    ];

    public static readonly CmsNursingHomeProviderInfoSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CmsNursingHomeProviderInfo;

    public string Name => nameof(ImportFileKindConstants.CmsNursingHomeProviderInfo);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://data.cms.gov/provider-data/dataset/4pq5-n9py";

    public SourceColumns Columns { get; } = new(
        Mapped,
        mapped: Mapped,
        optional: Mapped.Where(x => x is not Ccn).ToList(),
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("nursing_home_row",
        [
            new StageField("ccn", NpgsqlDbType.Varchar, 6, NotNull: true),
            new StageField("ownership_type", NpgsqlDbType.Varchar, 60),
            new StageField("certified_beds", NpgsqlDbType.Integer),
            new StageField("chain_id", NpgsqlDbType.Integer),
            new StageField("chain_name", NpgsqlDbType.Varchar, 100),
            new StageField("chain_facility_count", NpgsqlDbType.Integer),
            new StageField("overall_rating", NpgsqlDbType.Integer),
            new StageField("staffing_rating", NpgsqlDbType.Integer),
            new StageField("total_nurse_hours", NpgsqlDbType.Numeric),
            new StageField("total_turnover", NpgsqlDbType.Numeric),
            new StageField("rn_turnover", NpgsqlDbType.Numeric),
            new StageField("administrators_left", NpgsqlDbType.Integer),
            new StageField("changed_ownership", NpgsqlDbType.Boolean),
            new StageField("processing_date", NpgsqlDbType.TimestampTz),
        ]),
    ];

    public string? MatchTable => null;

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-nursing-home-provider-info.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var ccn = CmsHospitalCostReportSource.CcnOf(row.Code(Ccn, 20));

        // A star rating is 1 to 5; anything else (CMS leaves it empty when it does not rate a home) is no rating.
        int? Stars(string column) => row.Int(column) is >= 1 and <= 5 and var value ? value : null;

        sink.Add(
            "nursing_home_row",
            ccn,
            row.Text(Ownership, 60),
            row.Int(CertifiedBeds),
            row.Int(ChainId),
            row.Text(ChainName, 100),
            row.Int(ChainFacilityCount),
            Stars(OverallRating),
            Stars(StaffingRating),
            row.Decimal(TotalNurseHours),
            row.Decimal(TotalTurnover),
            row.Decimal(RnTurnover),
            row.Int(AdministratorsLeft),
            row.Bool(ChangedOwnership),
            row.Date(ProcessingDate, "yyyy-MM-dd", "MM/dd/yyyy"));
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}
