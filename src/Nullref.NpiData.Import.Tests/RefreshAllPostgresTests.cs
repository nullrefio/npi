using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Nullref.NpiData.Import.Tests;

/// <summary><c>refresh-all</c> end to end (E9) on a real database: a drop folder with two files, run twice.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class RefreshAllPostgresTests
{
    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    [PostgresFact]
    public async Task Run_ImportsNewFilesOnce_AndTheSecondRunFindsNothingToDo()
    {
        await Scalar("WITH a AS (DELETE FROM public.shortage_area RETURNING 1), a2 AS (DELETE FROM public.state_license RETURNING 1), b AS (DELETE FROM public.import_run_error WHERE import_run_id IN (SELECT id FROM public.import_run WHERE file_kind IN (16, 18)) RETURNING 1), c AS (DELETE FROM public.import_run WHERE file_kind IN (16, 18) RETURNING 1) SELECT 0");
        var directory = Directory.CreateTempSubdirectory("refresh-all").FullName;
        try
        {
            File.Copy(Path.Combine(AppContext.BaseDirectory, "Samples", "hrsa-hpsa-sample.csv"), Path.Combine(directory, "HrsaHpsa.csv"));
            File.Copy(Path.Combine(AppContext.BaseDirectory, "Samples", "state-board-tx-sample.csv"), Path.Combine(directory, "StateBoardTx_20261001.csv"));
            var runner = new RefreshAllRunner(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance);

            var plan = await runner.Plan(directory, null);
            Assert.Equal(["HrsaHpsa", "StateBoardTx"], plan.Where(x => x.Import).Select(x => x.Source).ToList());

            Assert.Equal(0, await runner.Run(directory, plan));
            Assert.Equal(6, await Scalar("SELECT count(*) FROM public.shortage_area"));
            Assert.Equal(5, await Scalar("SELECT count(*) FROM public.state_license WHERE state_code = 'TX'"));

            var again = await runner.Plan(directory, null);
            Assert.Empty(again.Where(x => x.Import));
            Assert.Equal("already loaded", again.Single(x => x.Source == "HrsaHpsa").Reason);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [PostgresFact]
    public async Task Run_AFileWithTheWrongLayout_FailsThatSourceAndKeepsGoing()
    {
        await Scalar("WITH a AS (DELETE FROM public.shortage_area RETURNING 1), b AS (DELETE FROM public.import_run_error WHERE import_run_id IN (SELECT id FROM public.import_run WHERE file_kind IN (16, 20)) RETURNING 1), c AS (DELETE FROM public.import_run WHERE file_kind IN (16, 20) RETURNING 1) SELECT 0");
        var directory = Directory.CreateTempSubdirectory("refresh-all").FullName;
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "CensusZctaCounty.txt"), "not|the|right|header\n1|2|3|4\n");
            File.Copy(Path.Combine(AppContext.BaseDirectory, "Samples", "hrsa-hpsa-sample.csv"), Path.Combine(directory, "HrsaHpsa.csv"));
            var runner = new RefreshAllRunner(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance);

            var failed = await runner.Run(directory, await runner.Plan(directory, null));

            Assert.Equal(1, failed);
            Assert.Equal(6, await Scalar("SELECT count(*) FROM public.shortage_area"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
