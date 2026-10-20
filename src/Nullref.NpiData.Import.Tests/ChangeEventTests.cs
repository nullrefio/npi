using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Nullref.NpiData.Import.Tests;

/// <summary>Change events written by the NPPES importer (plan W3): none for the baseline load, one per changed field group afterwards.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class ChangeEventTests
{
    private static NppesImporter NewImporter() => new(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System);

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static Task Reset() => Scalar("WITH apc AS (DELETE FROM public.provider_change RETURNING 1), a AS (DELETE FROM public.provider_taxonomy RETURNING 1), bpn AS (DELETE FROM public.provider_medicare_pending RETURNING 1), brv AS (DELETE FROM public.provider_revalidation_due RETURNING 1), samx AS (DELETE FROM public.provider_sam_exclusion RETURNING 1), stmx AS (DELETE FROM public.provider_state_medicaid_exclusion RETURNING 1), plx AS (DELETE FROM public.provider_practice_location RETURNING 1), onx AS (DELETE FROM public.provider_other_name RETURNING 1), epx AS (DELETE FROM public.provider_endpoint RETURNING 1), otpx AS (DELETE FROM public.provider_otp_enrollment RETURNING 1), mipsx AS (DELETE FROM public.provider_mips_score RETURNING 1), b AS (DELETE FROM public.provider RETURNING 1), c AS (DELETE FROM public.import_run_error RETURNING 1), d AS (DELETE FROM public.import_run RETURNING 1) SELECT 0");

    private static string Variant(Func<string, string> edit)
    {
        var path = Path.Combine(Path.GetTempPath(), $"nppes-change-{Guid.NewGuid():N}.csv");
        File.WriteAllText(path, edit(File.ReadAllText(Sample.Path)));
        return path;
    }

    [PostgresFact]
    public async Task FirstFullLoad_WritesNoEvents()
    {
        await Reset();

        await NewImporter().Run(new ImportOptions { File = Sample.Path });

        Assert.Equal(14, await Scalar("SELECT count(*) FROM public.provider"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.provider_change"));
    }

    [PostgresFact]
    public async Task SecondLoad_NameChange_WritesOneEventAndRepeatWritesNone()
    {
        await Reset();
        await NewImporter().Run(new ImportOptions { File = Sample.Path });
        var changed = Variant(x => { var i = x.IndexOf("\"Smith\"", StringComparison.Ordinal); return x[..i] + "\"Smythe\"" + x[(i + 7)..]; });
        try
        {
            await NewImporter().Run(new ImportOptions { File = changed });

            Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_change"));
            Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_change WHERE npi = '1000000001' AND change_type = 4 AND summary COLLATE \"C\" LIKE '%Smythe%' AND import_run_id IS NOT NULL"));

            await NewImporter().Run(new ImportOptions { File = changed });
            Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_change"));
        }
        finally
        {
            File.Delete(changed);
        }
    }

    [PostgresFact]
    public async Task SecondLoad_NewAndPracticeMove_AreReported()
    {
        await Reset();
        await NewImporter().Run(new ImportOptions { File = Sample.Path });
        var changed = Variant(x => x.Replace("\"Atlanta\"", "\"Decatur\""));
        try
        {
            await NewImporter().Run(new ImportOptions { File = changed });

            Assert.True(await Scalar("SELECT count(*) FROM public.provider_change WHERE change_type = 5 AND summary COLLATE \"C\" LIKE '%Decatur%'") >= 1);
            Assert.Equal(0, await Scalar("SELECT count(*) FROM public.provider_change WHERE change_type = 1"));
        }
        finally
        {
            File.Delete(changed);
        }
    }

    [PostgresFact]
    public async Task SlicedFirstLoad_WritesNoEventsInAnySlice()
    {
        await Reset();
        long offset = 0, row = 0;
        for (var slices = 0; slices < 20; slices++)
        {
            var result = await NewImporter().Run(new ImportOptions { File = Sample.Path, Limit = 5, BatchSize = 3, StartOffset = offset, StartRow = row });
            if (result.RowsRead < 5)
            {
                break;
            }

            offset = result.NextOffset;
            row = result.NextRow;
        }

        Assert.Equal(14, await Scalar("SELECT count(*) FROM public.provider"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.provider_change"));
    }

    [PostgresFact]
    public async Task Import_PrunesEventsOlderThanTwentyFourMonths()
    {
        await Reset();
        await NewImporter().Run(new ImportOptions { File = Sample.Path });
        await Scalar("INSERT INTO public.provider_change (id, provider_id, npi, change_type, import_run_id, detected_timestamp, summary, created_by, created_timestamp, modified_by, modified_timestamp) "
            + "SELECT gen_random_uuid(), p.id, p.npi, 4, (SELECT id FROM public.import_run LIMIT 1), now() - interval '25 months', 'old', 'x', now(), 'x', now() FROM public.provider p WHERE p.npi = '1000000001' "
            + "UNION ALL SELECT gen_random_uuid(), p.id, p.npi, 4, (SELECT id FROM public.import_run LIMIT 1), now() - interval '23 months', 'recent', 'x', now(), 'x', now() FROM public.provider p WHERE p.npi = '1000000001'");

        await NewImporter().Run(new ImportOptions { File = Sample.Path });

        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_change"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_change WHERE summary = 'recent'"));
    }

    private static Task ClearStage() => Scalar("WITH s AS (DELETE FROM stage.provider RETURNING 1), t AS (DELETE FROM stage.provider_taxonomy RETURNING 1) SELECT 0");

    [PostgresFact]
    public async Task Reload_OfUnchangedFile_SendsNoRowsButCountsThemUnchanged()
    {
        await Reset();
        await NewImporter().Run(new ImportOptions { File = Sample.Path });
        await ClearStage();

        var result = await NewImporter().Run(new ImportOptions { File = Sample.Path });

        Assert.Equal(14, result.Unchanged);
        Assert.Equal(0, result.Inserted + result.Updated);
        Assert.Equal(0, await Scalar("SELECT count(*) FROM stage.provider"));
        Assert.Equal(14, await Scalar("SELECT count(*) FROM public.provider"));
    }

    [PostgresFact]
    public async Task Reload_WithOneChangedRow_SendsAndUpdatesOnlyThatRow()
    {
        await Reset();
        await NewImporter().Run(new ImportOptions { File = Sample.Path });
        await ClearStage();
        var changed = Variant(x => { var i = x.IndexOf("\"Smith\"", StringComparison.Ordinal); return x[..i] + "\"Smythe\"" + x[(i + 7)..]; });
        try
        {
            var result = await NewImporter().Run(new ImportOptions { File = changed });

            Assert.Equal(1, result.Updated);
            Assert.Equal(13, result.Unchanged);
            Assert.Equal(1, await Scalar("SELECT count(*) FROM stage.provider"));
            Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider WHERE last_name = 'Smythe'"));
        }
        finally
        {
            File.Delete(changed);
        }
    }

    [PostgresFact]
    public async Task Reload_WithSkipUnchangedOff_SendsEveryRowAsBefore()
    {
        await Reset();
        await NewImporter().Run(new ImportOptions { File = Sample.Path });
        await ClearStage();

        var result = await NewImporter().Run(new ImportOptions { File = Sample.Path, SkipUnchangedBeforeSending = false });

        Assert.Equal(14, result.Unchanged);
        Assert.Equal(14, await Scalar("SELECT count(*) FROM stage.provider"));
    }
}
