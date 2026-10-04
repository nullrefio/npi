using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>The state board sources (E8, TX and CA) against the sample files and a real database.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class StateBoardSourcesTests
{
    private static string SamplePath(string name) => Path.Combine(AppContext.BaseDirectory, "Samples", name);

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static Task Arrange() =>
        Scalar("WITH a AS (DELETE FROM public.state_license RETURNING 1), b AS (DELETE FROM public.import_run_error WHERE import_run_id IN (SELECT id FROM public.import_run WHERE file_kind IN (18, 19)) RETURNING 1), c AS (DELETE FROM public.import_run WHERE file_kind IN (18, 19) RETURNING 1) SELECT 0");

    private static Task<SnapshotImportResult> Import(ISnapshotImportSource source, string sample) =>
        new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(source, new SnapshotImportOptions { File = SamplePath(sample) });

    [Theory]
    [InlineData("state-board-tx-sample.csv", typeof(StateBoardTxSource))]
    [InlineData("state-board-ca-sample.csv", typeof(StateBoardCaSource))]
    public void Header_OfTheSample_Resolves(string sample, Type sourceType)
    {
        var source = (ISnapshotImportSource)sourceType.GetField("Instance")!.GetValue(null)!;
        var columns = File.ReadLines(SamplePath(sample)).First().Split(',').ToList();

        Assert.Equal(columns.Count, SourceHeader.Resolve(source.Columns, columns).ColumnCount);
        Assert.Null(source.MatchTable);
        Assert.DoesNotContain("Licensee Name", source.Columns.Mapped);
    }

    [Fact]
    public void Registry_KnowsTheBoards()
    {
        Assert.Same(StateBoardTxSource.Instance, SourceRegistry.Find("StateBoardTx"));
        Assert.Same(StateBoardCaSource.Instance, SourceRegistry.Find("stateboardca"));
        Assert.Equal(ImportFileKindConstants.StateBoardTx, StateBoardTxSource.Instance.Kind);
        Assert.Equal(ImportFileKindConstants.StateBoardCa, StateBoardCaSource.Instance.Kind);
    }

    [Fact]
    public void Row_ThatReadsALicenseeName_IsRefused()
    {
        // principle 4: the licensee's name is in the file but not mapped, so the mapper cannot reach it
        var header = SourceHeader.Resolve(StateBoardTxSource.Instance.Columns, File.ReadLines(SamplePath("state-board-tx-sample.csv")).First().Split(',').ToList());
        var row = new SourceRow(1, new string[header.ColumnCount], header, new SourceStats());

        Assert.Throws<InvalidOperationException>(() => row.Raw("Licensee Name"));
    }

    [PostgresFact]
    public async Task Tx_StoresLicencesNormalisedAndKeepsTheBoardsOwnWords()
    {
        await Arrange();

        var result = await Import(StateBoardTxSource.Instance, "state-board-tx-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(7, result.RowsRead);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(1, result.Counters["discipline_flag_unreadable"]);
        Assert.Equal(5, await Scalar("SELECT count(*) FROM public.state_license WHERE state_code = 'TX'"));
        // leading zeros are stripped for matching but the number is stored as written
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.state_license WHERE license_number = '0050505' AND license_number_normalized = '50505' AND license_type = 'Physician and Surgeon' AND status = 'Active' AND expiration_date = '2027-06-30' AND has_public_discipline = false AND board = 'Texas Medical Board'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.state_license WHERE license_number = '70707' AND has_public_discipline AND discipline_summary = 'Board order: reprimand and fine'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.state_license WHERE license_number = '11111' AND expiration_date IS NULL AND status = 'Inactive'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.state_license WHERE license_number = '12121' AND has_public_discipline IS NULL"));
        // same number, two types: both kept; same number and type twice: the later expiry wins
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.state_license WHERE license_number_normalized = '50505'"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.state_license WHERE expiration_date = '2025-06-30'"));
    }

    [PostgresFact]
    public async Task EachBoardReplacesOnlyItsOwnState()
    {
        await Arrange();

        await Import(StateBoardTxSource.Instance, "state-board-tx-sample.csv");
        var ca = await Import(StateBoardCaSource.Instance, "state-board-ca-sample.csv");

        Assert.True(ca.Finished);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.state_license WHERE state_code = 'CA'"));
        Assert.Equal(5, await Scalar("SELECT count(*) FROM public.state_license WHERE state_code = 'TX'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.state_license WHERE state_code = 'CA' AND license_number = 'A 012345' AND license_number_normalized = 'A12345' AND board = 'Medical Board of California' AND has_public_discipline"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.state_license WHERE state_code = 'CA' AND license_number = 'G98765' AND board = 'Osteopathic Medical Board of California' AND has_public_discipline = false"));

        await Import(StateBoardTxSource.Instance, "state-board-tx-sample.csv");
        Assert.Equal(5, await Scalar("SELECT count(*) FROM public.state_license WHERE state_code = 'TX'"));
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.state_license WHERE state_code = 'CA'"));
    }
}
