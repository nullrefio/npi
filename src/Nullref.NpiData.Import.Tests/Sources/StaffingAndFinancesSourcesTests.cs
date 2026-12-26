using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>The hospital cost report, PBJ nurse staffing and nursing home provider information importers (plan executive phase 1, G6) against the sample files and a real database.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class StaffingAndFinancesSourcesTests
{
    private static string SamplePath(string name) => Path.Combine(AppContext.BaseDirectory, "Samples", name);

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static Task Arrange() =>
        Scalar("WITH a AS (DELETE FROM public.hospital_cost_report RETURNING 1), b AS (DELETE FROM public.nursing_home_staffing RETURNING 1), c AS (DELETE FROM public.nursing_home_profile RETURNING 1) SELECT 0");

    private static Task<SnapshotImportResult> Import(ISnapshotImportSource source, string sample, int? year = null) =>
        new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System)
            .Run(source, new SnapshotImportOptions { File = SamplePath(sample), SourceDataYear = year });

    // ---- headers and registry ----

    [Theory]
    [InlineData("cms-hospital-cost-report-sample.csv", typeof(CmsHospitalCostReportSource))]
    [InlineData("cms-pbj-nurse-staffing-sample.csv", typeof(CmsPbjNurseStaffingSource))]
    [InlineData("cms-nursing-home-provider-info-sample.csv", typeof(CmsNursingHomeProviderInfoSource))]
    public void Header_OfTheSample_Resolves(string sample, Type sourceType)
    {
        var source = (ISnapshotImportSource)sourceType.GetField("Instance")!.GetValue(null)!;
        var columns = File.ReadLines(SamplePath(sample)).First().Split(',').Select(x => x.Trim('"')).ToList();

        Assert.Equal(columns.Count, SourceHeader.Resolve(source.Columns, columns).ColumnCount);
    }

    [Fact]
    public void Registry_KnowsTheThreeSources_AndOnlyTheCostReportNeedsAYear()
    {
        Assert.Same(CmsHospitalCostReportSource.Instance, SourceRegistry.Find("CmsHospitalCostReport"));
        Assert.Same(CmsPbjNurseStaffingSource.Instance, SourceRegistry.Find("cmspbjnursestaffing"));
        Assert.Same(CmsNursingHomeProviderInfoSource.Instance, SourceRegistry.Find("CmsNursingHomeProviderInfo"));
        Assert.True(((ISnapshotImportSource)CmsHospitalCostReportSource.Instance).RequiresDataYear);
        Assert.False(((ISnapshotImportSource)CmsPbjNurseStaffingSource.Instance).RequiresDataYear);
        Assert.False(((ISnapshotImportSource)CmsNursingHomeProviderInfoSource.Instance).RequiresDataYear);
    }

    [Fact]
    public void RefreshAll_LoadsEveryPbjQuarterOldestFirst_AndTakesTheCostReportYearFromTheFileName()
    {
        var plan = RefreshPlanner.Plan(
            [("CmsPbjNurseStaffing_2026Q2.csv", 10), ("CmsPbjNurseStaffing_2026Q1.csv", 10), ("CmsHospitalCostReport_2024.csv", 10), ("CmsNursingHomeProviderInfo.csv", 10)],
            new HashSet<(ImportFileKindConstants, string, long)> { (ImportFileKindConstants.CmsPbjNurseStaffing, "CmsPbjNurseStaffing_2026Q1.csv", 10) },
            dataYear: null,
            only: new HashSet<string> { "CmsHospitalCostReport", "CmsPbjNurseStaffing", "CmsNursingHomeProviderInfo" });

        Assert.Equal(
            ["CmsHospitalCostReport:CmsHospitalCostReport_2024.csv:2024:True", "CmsPbjNurseStaffing:CmsPbjNurseStaffing_2026Q1.csv::False", "CmsPbjNurseStaffing:CmsPbjNurseStaffing_2026Q2.csv::True", "CmsNursingHomeProviderInfo:CmsNursingHomeProviderInfo.csv::True"],
            plan.Select(x => $"{x.Source}:{x.File}:{x.DataYear}:{x.Import}").ToList());
    }

    [Fact]
    public void Names_AndAddresses_AreNeverReadable()
    {
        var cost = SourceHeader.Resolve(CmsHospitalCostReportSource.Instance.Columns, File.ReadLines(SamplePath("cms-hospital-cost-report-sample.csv")).First().Split(',').Select(x => x.Trim('"')).ToList());
        var costRow = new SourceRow(1, new string[cost.FileColumnCount], cost, new SourceStats());
        foreach (var column in new[] { "Hospital Name", "Street Address", "City", "Zip Code" })
        {
            Assert.Throws<InvalidOperationException>(() => costRow.Raw(column));
        }

        var home = SourceHeader.Resolve(CmsNursingHomeProviderInfoSource.Instance.Columns, File.ReadLines(SamplePath("cms-nursing-home-provider-info-sample.csv")).First().Split(',').Select(x => x.Trim('"')).ToList());
        var homeRow = new SourceRow(1, new string[home.FileColumnCount], home, new SourceStats());
        foreach (var column in new[] { "Provider Name", "Provider Address", "Telephone Number" })
        {
            Assert.Throws<InvalidOperationException>(() => homeRow.Raw(column));
        }
    }

    [Theory]
    [InlineData("015009", "015009")]
    [InlineData("15009", "015009")]
    [InlineData("34a001", "34A001")]
    public void CcnOf_AcceptsASixCharacterNumber_AndPadsAShortNumeric(string value, string expected) =>
        Assert.Equal(expected, CmsHospitalCostReportSource.CcnOf(value));

    [Theory]
    [InlineData("")]
    [InlineData("12")]
    [InlineData("0150091")]
    [InlineData("01 009")]
    public void CcnOf_RejectsAnythingElse(string value) =>
        Assert.Throws<RowRejectedException>(() => CmsHospitalCostReportSource.CcnOf(value));

    // ---- hospital cost report ----

    [PostgresFact]
    public async Task CostReport_KeepsOneReportPerCcn_TheLatestFiscalYear_AndStoresTheFileYear()
    {
        await Arrange();

        var result = await Import(CmsHospitalCostReportSource.Instance, "cms-hospital-cost-report-sample.csv", year: 2024);

        Assert.True(result.Finished);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(5, await Scalar("SELECT count(*) FROM public.hospital_cost_report"));
        Assert.Equal(5, await Scalar("SELECT count(*) FROM public.hospital_cost_report WHERE file_year = 2024"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.hospital_cost_report WHERE ccn = '070040' AND fiscal_year_end = '2023-12-19' AND total_salaries = 1277186"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.hospital_cost_report WHERE ccn = '360121' AND is_rural = true AND beds = 85 AND total_salaries = 5415004"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.hospital_cost_report WHERE ccn = '012345' AND is_rural = true"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.hospital_cost_report WHERE ccn = '152028' AND total_salaries IS NULL AND beds = 40"));
    }

    [PostgresFact]
    public async Task CostReport_WithoutAYear_IsRefused()
    {
        await Arrange();

        await Assert.ThrowsAsync<SourceFormatException>(() => Import(CmsHospitalCostReportSource.Instance, "cms-hospital-cost-report-sample.csv"));
    }

    [PostgresFact]
    public async Task CostReport_RunTwice_ReplacesTheSnapshot()
    {
        await Arrange();

        await Import(CmsHospitalCostReportSource.Instance, "cms-hospital-cost-report-sample.csv", year: 2024);
        await Import(CmsHospitalCostReportSource.Instance, "cms-hospital-cost-report-sample.csv", year: 2025);

        Assert.Equal(5, await Scalar("SELECT count(*) FROM public.hospital_cost_report"));
        Assert.Equal(5, await Scalar("SELECT count(*) FROM public.hospital_cost_report WHERE file_year = 2025"));
    }

    // ---- PBJ ----

    [PostgresFact]
    public async Task Pbj_SumsTheDays_PerCcnAndQuarter_AndIgnoresARepeatedDay()
    {
        await Arrange();

        var result = await Import(CmsPbjNurseStaffingSource.Instance, "cms-pbj-nurse-staffing-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(1, result.Counters["duplicate_days_ignored"]);
        Assert.Equal(4, result.Counters["ccn_quarters"]);
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.nursing_home_staffing"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.nursing_home_staffing WHERE ccn = '015009' AND quarter = '2026Q2' AND days_reported = 3 AND mean_census = 50.33 AND rn_employee_hours = 187.1 AND rn_contract_hours = 0 AND lpn_employee_hours = 77.48 AND aide_employee_hours = 443.18"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.nursing_home_staffing WHERE ccn = '015012' AND quarter = '2026Q2' AND aide_contract_hours = 10.5"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.nursing_home_staffing WHERE ccn = '015010' AND quarter = '2026Q1' AND days_reported = 1"));
    }

    [PostgresFact]
    public async Task Pbj_RunTwice_IsIdempotent_AndKeepsTheLatestFourQuarters()
    {
        await Arrange();
        await Scalar("INSERT INTO public.nursing_home_staffing (id, ccn, quarter, days_reported, mean_census, rn_employee_hours, rn_contract_hours, lpn_employee_hours, lpn_contract_hours, aide_employee_hours, aide_contract_hours, created_timestamp, modified_timestamp) " +
                     "SELECT gen_random_uuid(), '015009', q, 90, 50, 1, 0, 1, 0, 1, 0, now(), now() FROM unnest(ARRAY['2025Q2','2025Q3','2025Q4','2026Q1']) AS q");

        await Import(CmsPbjNurseStaffingSource.Instance, "cms-pbj-nurse-staffing-sample.csv");
        await Import(CmsPbjNurseStaffingSource.Instance, "cms-pbj-nurse-staffing-sample.csv");

        // the file replaces whole quarters (2026Q1 and 2026Q2), so the seeded 2026Q1 row is gone; the fifth newest quarter, 2025Q2, is pruned
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.nursing_home_staffing WHERE quarter = '2025Q2'"));
        Assert.Equal(4, await Scalar("SELECT count(DISTINCT quarter COLLATE \"C\") FROM public.nursing_home_staffing"));
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.nursing_home_staffing WHERE quarter IN ('2026Q1', '2026Q2')"));
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.nursing_home_staffing WHERE quarter IN ('2025Q3', '2025Q4')"));
    }

    // ---- nursing home provider information ----

    [PostgresFact]
    public async Task NursingHomeInfo_KeepsOneRowPerCcn_AndOnlyRatingsFromOneToFive()
    {
        await Arrange();

        var result = await Import(CmsNursingHomeProviderInfoSource.Instance, "cms-nursing-home-provider-info-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.nursing_home_profile"));
        // the repeated 015009 row has the later processing date and no usable ratings
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.nursing_home_profile WHERE ccn = '015009' AND overall_rating IS NULL AND staffing_rating IS NULL AND processing_date = '2026-10-02' AND chain_id IS NULL"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.nursing_home_profile WHERE ccn = '015010' AND overall_rating = 5 AND staffing_rating = 5 AND chain_id = 419 AND certified_beds = 85 AND changed_ownership_last12months = false AND total_nursing_turnover = 44.9"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.nursing_home_profile WHERE ccn = '015014' AND changed_ownership_last12months = true"));
    }

    [PostgresFact]
    public async Task NursingHomeInfo_RunTwice_ReplacesTheSnapshot()
    {
        await Arrange();

        await Import(CmsNursingHomeProviderInfoSource.Instance, "cms-nursing-home-provider-info-sample.csv");
        await Import(CmsNursingHomeProviderInfoSource.Instance, "cms-nursing-home-provider-info-sample.csv");

        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.nursing_home_profile"));
    }
}
