using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>The three practice activity sources (E5.1) against the sample files and a real database.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class PracticeActivitySourcesTests
{
    private static string SamplePath(string name) => Path.Combine(AppContext.BaseDirectory, "Samples", name);

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static async Task Arrange()
    {
        await Scalar("WITH apc AS (DELETE FROM public.provider_change RETURNING 1), a0 AS (DELETE FROM public.provider_clinician_profile RETURNING 1), a1 AS (DELETE FROM public.provider_group_affiliation RETURNING 1), a2 AS (DELETE FROM public.provider_facility_affiliation RETURNING 1), a3 AS (DELETE FROM public.provider_exclusion RETURNING 1), a4 AS (DELETE FROM public.provider_medicare_enrollment RETURNING 1), a5 AS (DELETE FROM public.provider_order_referring RETURNING 1), a6 AS (DELETE FROM public.provider_opt_out RETURNING 1), a7 AS (DELETE FROM public.provider_revocation RETURNING 1), a8 AS (DELETE FROM public.provider_practice_summary RETURNING 1), a9 AS (DELETE FROM public.provider_part_d_summary RETURNING 1), a10 AS (DELETE FROM public.provider_top_service RETURNING 1), aip AS (DELETE FROM public.provider_industry_payment RETURNING 1), a AS (DELETE FROM public.provider_taxonomy RETURNING 1), bpn AS (DELETE FROM public.provider_medicare_pending RETURNING 1), brv AS (DELETE FROM public.provider_revalidation_due RETURNING 1), samx AS (DELETE FROM public.provider_sam_exclusion RETURNING 1), stmx AS (DELETE FROM public.provider_state_medicaid_exclusion RETURNING 1), plx AS (DELETE FROM public.provider_practice_location RETURNING 1), onx AS (DELETE FROM public.provider_other_name RETURNING 1), epx AS (DELETE FROM public.provider_endpoint RETURNING 1), otpx AS (DELETE FROM public.provider_otp_enrollment RETURNING 1), mipsx AS (DELETE FROM public.provider_mips_score RETURNING 1), b AS (DELETE FROM public.provider RETURNING 1), c AS (DELETE FROM public.import_run_error RETURNING 1), d AS (DELETE FROM public.import_run RETURNING 1) SELECT 0");
        await new NppesImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(new ImportOptions { File = Sample.Path });
    }

    private static Task<SnapshotImportResult> Import(ISnapshotImportSource source, string sample, int? year = 2023) =>
        new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System)
            .Run(source, new SnapshotImportOptions { File = SamplePath(sample), SourceDataYear = year });

    // ---- headers ----

    [Theory]
    [InlineData("cms-utilization-by-provider-sample.csv", typeof(CmsUtilizationByProviderSource))]
    [InlineData("cms-utilization-by-service-sample.csv", typeof(CmsUtilizationByServiceSource))]
    [InlineData("cms-part-d-by-provider-sample.csv", typeof(CmsPartDByProviderSource))]
    public void Header_OfTheSample_Resolves(string sample, Type sourceType)
    {
        var source = (ISnapshotImportSource)sourceType.GetField("Instance")!.GetValue(null)!;
        var columns = File.ReadLines(SamplePath(sample)).First().Split(',').ToList();

        Assert.Equal(columns.Count, SourceHeader.Resolve(source.Columns, columns).ColumnCount);
        Assert.True(source.RequiresDataYear);
    }

    [Fact]
    public void Registry_KnowsTheActivitySources()
    {
        Assert.Same(CmsUtilizationByProviderSource.Instance, SourceRegistry.Find("CmsUtilizationByProvider"));
        Assert.Same(CmsUtilizationByServiceSource.Instance, SourceRegistry.Find("cmsutilizationbyservice"));
        Assert.Same(CmsPartDByProviderSource.Instance, SourceRegistry.Find("CmsPartDByProvider"));
    }

    [Fact]
    public async Task Import_WithoutDataYear_StopsBeforeCreatingARun()
    {
        await Assert.ThrowsAsync<SourceFormatException>(() => Import(CmsUtilizationByProviderSource.Instance, "cms-utilization-by-provider-sample.csv", year: null));
    }

    // ---- by provider ----

    [PostgresFact]
    public async Task ByProvider_StoresTotalsAndNullsSuppressedCounts()
    {
        await Arrange();

        var result = await Import(CmsUtilizationByProviderSource.Instance, "cms-utilization-by-provider-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(5, result.RowsRead);
        Assert.Equal(2, result.Rejected);
        Assert.Equal(1, result.Unmatched);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_practice_summary"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_practice_summary s JOIN public.provider p ON p.id = s.provider_id WHERE p.npi = '1000000001' AND s.data_year = 2023 AND s.medicare_beneficiaries = 412 AND s.medicare_services = 1980 AND s.medicare_payment_dollars = 123457"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_practice_summary s JOIN public.provider p ON p.id = s.provider_id WHERE p.npi = '1000000005' AND s.medicare_beneficiaries IS NULL AND s.medicare_services = 300"));
        Assert.Equal(1, result.Counters["beneficiaries_suppressed"]);
    }

    // ---- part D ----

    [PostgresFact]
    public async Task PartD_StoresClaimsAndNullsSuppressedBeneficiaries()
    {
        await Arrange();

        var result = await Import(CmsPartDByProviderSource.Instance, "cms-part-d-by-provider-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(1, result.Unmatched);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_part_d_summary"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_part_d_summary s JOIN public.provider p ON p.id = s.provider_id WHERE p.npi = '1000000001' AND s.data_year = 2023 AND s.claims = 2450 AND s.beneficiaries = 310"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_part_d_summary s JOIN public.provider p ON p.id = s.provider_id WHERE p.npi = '1000000005' AND s.claims = 14 AND s.beneficiaries IS NULL"));
    }

    // ---- MIPS ----

    [PostgresFact]
    public async Task Mips_KeepsOneRowPerSourceAndNullsMissingOrUnreadableScores()
    {
        await Arrange();

        var result = await Import(CmsMipsClinicianSource.Instance, "cms-mips-clinician-sample.csv", year: 2024);

        Assert.True(result.Finished);
        Assert.Equal(6, result.RowsRead);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(1, result.Unmatched);
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.provider_mips_score"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_mips_score s JOIN public.provider p ON p.id = s.provider_id WHERE p.npi = '1000000001' AND s.reporting_source = 'individual' AND s.org_pac_id IS NULL AND s.performance_year = 2024 AND s.final_score = 87.2722 AND s.promoting_interoperability_score IS NULL AND s.improvement_activities_score = 40"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_mips_score s JOIN public.provider p ON p.id = s.provider_id WHERE p.npi = '1000000001' AND s.reporting_source = 'group' AND s.org_pac_id = '0042100513' AND s.final_score = 0 AND s.cost_score = 0"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_mips_score s JOIN public.provider p ON p.id = s.provider_id WHERE p.npi = '1000000016' AND s.final_score IS NULL AND s.quality_score IS NULL"));
        Assert.Equal(2, result.Counters["score_unreadable"]);
    }

    // ---- by service ----

    [PostgresFact]
    public async Task ByService_KeepsTheTopTenPerProviderAndAddsPlacesOfService()
    {
        await Arrange();

        var result = await Import(CmsUtilizationByServiceSource.Instance, "cms-utilization-by-service-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(1, result.Unmatched);
        Assert.Equal(1, result.Counters["services_missing"]);
        Assert.Equal(1, result.Counters["code_at_several_places"]);

        // 1000000001: 13 codes in the file (99213 at two places), later a repeat of 99203 after the file moved on to another NPI
        Assert.Equal(10, await Scalar("SELECT count(*) FROM public.provider_top_service t JOIN public.provider p ON p.id = t.provider_id WHERE p.npi = '1000000001' AND t.data_year = 2023"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_top_service t JOIN public.provider p ON p.id = t.provider_id WHERE p.npi = '1000000001' AND t.rank = 1 AND t.hcpcs_code = '99213' AND t.services = 1200 AND t.beneficiaries IS NULL AND t.description = 'Established patient office visit'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_top_service t JOIN public.provider p ON p.id = t.provider_id WHERE p.npi = '1000000001' AND t.rank = 2 AND t.hcpcs_code = '99203' AND t.services = 300 AND t.beneficiaries = 70"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_top_service t JOIN public.provider p ON p.id = t.provider_id WHERE p.npi = '1000000001' AND t.rank = 3 AND t.hcpcs_code = '99212'"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.provider_top_service t JOIN public.provider p ON p.id = t.provider_id WHERE p.npi = '1000000001' AND t.hcpcs_code = '99204'"));

        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_top_service t JOIN public.provider p ON p.id = t.provider_id WHERE p.npi = '1000000005' AND t.rank = 1 AND t.hcpcs_code = '27447' AND t.beneficiaries = 50"));
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_top_service t JOIN public.provider p ON p.id = t.provider_id WHERE p.npi = '1000000005'"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.provider_top_service t JOIN public.provider p ON p.id = t.provider_id WHERE p.npi = '1000000016'"));
        Assert.Equal(12, await Scalar("SELECT count(*) FROM public.provider_top_service"));
    }

    [PostgresFact]
    public async Task ByService_RunTwice_IsIdempotent()
    {
        await Arrange();
        await Import(CmsUtilizationByServiceSource.Instance, "cms-utilization-by-service-sample.csv");

        var second = await Import(CmsUtilizationByServiceSource.Instance, "cms-utilization-by-service-sample.csv");

        Assert.True(second.Finished);
        Assert.Equal(12, await Scalar("SELECT count(*) FROM public.provider_top_service"));
    }
}
