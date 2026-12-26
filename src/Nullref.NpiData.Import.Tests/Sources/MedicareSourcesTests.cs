using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>The four Medicare enrollment sources (E4.1) against the sample files and a real database.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class MedicareSourcesTests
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

    private static Task<SnapshotImportResult> Import(ISnapshotImportSource source, string sample) =>
        new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(source, new SnapshotImportOptions { File = SamplePath(sample) });

    private static SourceHeader Header(ISnapshotImportSource source, string sample) =>
        SourceHeader.Resolve(source.Columns, File.ReadLines(SamplePath(sample)).First().Split(',').ToList());

    // ---- headers and registry ----

    [Theory]
    [InlineData("cms-public-enrollment-sample.csv", typeof(CmsPublicEnrollmentSource))]
    [InlineData("cms-order-referring-sample.csv", typeof(CmsOrderReferringSource))]
    [InlineData("cms-opt-out-sample.csv", typeof(CmsOptOutSource))]
    [InlineData("cms-revoked-sample.csv", typeof(CmsRevokedSource))]
    public void Header_OfTheSample_Resolves(string sample, Type sourceType)
    {
        var source = (ISnapshotImportSource)sourceType.GetField("Instance")!.GetValue(null)!;

        Assert.Equal(File.ReadLines(SamplePath(sample)).First().Split(',').Length, Header(source, sample).ColumnCount);
    }

    [Fact]
    public void Registry_KnowsTheMedicareSources()
    {
        Assert.Same(CmsPublicEnrollmentSource.Instance, SourceRegistry.Find("CmsPublicEnrollment"));
        Assert.Same(CmsOrderReferringSource.Instance, SourceRegistry.Find("cmsorderreferring"));
        Assert.Same(CmsOptOutSource.Instance, SourceRegistry.Find("CmsOptOut"));
        Assert.Same(CmsRevokedSource.Instance, SourceRegistry.Find("CmsRevoked"));
    }

    [Theory]
    [InlineData("First Line Street Address")]
    [InlineData("City Name")]
    [InlineData("Zip Code")]
    [InlineData("Last Name")]
    public void OptOut_NamesAndAddressColumns_AreNotReadable(string column)
    {
        var header = Header(CmsOptOutSource.Instance, "cms-opt-out-sample.csv");
        var row = new SourceRow(1, new string[header.ColumnCount], header, new SourceStats());

        Assert.Throws<InvalidOperationException>(() => row.Raw(column));
    }

    [Fact]
    public void Revoked_HeaderAliases_Resolve()
    {
        var header = SourceHeader.Resolve(CmsRevokedSource.Instance.Columns, ["NPI", "Revocation Date", "Reason", "Reason Code", "Re-enrollment Bar Expiration Date", "Provider Name"]);

        Assert.True(header.Contains(CmsRevokedSource.RevocationDate));
        Assert.True(header.Contains(CmsRevokedSource.ReasonDescription));
        Assert.True(header.Contains(CmsRevokedSource.BarEndDate));
    }

    // ---- public enrollment ----

    [PostgresFact]
    public async Task PublicEnrollment_OneRowPerEnrollmentId()
    {
        await Arrange();

        var result = await Import(CmsPublicEnrollmentSource.Instance, "cms-public-enrollment-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(7, result.RowsRead);
        Assert.Equal(2, result.Rejected);
        Assert.Equal(1, result.Unmatched);
        Assert.Equal(3, result.Inserted);
        Assert.Equal(1, result.Counters["state_invalid"]);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_medicare_enrollment e JOIN public.provider p ON p.id = e.provider_id WHERE p.npi = '1000000001' AND e.provider_type_code = '14-08' AND e.enrollment_state IN ('GA', 'FL')"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_medicare_enrollment e JOIN public.provider p ON p.id = e.provider_id WHERE p.npi = '1000000005' AND e.enrollment_id = 'I20000000000003' AND e.enrollment_state IS NULL AND e.provider_type_code IS NULL"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.provider_medicare_enrollment e JOIN public.provider p ON p.id = e.provider_id WHERE p.npi = '1000000016'"));
    }

    [PostgresFact]
    public async Task PublicEnrollment_RunTwice_IsIdempotent()
    {
        await Arrange();
        await Import(CmsPublicEnrollmentSource.Instance, "cms-public-enrollment-sample.csv");

        var second = await Import(CmsPublicEnrollmentSource.Instance, "cms-public-enrollment-sample.csv");

        Assert.True(second.Finished);
        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.provider_medicare_enrollment"));
    }

    // ---- order and referring ----

    [PostgresFact]
    public async Task OrderReferring_UnionsRepeatedNpisAndCountsBlankFlags()
    {
        await Arrange();

        var result = await Import(CmsOrderReferringSource.Instance, "cms-order-referring-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(5, result.RowsRead);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(1, result.Unmatched);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_order_referring"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_order_referring o JOIN public.provider p ON p.id = o.provider_id WHERE p.npi = '1000000001' AND o.can_order_part_b AND o.can_order_dme AND o.can_order_home_health AND NOT o.can_order_power_mobility AND NOT o.can_order_hospice"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_order_referring o JOIN public.provider p ON p.id = o.provider_id WHERE p.npi = '1000000005' AND o.can_order_part_b AND NOT o.can_order_dme AND o.can_order_hospice"));
        Assert.Equal(1, result.Counters["blank_flag"]);
    }

    // ---- opt-out ----

    [PostgresFact]
    public async Task OptOut_StoresDatesAndSpecialtyOnly()
    {
        await Arrange();

        var result = await Import(CmsOptOutSource.Instance, "cms-opt-out-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(5, result.RowsRead);
        Assert.Equal(2, result.Rejected);
        Assert.Equal(1, result.Unmatched);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_opt_out"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_opt_out o JOIN public.provider p ON p.id = o.provider_id WHERE p.npi = '1000000001' AND o.opt_out_effective_date = '2024-01-01' AND o.opt_out_end_date = '2025-12-31' AND o.specialty = 'Psychiatry'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_opt_out o JOIN public.provider p ON p.id = o.provider_id WHERE p.npi = '1000000005' AND o.opt_out_effective_date = '2022-02-01' AND o.opt_out_end_date IS NULL"));
    }

    // ---- opioid treatment programs ----

    [PostgresFact]
    public async Task Otp_SplitsSeveralNpisInOneCellAndKeepsTheEarliestDate()
    {
        await Arrange();

        var result = await Import(CmsOtpProvidersSource.Instance, "cms-otp-providers-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(7, result.RowsRead);
        Assert.Equal(2, result.Rejected);
        Assert.Equal(1, result.Unmatched);
        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.provider_otp_enrollment"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_otp_enrollment o JOIN public.provider p ON p.id = o.provider_id WHERE p.npi = '1000000001' AND o.effective_date = '2018-01-15'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_otp_enrollment o JOIN public.provider p ON p.id = o.provider_id WHERE p.npi = '1000000005' AND o.effective_date = '2019-02-02'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_otp_enrollment o JOIN public.provider p ON p.id = o.provider_id WHERE p.npi = '1000000016' AND o.effective_date = '2020-01-01'"));
        Assert.Equal(2, result.Counters["multi_npi_row"]);
        Assert.Equal(1, result.Counters["invalid_npi_token"]);
    }

    [PostgresFact]
    public async Task Otp_RunTwice_IsIdempotent()
    {
        await Arrange();
        await Import(CmsOtpProvidersSource.Instance, "cms-otp-providers-sample.csv");

        var second = await Import(CmsOtpProvidersSource.Instance, "cms-otp-providers-sample.csv");

        Assert.True(second.Finished);
        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.provider_otp_enrollment"));
    }

    // ---- taxonomy crosswalk ----

    [PostgresFact]
    public async Task TaxonomyCrosswalk_StripsFootnotesTrimsCodesAndKeepsOneRowPerPair()
    {
        await Arrange();

        var result = await Import(CmsTaxonomyCrosswalkSource.Instance, "cms-taxonomy-crosswalk-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(7, result.RowsRead);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.medicare_specialty_taxonomy"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.medicare_specialty_taxonomy WHERE medicare_specialty_code = '01' AND taxonomy_code = '208D00000X'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.medicare_specialty_taxonomy WHERE medicare_specialty_code = 'A0' AND taxonomy_code = '282N00000X' AND provider_supplier_type_description = 'Hospital-Acute Care'"));
        Assert.Equal(2, result.Counters["footnote_stripped"]);
        Assert.Equal(1, result.Counters["no_taxonomy"]);
    }

    [PostgresFact]
    public async Task TaxonomyCrosswalk_RunTwice_IsIdempotent()
    {
        await Arrange();
        await Import(CmsTaxonomyCrosswalkSource.Instance, "cms-taxonomy-crosswalk-sample.csv");

        var second = await Import(CmsTaxonomyCrosswalkSource.Instance, "cms-taxonomy-crosswalk-sample.csv");

        Assert.True(second.Finished);
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.medicare_specialty_taxonomy"));
    }

    // ---- revoked ----

    [PostgresFact]
    public async Task Revoked_KeepsWhatTheFileStatesAndNullsTheRest()
    {
        await Arrange();

        var result = await Import(CmsRevokedSource.Instance, "cms-revoked-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(4, result.RowsRead);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(1, result.Unmatched);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_revocation"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_revocation r JOIN public.provider p ON p.id = r.provider_id WHERE p.npi = '1000000001' AND r.revocation_date = '2023-03-15' AND r.reason_code = 'A' AND r.reason_description = 'Felony conviction' AND r.reenrollment_bar_end_date = '2026-03-15'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_revocation r JOIN public.provider p ON p.id = r.provider_id WHERE p.npi = '1000000005' AND r.revocation_date IS NULL AND r.reason_code IS NULL AND r.reason_description IS NULL"));
    }
}
