using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>The three Open Payments sources (E7) against the sample files and a real database.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class OpenPaymentsSourcesTests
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
        await Scalar("WITH apc AS (DELETE FROM public.provider_change RETURNING 1), a0 AS (DELETE FROM public.provider_industry_payment RETURNING 1), a1 AS (DELETE FROM public.provider_clinician_profile RETURNING 1), a2 AS (DELETE FROM public.provider_group_affiliation RETURNING 1), a3 AS (DELETE FROM public.provider_facility_affiliation RETURNING 1), a4 AS (DELETE FROM public.provider_exclusion RETURNING 1), a5 AS (DELETE FROM public.provider_medicare_enrollment RETURNING 1), a6 AS (DELETE FROM public.provider_order_referring RETURNING 1), a7 AS (DELETE FROM public.provider_opt_out RETURNING 1), a8 AS (DELETE FROM public.provider_revocation RETURNING 1), a9 AS (DELETE FROM public.provider_practice_summary RETURNING 1), a10 AS (DELETE FROM public.provider_part_d_summary RETURNING 1), a11 AS (DELETE FROM public.provider_top_service RETURNING 1), a AS (DELETE FROM public.provider_taxonomy RETURNING 1), bpn AS (DELETE FROM public.provider_medicare_pending RETURNING 1), brv AS (DELETE FROM public.provider_revalidation_due RETURNING 1), samx AS (DELETE FROM public.provider_sam_exclusion RETURNING 1), stmx AS (DELETE FROM public.provider_state_medicaid_exclusion RETURNING 1), plx AS (DELETE FROM public.provider_practice_location RETURNING 1), onx AS (DELETE FROM public.provider_other_name RETURNING 1), epx AS (DELETE FROM public.provider_endpoint RETURNING 1), otpx AS (DELETE FROM public.provider_otp_enrollment RETURNING 1), mipsx AS (DELETE FROM public.provider_mips_score RETURNING 1), b AS (DELETE FROM public.provider RETURNING 1), c AS (DELETE FROM public.import_run_error RETURNING 1), d AS (DELETE FROM public.import_run RETURNING 1) SELECT 0");
        await new NppesImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(new ImportOptions { File = Sample.Path });
    }

    private static Task<SnapshotImportResult> Import(ISnapshotImportSource source, string sample, int? year = 2024) =>
        new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System)
            .Run(source, new SnapshotImportOptions { File = SamplePath(sample), SourceDataYear = year });

    [Theory]
    [InlineData("cms-open-payments-general-sample.csv", typeof(CmsOpenPaymentsGeneralSource))]
    [InlineData("cms-open-payments-research-sample.csv", typeof(CmsOpenPaymentsResearchSource))]
    [InlineData("cms-open-payments-ownership-sample.csv", typeof(CmsOpenPaymentsOwnershipSource))]
    public void Header_OfTheSample_Resolves(string sample, Type sourceType)
    {
        var source = (ISnapshotImportSource)sourceType.GetField("Instance")!.GetValue(null)!;
        var columns = File.ReadLines(SamplePath(sample)).First().Split(',').ToList();

        Assert.Equal(columns.Count, SourceHeader.Resolve(source.Columns, columns).ColumnCount);
        Assert.True(source.RequiresDataYear);
        Assert.Equal(ImportFileKindConstants.CmsOpenPayments, source.Kind);
        Assert.Null(source.Columns.Ignored.FirstOrDefault(x => x.Contains("Name_of", StringComparison.Ordinal)));
    }

    [Fact]
    public void Registry_KnowsTheSources()
    {
        Assert.Same(CmsOpenPaymentsGeneralSource.Instance, SourceRegistry.Find("CmsOpenPaymentsGeneral"));
        Assert.Same(CmsOpenPaymentsResearchSource.Instance, SourceRegistry.Find("cmsopenpaymentsresearch"));
        Assert.Same(CmsOpenPaymentsOwnershipSource.Instance, SourceRegistry.Find("CmsOpenPaymentsOwnership"));
    }

    [Fact]
    public void Mapped_ColumnsAreOnlyAmountNpiNatureAndYear()
    {
        // principle 4: no payer, product, recipient name or date of an individual payment can be read
        Assert.Equal(
            ["Covered_Recipient_NPI", "Nature_of_Payment_or_Transfer_of_Value", "Program_Year", "Total_Amount_of_Payment_USDollars"],
            CmsOpenPaymentsGeneralSource.Instance.Columns.Mapped.Order(StringComparer.Ordinal).ToList());
    }

    [PostgresFact]
    public async Task General_StoresTotalsPerProviderWithTheLargestNature_AndNoIndividualPayments()
    {
        await Arrange();

        var result = await Import(CmsOpenPaymentsGeneralSource.Instance, "cms-open-payments-general-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(9, result.RowsRead);
        Assert.Equal(0, result.Rejected);
        Assert.Equal(1, result.Unmatched);
        Assert.Equal(2, result.Counters["no_npi"]);
        Assert.Equal(1, result.Counters["other_program_year"]);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_industry_payment"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_industry_payment x JOIN public.provider p ON p.id = x.provider_id WHERE p.npi = '1000000001' AND x.category = 1 AND x.program_year = 2024 AND x.total_dollars = 1121 AND x.payment_count = 3 AND x.top_nature_of_payment = 'Consulting Fee'"));
        // 50 - 5.50 = 44.50, rounded once from the cents
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_industry_payment x JOIN public.provider p ON p.id = x.provider_id WHERE p.npi = '1000000005' AND x.total_dollars = 45 AND x.payment_count = 2 AND x.top_nature_of_payment = 'Travel and Lodging'"));
    }

    [PostgresFact]
    public async Task EachFileReplacesOnlyItsOwnCategory()
    {
        await Arrange();

        await Import(CmsOpenPaymentsGeneralSource.Instance, "cms-open-payments-general-sample.csv");
        var research = await Import(CmsOpenPaymentsResearchSource.Instance, "cms-open-payments-research-sample.csv");
        await Import(CmsOpenPaymentsOwnershipSource.Instance, "cms-open-payments-ownership-sample.csv");

        Assert.True(research.Finished);
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.provider_industry_payment"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_industry_payment x JOIN public.provider p ON p.id = x.provider_id WHERE p.npi = '1000000001' AND x.category = 2 AND x.total_dollars = 3000 AND x.payment_count = 2 AND x.top_nature_of_payment IS NULL"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_industry_payment x JOIN public.provider p ON p.id = x.provider_id WHERE p.npi = '1000000005' AND x.category = 3 AND x.total_dollars = 75000"));

        // importing a file again replaces its own rows, it does not double them or touch the other categories
        await Import(CmsOpenPaymentsGeneralSource.Instance, "cms-open-payments-general-sample.csv");
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.provider_industry_payment"));
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_industry_payment WHERE category = 1"));
    }
}
