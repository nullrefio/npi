using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>The snapshot importer against a real database: replace, unmatched, idempotence, rollback, bookkeeping.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class SnapshotImporterTests
{
    private static string SamplePath(string name) => Path.Combine(AppContext.BaseDirectory, "Samples", name);

    private static SnapshotImporter NewImporter() => new(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System);

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    /// <summary>Loads the NPPES sample (providers 1000000001, 1000000005, 1000000016 among them) and creates the scratch target table.</summary>
    private static async Task Arrange()
    {
        await Scalar("WITH apc AS (DELETE FROM public.provider_change RETURNING 1), a0 AS (DELETE FROM public.provider_clinician_profile RETURNING 1), a1 AS (DELETE FROM public.provider_group_affiliation RETURNING 1), a2 AS (DELETE FROM public.provider_facility_affiliation RETURNING 1), a3 AS (DELETE FROM public.provider_exclusion RETURNING 1), a4 AS (DELETE FROM public.provider_medicare_enrollment RETURNING 1), a5 AS (DELETE FROM public.provider_order_referring RETURNING 1), a6 AS (DELETE FROM public.provider_opt_out RETURNING 1), a7 AS (DELETE FROM public.provider_revocation RETURNING 1), a8 AS (DELETE FROM public.provider_practice_summary RETURNING 1), a9 AS (DELETE FROM public.provider_part_d_summary RETURNING 1), a10 AS (DELETE FROM public.provider_top_service RETURNING 1), aip AS (DELETE FROM public.provider_industry_payment RETURNING 1), a AS (DELETE FROM public.provider_taxonomy RETURNING 1), bpn AS (DELETE FROM public.provider_medicare_pending RETURNING 1), brv AS (DELETE FROM public.provider_revalidation_due RETURNING 1), samx AS (DELETE FROM public.provider_sam_exclusion RETURNING 1), stmx AS (DELETE FROM public.provider_state_medicaid_exclusion RETURNING 1), plx AS (DELETE FROM public.provider_practice_location RETURNING 1), onx AS (DELETE FROM public.provider_other_name RETURNING 1), epx AS (DELETE FROM public.provider_endpoint RETURNING 1), otpx AS (DELETE FROM public.provider_otp_enrollment RETURNING 1), mipsx AS (DELETE FROM public.provider_mips_score RETURNING 1), b AS (DELETE FROM public.provider RETURNING 1), c AS (DELETE FROM public.import_run_error RETURNING 1), d AS (DELETE FROM public.import_run RETURNING 1) SELECT 0");
        await Scalar("CREATE TABLE IF NOT EXISTS public.stub_item (provider_id uuid NOT NULL, label text); SELECT 0");
        await Scalar("DELETE FROM public.stub_item; SELECT 0");
        await new NppesImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(new ImportOptions { File = Sample.Path });
    }

    [PostgresFact]
    public async Task Import_Stub_ReplacesTheSnapshotAndCountsUnmatchedAndRejected()
    {
        await Arrange();

        var result = await NewImporter().Run(new StubSource(), new SnapshotImportOptions
        {
            File = SamplePath("stub-sample.csv"),
            SourceAsOfDate = new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc),
            SourceDataYear = 2025,
        });

        // 8 rows: 3 rejected (bad NPI, SSN-shaped label, bad date); of the 5 staged, 1999999999 is not a provider
        Assert.True(result.Finished);
        Assert.Equal(8, result.RowsRead);
        Assert.Equal(3, result.Rejected);
        Assert.Equal(1, result.Unmatched);
        Assert.Equal(4, result.Inserted);
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.stub_item"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM stage.stub_item WHERE npi = '1999999999'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.stub_item i JOIN public.provider p ON p.id = i.provider_id WHERE p.npi = '1000000005' AND i.label = 'Bravo'"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.stub_item WHERE label LIKE '123%'"));

        // bookkeeping on the run row (file kind 7 = OigLeie, the kind the stub claims)
        Assert.Equal(1, await Scalar(
            "SELECT count(*) FROM public.import_run WHERE file_kind = 7 AND status = 2 AND rows_read = 8 AND inserted = 4 AND unmatched = 1 AND rejected = 3 "
            + "AND source_data_year = 2025 AND source_as_of_date = '2026-09-01' AND source_url = 'https://example.test/stub' AND file_name = 'stub-sample.csv'"));
        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.import_run_error e JOIN public.import_run r ON r.id = e.import_run_id WHERE r.file_kind = 7"));
    }

    [PostgresFact]
    public async Task Import_Stub_RunTwice_IsIdempotent()
    {
        await Arrange();
        var options = new SnapshotImportOptions { File = SamplePath("stub-sample.csv") };

        await NewImporter().Run(new StubSource(), options);
        await NewImporter().Run(new StubSource(), options);

        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.stub_item"));
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.import_run WHERE file_kind = 7 AND status = 2"));
    }

    [PostgresFact]
    public async Task Import_Stub_ReplacesRowsFromAnEarlierSnapshot()
    {
        await Arrange();
        await Scalar("INSERT INTO public.stub_item (provider_id, label) SELECT id, 'old' FROM public.provider LIMIT 5; SELECT 0");

        await NewImporter().Run(new StubSource(), new SnapshotImportOptions { File = SamplePath("stub-sample.csv") });

        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.stub_item WHERE label = 'old'"));
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.stub_item"));
    }

    [PostgresFact]
    public async Task Import_Stub_MergeFailure_RollsBackAndKeepsThePreviousSnapshot()
    {
        await Arrange();
        await NewImporter().Run(new StubSource(), new SnapshotImportOptions { File = SamplePath("stub-sample.csv") });
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.stub_item"));

        await Assert.ThrowsAnyAsync<Exception>(() => NewImporter().Run(new StubSource { FailMerge = true }, new SnapshotImportOptions { File = SamplePath("stub-sample.csv") }));

        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.stub_item"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.import_run WHERE file_kind = 7 AND status = 3"));
    }

    [PostgresFact]
    public async Task Import_Stub_DryRun_TouchesNothing()
    {
        await Arrange();

        var result = await NewImporter().Run(new StubSource(), new SnapshotImportOptions { File = SamplePath("stub-sample.csv"), DryRun = true });

        Assert.Equal(8, result.RowsRead);
        Assert.Equal(3, result.Rejected);
        Assert.Equal(5, result.StageCounts["stub_item"]);
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.stub_item"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.import_run WHERE file_kind = 7"));
    }

    [PostgresFact]
    public async Task Import_Stub_Limit_StopsEarlyAndSaysSo()
    {
        await Arrange();

        var result = await NewImporter().Run(new StubSource(), new SnapshotImportOptions { File = SamplePath("stub-sample.csv"), Limit = 2 });

        Assert.False(result.Finished);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.stub_item"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.import_run WHERE file_kind = 7 AND message COLLATE \"C\" LIKE 'Stopped early%'"));
    }

    [PostgresFact]
    public async Task Import_Stub_WrongHeader_FailsBeforeCreatingARun()
    {
        await Arrange();
        var path = Path.Combine(Path.GetTempPath(), $"stub-{Guid.NewGuid():N}.csv");
        await File.WriteAllTextAsync(path, "NPI,LABEL\n1000000001,x\n");
        try
        {
            await Assert.ThrowsAsync<SourceFormatException>(() => NewImporter().Run(new StubSource(), new SnapshotImportOptions { File = path }));
            Assert.Equal(0, await Scalar("SELECT count(*) FROM public.import_run WHERE file_kind = 7"));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
