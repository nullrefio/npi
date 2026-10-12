using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>Change events from the exclusion, revocation and opt-out snapshots (plan W3.2): none for the first load, diffs afterwards.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class SnapshotChangeTests
{
    private static string Sample(string name) => Path.Combine(AppContext.BaseDirectory, "Samples", name);

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static async Task Arrange()
    {
        await Scalar("WITH apc AS (DELETE FROM public.provider_change RETURNING 1), a3 AS (DELETE FROM public.provider_exclusion RETURNING 1), a6 AS (DELETE FROM public.provider_opt_out RETURNING 1), a7 AS (DELETE FROM public.provider_revocation RETURNING 1), a AS (DELETE FROM public.provider_taxonomy RETURNING 1), bpn AS (DELETE FROM public.provider_medicare_pending RETURNING 1), brv AS (DELETE FROM public.provider_revalidation_due RETURNING 1), samx AS (DELETE FROM public.provider_sam_exclusion RETURNING 1), stmx AS (DELETE FROM public.provider_state_medicaid_exclusion RETURNING 1), plx AS (DELETE FROM public.provider_practice_location RETURNING 1), onx AS (DELETE FROM public.provider_other_name RETURNING 1), epx AS (DELETE FROM public.provider_endpoint RETURNING 1), otpx AS (DELETE FROM public.provider_otp_enrollment RETURNING 1), mipsx AS (DELETE FROM public.provider_mips_score RETURNING 1), b AS (DELETE FROM public.provider RETURNING 1), c AS (DELETE FROM public.import_run_error RETURNING 1), d AS (DELETE FROM public.import_run RETURNING 1) SELECT 0");
        await new NppesImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(new ImportOptions { File = Nullref.NpiData.Import.Tests.Sample.Path });
    }

    private static Task<SnapshotImportResult> Import(ISnapshotImportSource source, string file) =>
        new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(source, new SnapshotImportOptions { File = file });

    private static string Variant(string sample, Func<List<string>, List<string>> edit)
    {
        var path = Path.Combine(Path.GetTempPath(), $"snapshot-change-{Guid.NewGuid():N}.csv");
        File.WriteAllLines(path, edit(File.ReadAllLines(Sample(sample)).ToList()));
        return path;
    }

    [PostgresFact]
    public async Task Exclusions_FirstLoadWritesNone_SecondLoadWritesAddedAndRemoved()
    {
        await Arrange();
        await Import(OigLeieSource.Instance, Sample("oig-leie-sample.csv"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.provider_change"));

        // Drop NPI 1000000001's two rows (the second is a repeat of the first) and list NPI 1000000004 instead.
        var changed = Variant("oig-leie-sample.csv", lines =>
        {
            var kept = lines.Where(x => !x.Contains(",1000000001,")).ToList();
            kept.Add("EXAMPLE,NINE,,,PHYSICIAN (MD),,,1000000004,19700101,9 TEST ST,ATLANTA,GA,30303,1128b4,20250101,00000000,00000000,");
            return kept;
        });
        try
        {
            await Import(OigLeieSource.Instance, changed);

            Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_change"));
            Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_change WHERE change_type = 9 AND npi = '1000000004' AND summary COLLATE \"C\" LIKE '%1128b4%2025-01-01%'"));
            Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_change WHERE change_type = 10 AND npi = '1000000001'"));

            await Import(OigLeieSource.Instance, changed);
            Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_change"));
        }
        finally
        {
            File.Delete(changed);
        }
    }

    [PostgresFact]
    public async Task Exclusion_RollsBackWithTheSnapshotWhenTheImportFails()
    {
        await Arrange();
        await Import(OigLeieSource.Instance, Sample("oig-leie-sample.csv"));

        // A failed run leaves the previous snapshot; events are written in the same transaction, so there are none.
        var missing = Path.Combine(Path.GetTempPath(), $"nope-{Guid.NewGuid():N}.csv");
        await Assert.ThrowsAnyAsync<Exception>(() => Import(OigLeieSource.Instance, missing));

        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.provider_change"));
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_exclusion"));
    }

    [PostgresFact]
    public async Task Revocations_NewRevocationIsReported()
    {
        await Arrange();
        await Import(CmsRevokedSource.Instance, Sample("cms-revoked-sample.csv"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.provider_change"));

        var changed = Variant("cms-revoked-sample.csv", lines =>
        {
            lines.Add("1000000004,02/01/2025,C,Noncompliance,02/01/2030");
            return lines;
        });
        try
        {
            await Import(CmsRevokedSource.Instance, changed);

            Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_change"));
            Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_change WHERE change_type = 11 AND npi = '1000000004' AND summary COLLATE \"C\" LIKE '%2025-02-01%'"));
        }
        finally
        {
            File.Delete(changed);
        }
    }

    [PostgresFact]
    public async Task OptOuts_NewAndEndedAreReported()
    {
        await Arrange();
        await Import(CmsOptOutSource.Instance, Sample("cms-opt-out-sample.csv"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.provider_change"));

        // NPI 1000000005 gets an end date; NPI 1000000004 opts out.
        var changed = Variant("cms-opt-out-sample.csv", lines =>
        {
            var i = lines.FindIndex(x => x.Contains(",1000000005,"));
            lines[i] = lines[i].Replace("2022-02-01,,", "2022-02-01,12/31/2026,");
            lines.Add("EXAMPLE,SIX,1000000004,Psychiatry,03/01/2025,,6 TEST ST,,ATLANTA,GA,30303,Y");
            return lines;
        });
        try
        {
            await Import(CmsOptOutSource.Instance, changed);

            Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_change WHERE change_type = 12 AND npi = '1000000004'"));
            Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_change WHERE change_type = 13 AND npi = '1000000005' AND summary COLLATE \"C\" LIKE '%2026-12-31%'"));
            Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_change"));
        }
        finally
        {
            File.Delete(changed);
        }
    }

    [PostgresFact]
    public async Task LimitedRun_WritesNoEvents()
    {
        await Arrange();
        await Import(OigLeieSource.Instance, Sample("oig-leie-sample.csv"));

        await new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System)
            .Run(OigLeieSource.Instance, new SnapshotImportOptions { File = Sample("oig-leie-sample.csv"), Limit = 1 });

        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.provider_change"));
    }

    [PostgresFact]
    public async Task MassChange_IsRefusedBeforeCommit_ThenAcceptedWithTheFlag()
    {
        await Arrange();
        await Import(OigLeieSource.Instance, Sample("oig-leie-sample.csv"));
        var importer = new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System);

        // Drop every matched listing: 2 removals against 2 matched providers is far over 5%.
        var emptied = Variant("oig-leie-sample.csv", lines => lines.Take(1).ToList());
        try
        {
            var refused = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                importer.Run(OigLeieSource.Instance, new SnapshotImportOptions { File = emptied, MassChangeFloor = 0 }));
            Assert.Contains("--AcceptMassChange", refused.Message);
            Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_exclusion"));
            Assert.Equal(0, await Scalar("SELECT count(*) FROM public.provider_change"));
            Assert.Equal(1, await Scalar("SELECT count(*) FROM public.import_run WHERE file_kind = 7 AND status = 3"));

            await importer.Run(OigLeieSource.Instance, new SnapshotImportOptions { File = emptied, MassChangeFloor = 0, AcceptMassChange = true });
            Assert.Equal(0, await Scalar("SELECT count(*) FROM public.provider_exclusion"));
            Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_change WHERE change_type = 10"));
        }
        finally
        {
            File.Delete(emptied);
        }
    }

    [PostgresFact]
    public async Task PendingEnrollment_FirstLoadWritesNone_ThenAddedAndClearedForItsOwnFileOnly()
    {
        await Arrange();
        await Import(CmsPendingPhysicianSource.Instance, Sample("cms-pending-physician-sample.csv"));
        await Import(CmsPendingNonPhysicianSource.Instance, Sample("cms-pending-non-physician-sample.csv"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.provider_change"));

        // Physician file: 1000000001 stays, 1000000005 is gone, 1000000004 is new. The non-physician rows of 1000000001 and 1000000006 are not touched.
        var changed = Variant("cms-pending-physician-sample.csv", lines =>
        {
            var kept = lines.Where(x => !x.StartsWith("1000000005", StringComparison.Ordinal) && !x.StartsWith("1999999999", StringComparison.Ordinal)).ToList();
            kept.Add("1000000004,EXAMPLE,FIVE");
            return kept;
        });
        try
        {
            await Import(CmsPendingPhysicianSource.Instance, changed);

            Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_change"));
            Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_change WHERE change_type = 15 AND npi = '1000000004' AND summary COLLATE \"C\" LIKE '%physician file%'"));
            Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_change WHERE change_type = 16 AND npi = '1000000005'"));
            Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_medicare_pending WHERE category = 1"));
            Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_medicare_pending WHERE category = 2"));

            await Import(CmsPendingPhysicianSource.Instance, changed);
            Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_change"));
        }
        finally
        {
            File.Delete(changed);
        }
    }
}
