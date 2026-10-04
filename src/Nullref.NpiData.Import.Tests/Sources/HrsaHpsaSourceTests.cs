using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>The HRSA HPSA source (E6.3) against the sample file and a real database.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class HrsaHpsaSourceTests
{
    private static string SamplePath => Path.Combine(AppContext.BaseDirectory, "Samples", "hrsa-hpsa-sample.csv");

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static Task<SnapshotImportResult> Import() =>
        new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(HrsaHpsaSource.Instance, new SnapshotImportOptions { File = SamplePath });

    [Fact]
    public void Registry_KnowsTheSource() => Assert.Same(HrsaHpsaSource.Instance, SourceRegistry.Find("hrsahpsa"));

    [PostgresFact]
    public async Task Import_StoresDesignationsAndSkipsWithdrawn()
    {
        await Scalar("WITH a AS (DELETE FROM public.shortage_area RETURNING 1), b AS (DELETE FROM public.import_run_error WHERE import_run_id IN (SELECT id FROM public.import_run WHERE file_kind = 16) RETURNING 1), c AS (DELETE FROM public.import_run WHERE file_kind = 16 RETURNING 1) SELECT 0");

        var result = await Import();

        // 10 rows: one withdrawn, one without county (both skipped), one bad discipline (rejected), the repeated Multi County/13121 row collapses
        Assert.True(result.Finished);
        Assert.Equal(10, result.RowsRead);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(1, result.Counters["withdrawn"]);
        Assert.Equal(1, result.Counters["no_county"]);
        Assert.Equal(6, await Scalar("SELECT count(*) FROM public.shortage_area"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.shortage_area WHERE hpsa_id = '1139999991' AND discipline = 1 AND designation_type = 1 AND status = 1 AND score = 17 AND is_rural = false AND county_fips = '13121'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.shortage_area WHERE hpsa_id = '1489999992' AND designation_type = 2"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.shortage_area WHERE hpsa_id = '1489999993' AND designation_type = 3 AND is_rural"));
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.shortage_area WHERE hpsa_id = '1139999995' AND discipline = 2 AND status = 2 AND is_rural IS NULL"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.shortage_area WHERE hpsa_id = '1139999994'"));

        var second = await Import();
        Assert.Equal(6, second.Inserted);
        Assert.Equal(6, await Scalar("SELECT count(*) FROM public.shortage_area"));
    }

    [PostgresFact]
    public async Task Import_LeavesDisciplinesAbsentFromTheFileAlone()
    {
        await Import();
        var dental = Path.Combine(AppContext.BaseDirectory, "Samples", "hrsa-hpsa-dental-sample.csv");
        await new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(HrsaHpsaSource.Instance, new SnapshotImportOptions { File = dental });

        // only the dental rows are replaced: the earlier dental row is gone, the other five survive
        Assert.Equal(6, await Scalar("SELECT count(*) FROM public.shortage_area"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.shortage_area WHERE hpsa_id = '1489999998'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.shortage_area WHERE hpsa_id = '1489999999' AND discipline = 3"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.shortage_area WHERE hpsa_id = '1139999991'"));
    }
}
