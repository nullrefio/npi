using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>The Census ZCTA-to-county source (E6.1) against the sample file and a real database.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class CensusZctaCountySourceTests
{
    private static string SamplePath => Path.Combine(AppContext.BaseDirectory, "Samples", "census-zcta-county-sample.txt");

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static Task<SnapshotImportResult> Import() =>
        new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(CensusZctaCountySource.Instance, new SnapshotImportOptions { File = SamplePath });

    [Fact]
    public void Registry_KnowsTheSource() => Assert.Same(CensusZctaCountySource.Instance, SourceRegistry.Find("censuszctacounty"));

    [PostgresFact]
    public async Task Import_KeepsTheLargestCountyPerZip()
    {
        await Scalar("WITH a AS (DELETE FROM public.zip_county RETURNING 1), b AS (DELETE FROM public.import_run_error WHERE import_run_id IN (SELECT id FROM public.import_run WHERE file_kind = 20) RETURNING 1), c AS (DELETE FROM public.import_run WHERE file_kind = 20 RETURNING 1) SELECT 0");

        var result = await Import();

        // 6 rows: one has no ZCTA (skipped), one has a 4 digit ZCTA (rejected), the multi-county ZCTA collapses to one row
        Assert.True(result.Finished);
        Assert.Equal(6, result.RowsRead);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(3, result.Inserted);
        Assert.Equal(1, result.Counters["no_zcta"]);
        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.zip_county"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.zip_county WHERE zip5 = '30301' AND county_fips = '13089' AND county_name = 'DeKalb County' AND area_share = 0.75"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.zip_county WHERE zip5 = '30303' AND area_share = 1"));

        var second = await Import();
        Assert.Equal(3, second.Inserted);
        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.zip_county"));
    }
}
