using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>The SAM.gov exclusions source (X4.1) against the sample file and a real database.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class GsaSamExclusionsSourceTests
{
    private static string SamplePath => Path.Combine(AppContext.BaseDirectory, "Samples", "gsa-sam-exclusions-sample.csv");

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

    private static Task<SnapshotImportResult> Import(string? file = null) =>
        new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(GsaSamExclusionsSource.Instance, new SnapshotImportOptions { File = file ?? SamplePath });

    private static SourceHeader Header() =>
        SourceHeader.Resolve(GsaSamExclusionsSource.Instance.Columns, File.ReadLines(SamplePath).First().Split(',').ToList());

    [Fact]
    public void Header_OfTheSample_Resolves() => Assert.Equal(31, Header().ColumnCount);

    [Theory]
    [InlineData("Name")]
    [InlineData("First")]
    [InlineData("Last")]
    [InlineData("Address 1")]
    [InlineData("City")]
    [InlineData("Zip Code")]
    [InlineData("Unique Entity ID")]
    [InlineData("CAGE")]
    [InlineData("Additional Comments")]
    [InlineData("Cross-Reference")]
    public void NamesAddressesAndFreeText_AreNotReadable(string column)
    {
        var header = Header();
        var row = new SourceRow(1, new string[header.ColumnCount], header, new SourceStats());

        Assert.Throws<InvalidOperationException>(() => row.Raw(column));
    }

    [Fact]
    public void Header_WithoutAnNpiColumn_StopsTheRun() =>
        Assert.Throws<SourceFormatException>(() => SourceHeader.Resolve(GsaSamExclusionsSource.Instance.Columns, ["Classification", "SAM Number", "Active Date", "Termination Date"]));

    [Fact]
    public void Registry_KnowsSam() => Assert.Same(GsaSamExclusionsSource.Instance, SourceRegistry.Find("GsaSamExclusions"));

    [PostgresFact]
    public async Task Import_LinksByExactNpiOnlyAndKeepsListingsAsPublished()
    {
        await Arrange();

        var result = await Import();

        // 11 rows: a short NPI, an empty classification and an impossible date are rejected; zero and blank NPIs are counted and not staged;
        // an NPI that NPPES does not have is unmatched; rows 3 and 4 are the same listing under two SAM numbers and both are kept
        Assert.True(result.Finished);
        Assert.Equal(11, result.RowsRead);
        Assert.Equal(3, result.Rejected);
        Assert.Equal(1, result.Unmatched);
        Assert.Equal(5, result.Inserted);
        Assert.Equal(2, result.Counters["no_npi"]);
        Assert.Equal(5, await Scalar("SELECT count(*) FROM public.provider_sam_exclusion"));

        Assert.Equal(1, await Scalar(
            "SELECT count(*) FROM public.provider_sam_exclusion e JOIN public.provider p ON p.id = e.provider_id WHERE p.npi = '1000000001' AND e.excluding_agency = 'HHS' "
            + "AND e.classification = 'Individual' AND e.exclusion_program = 'Reciprocal' AND e.exclusion_type = 'Prohibition/Restriction' AND e.is_indefinite AND e.termination_date IS NULL "
            + "AND e.active_date = '2020-05-01' AND e.created_in_sam_date = '2020-05-02' AND e.sam_number = '00000000-0000-4000-8000-000000000001'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_sam_exclusion e JOIN public.provider p ON p.id = e.provider_id WHERE p.npi = '1000000001' AND e.excluding_agency = 'OPM'"));
        Assert.Equal(2, await Scalar(
            "SELECT count(*) FROM public.provider_sam_exclusion e JOIN public.provider p ON p.id = e.provider_id WHERE p.npi = '1000000005' AND NOT e.is_indefinite AND e.termination_date = '2030-01-01'"));
        Assert.Equal(1, await Scalar(
            "SELECT count(*) FROM public.provider_sam_exclusion e JOIN public.provider p ON p.id = e.provider_id WHERE p.npi = '1000000016' AND e.classification = 'Firm' AND e.active_date IS NULL AND e.excluding_agency IS NULL"));
    }

    [PostgresFact]
    public async Task Import_RunTwice_IsIdempotent()
    {
        await Arrange();
        await Import();

        var second = await Import();

        Assert.True(second.Finished);
        Assert.Equal(5, await Scalar("SELECT count(*) FROM public.provider_sam_exclusion"));
    }

    [PostgresFact]
    public async Task Import_WritesChangeEventsForNewAndRemovedListings()
    {
        await Arrange();
        await Import();
        var first = await Scalar("SELECT count(*) FROM public.provider_change WHERE summary COLLATE \"C\" LIKE 'SAM exclusion listed%'");

        var trimmed = Path.Combine(Path.GetTempPath(), $"gsa-sam-{Guid.NewGuid():N}.csv");
        try
        {
            // keep the header and the first listing only: the other four are removed
            File.WriteAllLines(trimmed, File.ReadLines(SamplePath).Take(2));
            await Import(trimmed);
        }
        finally
        {
            File.Delete(trimmed);
        }

        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.provider_change WHERE summary COLLATE \"C\" LIKE 'SAM exclusion no longer listed%'"));
        Assert.Equal(first, await Scalar("SELECT count(*) FROM public.provider_change WHERE summary COLLATE \"C\" LIKE 'SAM exclusion listed%'"));
    }
}
