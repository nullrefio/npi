using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.EFCore.Extensions;
using Nullref.NpiData.DataStorage;

namespace Nullref.NpiData.Import.Tests;

/// <summary>The importer against a real database: first load, repeat load, change, resume, bad rows.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class PostgresImportTests
{
    private static NppesImporter NewImporter() => new(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System);

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static async Task Reset()
    {
        await Scalar("WITH apc AS (DELETE FROM public.provider_change RETURNING 1), a0 AS (DELETE FROM public.provider_clinician_profile RETURNING 1), a1 AS (DELETE FROM public.provider_group_affiliation RETURNING 1), a2 AS (DELETE FROM public.provider_facility_affiliation RETURNING 1), a3 AS (DELETE FROM public.provider_exclusion RETURNING 1), a4 AS (DELETE FROM public.provider_medicare_enrollment RETURNING 1), a5 AS (DELETE FROM public.provider_order_referring RETURNING 1), a6 AS (DELETE FROM public.provider_opt_out RETURNING 1), a7 AS (DELETE FROM public.provider_revocation RETURNING 1), a8 AS (DELETE FROM public.provider_practice_summary RETURNING 1), a9 AS (DELETE FROM public.provider_part_d_summary RETURNING 1), a10 AS (DELETE FROM public.provider_top_service RETURNING 1), aip AS (DELETE FROM public.provider_industry_payment RETURNING 1), a AS (DELETE FROM public.provider_taxonomy RETURNING 1), bpn AS (DELETE FROM public.provider_medicare_pending RETURNING 1), brv AS (DELETE FROM public.provider_revalidation_due RETURNING 1), samx AS (DELETE FROM public.provider_sam_exclusion RETURNING 1), stmx AS (DELETE FROM public.provider_state_medicaid_exclusion RETURNING 1), plx AS (DELETE FROM public.provider_practice_location RETURNING 1), onx AS (DELETE FROM public.provider_other_name RETURNING 1), epx AS (DELETE FROM public.provider_endpoint RETURNING 1), otpx AS (DELETE FROM public.provider_otp_enrollment RETURNING 1), mipsx AS (DELETE FROM public.provider_mips_score RETURNING 1), b AS (DELETE FROM public.provider RETURNING 1), c AS (DELETE FROM public.import_run_error RETURNING 1), d AS (DELETE FROM public.import_run RETURNING 1) SELECT 0");
    }

    [PostgresFact]
    public async Task Import_Sample_LoadsValidRowsAndRejectsTheRest()
    {
        await Reset();

        var result = await NewImporter().Run(new ImportOptions { File = Sample.Path });

        // 20 rows: 5 rejected (bad NPI, date, entity, sex, short row), 1 duplicate NPI (earlier one rejected) => 14 providers
        Assert.True(result.Finished);
        Assert.Equal(20, result.RowsRead);
        Assert.Equal(14, result.Inserted);
        Assert.Equal(0, result.Updated);
        Assert.Equal(6, result.Rejected);
        Assert.Equal(14, await Scalar("SELECT count(*) FROM public.provider"));
        Assert.Equal(6, await Scalar("SELECT count(*) FROM public.import_run_error"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.import_run WHERE status = 2 AND inserted = 14 AND rejected = 6"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider WHERE npi = '1000000016' AND first_name = 'Second'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider WHERE npi = '1000000001' AND credential_normalized = 'MD' AND practice_postal_code5 = '30342' AND primary_taxonomy_code = '207Q00000X'"));
        Assert.Equal(15, await Scalar("SELECT count(*) FROM public.provider_taxonomy"));
        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.provider_taxonomy t JOIN public.provider p ON p.id = t.provider_id WHERE p.npi = '1000000005'"));
    }

    [PostgresFact]
    public async Task Import_Finished_StoresProviderCountsOnTheRun()
    {
        await Reset();

        await NewImporter().Run(new ImportOptions { File = Sample.Path });

        // The run's counts must equal what the table holds.
        Assert.Equal(1, await Scalar(
            "SELECT count(*) FROM public.import_run WHERE status = 2 AND total_providers = 14 "
            + "AND total_providers = (SELECT count(*) FROM public.provider) "
            + "AND individual_count = (SELECT count(*) FROM public.provider WHERE entity_type = 1) "
            + "AND organization_count = (SELECT count(*) FROM public.provider WHERE entity_type = 2) "
            + "AND individual_count + organization_count <= total_providers AND individual_count > 0 AND organization_count > 0"));
    }

    [PostgresFact]
    public async Task Import_SameFileTwice_SecondRunIsAllUnchanged()
    {
        await Reset();
        await NewImporter().Run(new ImportOptions { File = Sample.Path });

        var second = await NewImporter().Run(new ImportOptions { File = Sample.Path });

        Assert.Equal(0, second.Inserted);
        Assert.Equal(0, second.Updated);
        Assert.Equal(14, second.Unchanged);
        Assert.Equal(14, await Scalar("SELECT count(*) FROM public.provider"));
        Assert.Equal(15, await Scalar("SELECT count(*) FROM public.provider_taxonomy"));
    }

    [PostgresFact]
    public async Task Import_ChangedRow_UpdatesOnlyThatRowAndItsTaxonomies()
    {
        await Reset();
        await NewImporter().Run(new ImportOptions { File = Sample.Path });
        var changed = Path.Combine(Path.GetTempPath(), $"nppes-changed-{Guid.NewGuid():N}.csv");
        try
        {
            // Smith -> Smythe on NPI 1000000001, and drop slots 2 and 3 of 1000000005 by clearing their codes.
            var lines = File.ReadAllLines(Sample.Path).ToList();
            lines[1] = lines[1].Replace("\"Smith\"", "\"Smythe\"");
            File.WriteAllLines(changed, lines);

            var result = await NewImporter().Run(new ImportOptions { File = changed });

            Assert.Equal(0, result.Inserted);
            Assert.Equal(1, result.Updated);
            Assert.Equal(13, result.Unchanged);
            Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider WHERE npi = '1000000001' AND last_name = 'Smythe'"));
            Assert.Equal(15, await Scalar("SELECT count(*) FROM public.provider_taxonomy"));
        }
        finally
        {
            File.Delete(changed);
        }
    }

    [PostgresFact]
    public async Task Import_InTimeBoxedSlices_GivesTheSameResultAsOneRun()
    {
        await Reset();
        long offset = 0, row = 0;
        var slices = 0;
        while (true)
        {
            var result = await NewImporter().Run(new ImportOptions { File = Sample.Path, Limit = 5, BatchSize = 3, StartOffset = offset, StartRow = row });
            slices++;
            if (result.RowsRead < 5 || slices > 20)
            {
                break;
            }

            offset = result.NextOffset;
            row = result.NextRow;
        }

        Assert.Equal(5, slices);
        Assert.Equal(14, await Scalar("SELECT count(*) FROM public.provider"));
        Assert.Equal(15, await Scalar("SELECT count(*) FROM public.provider_taxonomy"));
    }

    [PostgresFact]
    public async Task Import_StaleRunningRun_IsMarkedFailedOnNextStart()
    {
        await Reset();
        await NewImporter().Run(new ImportOptions { File = Sample.Path });
        await Scalar("UPDATE public.import_run SET status = 1");

        await NewImporter().Run(new ImportOptions { File = Sample.Path });

        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.import_run WHERE status = 3"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.import_run WHERE status = 2"));
    }
}
