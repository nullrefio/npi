using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>The OIG LEIE source (E3.1) against the sample file and a real database.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class OigLeieSourceTests
{
    private static string SamplePath => Path.Combine(AppContext.BaseDirectory, "Samples", "oig-leie-sample.csv");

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

    private static Task<SnapshotImportResult> Import() =>
        new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(OigLeieSource.Instance, new SnapshotImportOptions { File = SamplePath });

    private static SourceHeader Header() =>
        SourceHeader.Resolve(OigLeieSource.Instance.Columns, File.ReadLines(SamplePath).First().Split(',').ToList());

    [Fact]
    public void Header_OfTheSample_Resolves() => Assert.Equal(18, Header().ColumnCount);

    [Theory]
    [InlineData("LASTNAME")]
    [InlineData("FIRSTNAME")]
    [InlineData("UPIN")]
    [InlineData("DOB")]
    [InlineData("ADDRESS")]
    [InlineData("CITY")]
    [InlineData("ZIP")]
    public void NamesDobAndAddress_AreNotReadable(string column)
    {
        var header = Header();
        var row = new SourceRow(1, new string[header.ColumnCount], header, new SourceStats());

        Assert.Throws<InvalidOperationException>(() => row.Raw(column));
    }

    [Fact]
    public void Header_WithoutAnNpiColumn_StopsTheRun() =>
        Assert.Throws<SourceFormatException>(() => SourceHeader.Resolve(OigLeieSource.Instance.Columns, ["LASTNAME", "EXCLTYPE", "EXCLDATE"]));

    [Fact]
    public void Registry_KnowsLeie() => Assert.Same(OigLeieSource.Instance, SourceRegistry.Find("oigleie"));

    [PostgresFact]
    public async Task Import_LinksByExactNpiOnly()
    {
        await Arrange();

        var result = await Import();

        // 9 rows: a short NPI, an impossible date and an SSN-shaped value are rejected; zero, blank and unknown NPIs are unmatched; the last row repeats the first
        Assert.True(result.Finished);
        Assert.Equal(9, result.RowsRead);
        Assert.Equal(3, result.Rejected);
        Assert.Equal(3, result.Unmatched);
        Assert.Equal(2, result.Inserted);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_exclusion"));
        Assert.Equal(2, result.Counters["no_npi"]);

        Assert.Equal(1, await Scalar(
            "SELECT count(*) FROM public.provider_exclusion e JOIN public.provider p ON p.id = e.provider_id WHERE p.npi = '1000000001' "
            + "AND e.exclusion_type_code = '1128b4' AND e.exclusion_date = '2024-03-12' AND e.reinstatement_date IS NULL AND e.waiver_date IS NULL "
            + "AND e.listed_general = 'PHYSICIAN (MD)' AND e.listed_specialty = 'FAMILY PRACTICE'"));
        Assert.Equal(1, await Scalar(
            "SELECT count(*) FROM public.provider_exclusion e JOIN public.provider p ON p.id = e.provider_id WHERE p.npi = '1000000005' "
            + "AND e.exclusion_type_code = '1128a1' AND e.reinstatement_date = '2023-06-01'"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM stage.leie_row WHERE listed_general LIKE '123%'"));
        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.import_run_error e JOIN public.import_run r ON r.id = e.import_run_id WHERE r.file_kind = 7"));
    }

    [PostgresFact]
    public async Task Import_RunTwice_IsIdempotent()
    {
        await Arrange();
        await Import();

        var second = await Import();

        Assert.True(second.Finished);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_exclusion"));
    }
}
