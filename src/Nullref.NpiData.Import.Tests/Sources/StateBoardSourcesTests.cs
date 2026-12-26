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
        Scalar("WITH a AS (DELETE FROM public.state_license RETURNING 1), b AS (DELETE FROM public.import_run_error WHERE import_run_id IN (SELECT id FROM public.import_run WHERE file_kind IN (18, 19, 28, 54)) RETURNING 1), c AS (DELETE FROM public.import_run WHERE file_kind IN (18, 19, 28, 54) RETURNING 1) SELECT 0");

    private static Task<SnapshotImportResult> Import(ISnapshotImportSource source, string sample) =>
        new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(source, new SnapshotImportOptions { File = SamplePath(sample) });

    [Theory]
    [InlineData("state-board-tx-sample.csv", typeof(StateBoardTxSource))]
    [InlineData("state-board-ca-sample.csv", typeof(StateBoardCaSource))]
    [InlineData("state-board-wa-sample.csv", typeof(StateBoardWaSource))]
    [InlineData("state-board-de-sample.csv", typeof(StateBoardDeSource))]
    public void Header_OfTheSample_Resolves(string sample, Type sourceType)
    {
        var source = (ISnapshotImportSource)sourceType.GetField("Instance")!.GetValue(null)!;
        var columns = File.ReadLines(SamplePath(sample)).First().Split(',').ToList();

        Assert.Equal(columns.Count, SourceHeader.Resolve(source.Columns, columns).ColumnCount);
        Assert.Null(source.MatchTable);
        Assert.DoesNotContain("Licensee Name", source.Columns.Mapped);
        Assert.DoesNotContain("LastName", source.Columns.Mapped);
        Assert.DoesNotContain("BirthYear", source.Columns.Mapped);
        Assert.DoesNotContain("combined_name", source.Columns.Mapped);
        Assert.DoesNotContain("last_name", source.Columns.Mapped);
    }

    [Fact]
    public void Wa_NamesAndBirthYear_CannotBeRead()
    {
        var columns = File.ReadLines(SamplePath("state-board-wa-sample.csv")).First().Split(',').ToList();
        var header = SourceHeader.Resolve(StateBoardWaSource.Instance.Columns, columns);
        var row = new SourceRow(1, new string[header.ColumnCount], header, new SourceStats());

        Assert.Throws<InvalidOperationException>(() => row.Raw("BirthYear"));
        Assert.Throws<InvalidOperationException>(() => row.Raw("LastName"));
        Assert.Equal(ImportFileKindConstants.StateBoardWa, SourceRegistry.Find("StateBoardWa")!.Kind);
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
    public async Task Tx_StoresLicensesNormalizedAndKeepsTheBoardsOwnWords()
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

    [PostgresFact]
    public async Task Wa_KeysByProfessionCodeAndDigits_AndKeepsTheBoardsOwnWords()
    {
        await Arrange();

        var result = await Import(StateBoardWaSource.Instance, "state-board-wa-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(8, result.RowsRead);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(1, result.Counters["discipline_flag_unreadable"]); // ActionTaken "Pending"
        Assert.Equal(6, await Scalar("SELECT count(*) FROM public.state_license WHERE state_code = 'WA'"));
        // the new-format number and its .MSL twin are one key and one type, so one row is kept; the nursing assistant number with the same 8 digits is another key
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.state_license WHERE license_number_normalized = 'RN00174894'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.state_license WHERE license_number_normalized = 'NA00174894' AND status = 'Expired'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.state_license WHERE license_number = 'PT.PT.60123456' AND license_number_normalized = 'PT60123456' AND status = 'Active With Conditions' AND issue_date = '2012-04-02' AND expiration_date = '2027-01-15' AND has_public_discipline AND board = 'Washington State Department of Health' AND discipline_summary IS NULL"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.state_license WHERE license_number = 'MD.MD.70070534' AND has_public_discipline IS NULL AND status = 'Suspended'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.state_license WHERE license_number = 'MHC.LH.70181646' AND issue_date IS NULL AND expiration_date IS NULL"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.state_license WHERE license_number = 'ARNP.AP.70146522-NP' AND license_number_normalized = 'AP70146522'"));
    }

    [PostgresFact]
    public async Task De_KeepsEveryProfession_ReadsNoDisciplineFlag_AndTheLaterExpiryWins()
    {
        await Arrange();

        var result = await Import(StateBoardDeSource.Instance, "state-board-de-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(8, result.RowsRead);
        Assert.Equal(2, result.Rejected); // an unreadable issue date, and an empty license number
        Assert.Equal(5, await Scalar("SELECT count(*) FROM public.state_license WHERE state_code = 'DE'"));
        // same number and type twice: the later expiry (and its status) is kept; the same number under another type is its own row
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.state_license WHERE license_number = 'C1-0024514' AND license_type = 'Physician M.D.' AND license_number_normalized = 'C10024514' AND status = 'Active' AND expiration_date = '2027-03-31' AND board = 'Medical Practice'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.state_license WHERE license_number = 'C1-0024514' AND license_type = 'Physician Assistant'"));
        // the file's disciplinary_action column is N even on suspended and revoked licenses, so it is not read: the flag stays null and the status carries the fact
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.state_license WHERE state_code = 'DE' AND has_public_discipline IS NOT NULL"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.state_license WHERE license_number = 'L1-0044333' AND status = 'Suspended' AND expiration_date IS NULL AND board = 'Nursing'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.state_license WHERE license_number = 'CS-0000648' AND license_number_normalized = 'CS648' AND status = 'Revoked' AND issue_date IS NULL"));
    }
}
