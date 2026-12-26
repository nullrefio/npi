using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>The state Medicaid list sources (X4.2) against sample files and a real database.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class StateMedicaidSourcesTests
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
        new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System)
            .Run(source, new SnapshotImportOptions { File = SamplePath(sample) });

    private static string Rows(string state, string npi) =>
        $"SELECT count(*) FROM public.provider_state_medicaid_exclusion e JOIN public.provider p ON p.id = e.provider_id WHERE e.state_code = '{state}' AND p.npi = '{npi}'";

    public static TheoryData<ISnapshotImportSource, string> Samples => new()
    {
        { StateMedicaidNySource.Instance, "state-medicaid-ny-sample.txt" },
        { StateMedicaidAzSource.Instance, "state-medicaid-az-sample.csv" },
        { StateMedicaidIaSource.Instance, "state-medicaid-ia-sample.csv" },
        { StateMedicaidMaSource.Instance, "state-medicaid-ma-sample.csv" },
        { StateMedicaidMdSource.Instance, "state-medicaid-md-sample.csv" },
    };

    [Theory]
    [MemberData(nameof(Samples))]
    public void Header_OfTheSample_Resolves(ISnapshotImportSource source, string sample)
    {
        var first = File.ReadLines(SamplePath(sample)).First().Split(source.Delimiter).ToList();

        Assert.Equal(first.Count, SourceHeader.Resolve(source.Columns, first).ColumnCount);
        Assert.Equal(ImportFileKindConstants.StateMedicaidExclusion, source.Kind);
    }

    [Theory]
    [InlineData("StateMedicaidNy", "PROVIDER_NAME")]
    [InlineData("StateMedicaidNy", "LICENSE_NUMBER")]
    [InlineData("StateMedicaidAz", "Provider Name")]
    [InlineData("StateMedicaidIa", "Last Name")]
    [InlineData("StateMedicaidIa", "State License Number")]
    [InlineData("StateMedicaidMa", "Provider Name")]
    [InlineData("StateMedicaidMa", "Unique ID")]
    [InlineData("StateMedicaidMd", "ADDRESS")]
    [InlineData("StateMedicaidMd", "LICENSE NO")]
    public void NamesAddressesAndLicenceNumbers_AreNotReadable(string sourceName, string column)
    {
        var source = (ISnapshotImportSource)SourceRegistry.Find(sourceName)!;
        var header = SourceHeader.Resolve(source.Columns, source.Columns.Expected.ToList());
        var row = new SourceRow(1, new string[header.ColumnCount], header, new SourceStats());

        Assert.Throws<InvalidOperationException>(() => row.Raw(column));
    }

    [Fact]
    public void NpiTokens_KeepOnlyTenDigitValuesAndNeverTheOthers()
    {
        var stats = new SourceStats();

        var tokens = StateMedicaidSource.NpiTokens("1000000001; 1000000005 , 123456789 / SSN 1000000001 0000000000", stats);

        Assert.Equal(["1000000001", "1000000005"], tokens);
        Assert.Equal(3, stats.Counters["npi_token_unusable"]);
        Assert.Empty(StateMedicaidSource.NpiTokens(null, stats));
    }

    [PostgresFact]
    public async Task Ny_StoresMatchedNpisAndCountsTheRest()
    {
        await Arrange();

        var result = await Import(StateMedicaidNySource.Instance, "state-medicaid-ny-sample.txt");

        Assert.True(result.Finished);
        Assert.Equal(6, result.RowsRead);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(1, result.Unmatched);
        Assert.Equal(2, result.Counters["no_npi"]);
        Assert.Equal(1, result.Counters["npi_token_unusable"]);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_state_medicaid_exclusion"));
        Assert.Equal(1, await Scalar(Rows("NY", "1000000001") + " AND e.list_name = 'NYS Medicaid Exclusion List' AND e.action_text IS NULL AND e.effective_date = '2024-03-12' AND e.end_date IS NULL"));
        Assert.Equal(1, await Scalar(Rows("NY", "1000000005") + " AND e.effective_date = '2019-01-05'"));
    }

    [PostgresFact]
    public async Task Az_SplitsNpiCellsAndReadsEndDatesAndPermanent()
    {
        await Arrange();

        var result = await Import(StateMedicaidAzSource.Instance, "state-medicaid-az-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(0, result.Rejected);
        Assert.Equal(1, result.Unmatched);
        Assert.Equal(2, result.Counters["no_npi"]);
        Assert.Equal(2, result.Counters["npi_token_unusable"]);
        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.provider_state_medicaid_exclusion"));
        Assert.Equal(1, await Scalar(Rows("AZ", "1000000001") + " AND e.end_date IS NULL"));
        Assert.Equal(1, await Scalar(Rows("AZ", "1000000005") + " AND e.end_date = '2030-01-05'"));
        Assert.Equal(1, await Scalar(Rows("AZ", "1000000016") + " AND e.end_date IS NULL AND e.effective_date = '2021-05-05'"));
    }

    [PostgresFact]
    public async Task Ia_KeepsTheStatesSanctionTextAndDropsProviderIdsAndBadDates()
    {
        await Arrange();

        var result = await Import(StateMedicaidIaSource.Instance, "state-medicaid-ia-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(1, result.Counters["no_npi"]);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_state_medicaid_exclusion"));
        Assert.Equal(1, await Scalar(Rows("IA", "1000000001") + " AND e.action_text = 'Participation Suspension' AND e.end_date IS NULL"));
        Assert.Equal(1, await Scalar(Rows("IA", "1000000005") + " AND e.action_text = 'Termination' AND e.end_date = '2027-02-02'"));
    }

    [PostgresFact]
    public async Task Ma_And_Md_StoreTheirActionTextAndSecondNpisOfACell()
    {
        await Arrange();

        var ma = await Import(StateMedicaidMaSource.Instance, "state-medicaid-ma-sample.csv");
        var md = await Import(StateMedicaidMdSource.Instance, "state-medicaid-md-sample.csv");

        Assert.True(ma.Finished && md.Finished);
        Assert.Equal(1, ma.Counters["npi_token_unusable"]);
        Assert.Equal(1, md.Counters["no_npi"]);
        Assert.Equal(1, await Scalar(Rows("MA", "1000000001") + " AND e.action_text = 'LICENSE REVOKED BY LICENSING BOARD' AND e.effective_date = '2024-03-12'"));
        Assert.Equal(1, await Scalar(Rows("MD", "1000000005") + " AND e.action_text = 'HHS'"));
        Assert.Equal(1, await Scalar(Rows("MD", "1000000016") + " AND e.action_text = 'HHS'"));
        Assert.Equal(5, await Scalar("SELECT count(*) FROM public.provider_state_medicaid_exclusion"));
    }

    [PostgresFact]
    public async Task ARunReplacesOnlyItsOwnState()
    {
        await Arrange();
        await Import(StateMedicaidNySource.Instance, "state-medicaid-ny-sample.txt");
        await Import(StateMedicaidAzSource.Instance, "state-medicaid-az-sample.csv");

        var again = await Import(StateMedicaidNySource.Instance, "state-medicaid-ny-sample.txt");

        Assert.True(again.Finished);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_state_medicaid_exclusion WHERE state_code = 'NY'"));
        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.provider_state_medicaid_exclusion WHERE state_code = 'AZ'"));
    }
}
