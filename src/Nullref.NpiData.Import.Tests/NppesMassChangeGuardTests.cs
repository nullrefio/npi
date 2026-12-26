using System.Text;
using CsvHelper;
using CsvHelper.Configuration;
using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Nullref.NpiData.Import.Tests;

/// <summary>The NPPES mass-change guard: the pure rules, then the importer and the deactivation report against a real database.</summary>
public class NppesMassChangeGuardRuleTests
{
    [Fact]
    public void CheckFullFileSize_NoPreviousFullFile_NeverRefuses()
        => Assert.Null(NppesMassChangeGuard.CheckFullFileSize(1, null));

    [Theory]
    [InlineData(80, true)]
    [InlineData(100, true)]
    [InlineData(120, true)]
    [InlineData(79, false)]
    [InlineData(10, false)]
    public void CheckFullFileSize_Share_RefusesBelowEightyPercent(long bytes, bool accepted)
        => Assert.Equal(accepted, NppesMassChangeGuard.CheckFullFileSize(bytes, 100) is null);

    [Theory]
    [InlineData(5, true)]
    [InlineData(10, true)]
    [InlineData(11, false)]
    [InlineData(100, false)]
    public void CheckWeeklyFileSize_Share_RefusesAboveTenPercent(long bytes, bool accepted)
        => Assert.Equal(accepted, NppesMassChangeGuard.CheckWeeklyFileSize(bytes, 100) is null);

    [Fact]
    public void CheckWeeklyFileSize_NoFullBaseline_NeverRefuses()
        => Assert.Null(NppesMassChangeGuard.CheckWeeklyFileSize(1_000_000, null));

    [Theory]
    [InlineData(250, 1000, false)]   // exactly a quarter is allowed
    [InlineData(251, 1000, true)]
    [InlineData(0, 1000, false)]
    [InlineData(999, 999, false)]    // fewer than the floor stored providers: no verdict
    [InlineData(900, 999, false)]
    public void IsMassChange_Share_JudgesOnlyWhenEnoughProvidersAreStored(long changed, long existing, bool expected)
        => Assert.Equal(expected, NppesMassChangeGuard.IsMassChange(changed, existing));

    [Theory]
    [InlineData(1_000, 9_000_000, false)]   // at the floor
    [InlineData(180_001, 9_000_000, true)]  // above two percent
    [InlineData(180_000, 9_000_000, false)]
    [InlineData(5_000, 100_000, true)]
    [InlineData(500, 100, false)]           // under the floor, however large the share
    public void IsMassDeactivation_Share_NeedsFloorAndTwoPercent(long deactivated, long providers, bool expected)
        => Assert.Equal(expected, NppesMassChangeGuard.IsMassDeactivation(deactivated, providers));

    [Fact]
    public void SampleOffsets_FileOfLines_ReturnsAscendingLineStarts()
    {
        var path = Path.Combine(Path.GetTempPath(), "npi-guard-" + Guid.NewGuid().ToString("N") + ".csv");
        try
        {
            File.WriteAllText(path, string.Join('\n', Enumerable.Range(0, 400).Select(i => $"row{i:D4},some,values,here")) + "\n");
            var offsets = NppesMassChangeGuard.SampleOffsets(path, 20);

            Assert.NotEmpty(offsets);
            Assert.Equal(offsets.OrderBy(x => x), offsets);
            Assert.Equal(offsets.Distinct().Count(), offsets.Count);
            var bytes = File.ReadAllBytes(path);
            Assert.All(offsets, o => Assert.Equal((byte)'\n', bytes[o - 1]));
        }
        finally
        {
            File.Delete(path);
        }
    }
}

[Collection(PostgresFactAttribute.CollectionName)]
public class NppesMassChangeGuardPostgresTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "npi-guard-db-" + Guid.NewGuid().ToString("N"));

    public NppesMassChangeGuardPostgresTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static NppesImporter NewImporter() => new(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System);

    private static async Task LoadBaseline()
    {
        await Scalar("WITH apc AS (DELETE FROM public.provider_change RETURNING 1), a0 AS (DELETE FROM public.provider_clinician_profile RETURNING 1), a1 AS (DELETE FROM public.provider_group_affiliation RETURNING 1), a2 AS (DELETE FROM public.provider_facility_affiliation RETURNING 1), a3 AS (DELETE FROM public.provider_exclusion RETURNING 1), a4 AS (DELETE FROM public.provider_medicare_enrollment RETURNING 1), a5 AS (DELETE FROM public.provider_order_referring RETURNING 1), a6 AS (DELETE FROM public.provider_opt_out RETURNING 1), a7 AS (DELETE FROM public.provider_revocation RETURNING 1), a8 AS (DELETE FROM public.provider_practice_summary RETURNING 1), a9 AS (DELETE FROM public.provider_part_d_summary RETURNING 1), a10 AS (DELETE FROM public.provider_top_service RETURNING 1), aip AS (DELETE FROM public.provider_industry_payment RETURNING 1), a AS (DELETE FROM public.provider_taxonomy RETURNING 1), bpn AS (DELETE FROM public.provider_medicare_pending RETURNING 1), brv AS (DELETE FROM public.provider_revalidation_due RETURNING 1), samx AS (DELETE FROM public.provider_sam_exclusion RETURNING 1), stmx AS (DELETE FROM public.provider_state_medicaid_exclusion RETURNING 1), plx AS (DELETE FROM public.provider_practice_location RETURNING 1), onx AS (DELETE FROM public.provider_other_name RETURNING 1), epx AS (DELETE FROM public.provider_endpoint RETURNING 1), otpx AS (DELETE FROM public.provider_otp_enrollment RETURNING 1), mipsx AS (DELETE FROM public.provider_mips_score RETURNING 1), b AS (DELETE FROM public.provider RETURNING 1), c AS (DELETE FROM public.import_run_error RETURNING 1), d AS (DELETE FROM public.import_run RETURNING 1) SELECT 0");
        var result = await NewImporter().Run(new ImportOptions { File = Sample.Path });
        Assert.True(result.Finished);
    }

    /// <summary>A copy of the sample file with the value of one column changed in every row that has one (a stand-in for a layout or encoding change).</summary>
    private string ChangedCopy(string column, string suffix)
    {
        var path = Path.Combine(_folder, "changed.csv");
        var config = new CsvConfiguration(CultureInfo.InvariantCulture) { HasHeaderRecord = false, ShouldQuote = _ => true, BadDataFound = null };
        using var reader = new StreamReader(Sample.Path, new UTF8Encoding(false));
        using var parser = new CsvParser(reader, config);
        using var writer = new StreamWriter(path, false, new UTF8Encoding(false));
        using var csv = new CsvWriter(writer, config);
        var index = -1;
        var first = true;
        while (parser.Read())
        {
            var fields = parser.Record!;
            if (first)
            {
                index = Array.IndexOf(fields, column);
                first = false;
            }
            else if (index >= 0 && index < fields.Length && fields[index].Length > 0)
            {
                fields[index] += suffix;
            }

            foreach (var field in fields)
            {
                csv.WriteField(field);
            }

            csv.NextRecord();
        }

        return path;
    }

    [PostgresFact]
    public async Task Run_FullFileThatRewritesMostProviders_IsRefusedBeforeAnythingIsWritten()
    {
        await LoadBaseline();
        var changed = ChangedCopy("Provider Last Name (Legal Name)", "X");

        var ex = await Assert.ThrowsAsync<MassChangeException>(() => NewImporter().Run(new ImportOptions { File = changed, MassChangeFloor = 5 }));

        Assert.Contains("Nothing was changed", ex.Message, StringComparison.Ordinal);
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.provider WHERE right(last_name, 1) = 'X'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.import_run WHERE status = 3 AND (message COLLATE \"C\") LIKE '%Nothing was changed%'"));
    }

    [PostgresFact]
    public async Task Run_FullFileThatRewritesMostProviders_PassesWithAcceptMassChange()
    {
        await LoadBaseline();
        var changed = ChangedCopy("Provider Last Name (Legal Name)", "X");

        var result = await NewImporter().Run(new ImportOptions { File = changed, MassChangeFloor = 5, AcceptMassChange = true });

        Assert.True(result.Finished);
        Assert.True(result.Updated > 0);
        Assert.True(await Scalar("SELECT count(*) FROM public.provider WHERE right(last_name, 1) = 'X'") > 0);
    }

    [PostgresFact]
    public async Task Run_SameFileAgain_IsNotAMassChange()
    {
        await LoadBaseline();

        var result = await NewImporter().Run(new ImportOptions { File = Sample.Path, MassChangeFloor = 5 });

        Assert.True(result.Finished);
        Assert.Equal(0, result.Updated);
    }

    [PostgresFact]
    public async Task Run_TruncatedFullFile_IsRefusedBySize()
    {
        await LoadBaseline();
        var truncated = Path.Combine(_folder, "truncated.csv");
        File.WriteAllLines(truncated, File.ReadLines(Sample.Path).Take(3));

        var ex = await Assert.ThrowsAsync<MassChangeException>(() => NewImporter().Run(new ImportOptions { File = truncated }));

        Assert.Contains("incomplete download", ex.Message, StringComparison.Ordinal);
    }

    [PostgresFact]
    public async Task Run_WeeklyFileAsBigAsTheFullFile_IsRefused()
    {
        await LoadBaseline();

        var ex = await Assert.ThrowsAsync<MassChangeException>(() => NewImporter().Run(new ImportOptions { File = Sample.Path, FileKind = ImportFileKindConstants.NppesWeekly }));

        Assert.Contains("not a weekly file", ex.Message, StringComparison.Ordinal);
    }

    [PostgresFact]
    public async Task Run_FirstLoadIntoAnEmptyDatabase_HasNoBaselineAndIsNotChecked()
    {
        await Scalar("WITH c AS (DELETE FROM public.import_run_error RETURNING 1), x AS (DELETE FROM public.provider_change RETURNING 1), a AS (DELETE FROM public.provider_taxonomy RETURNING 1), b AS (DELETE FROM public.provider RETURNING 1), d AS (DELETE FROM public.import_run RETURNING 1) SELECT 0");

        var result = await NewImporter().Run(new ImportOptions { File = Sample.Path, FileKind = ImportFileKindConstants.NppesWeekly });

        Assert.True(result.Finished);
    }
}
