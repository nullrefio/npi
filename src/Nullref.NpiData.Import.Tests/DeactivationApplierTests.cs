using System.IO.Compression;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Nullref.NpiData.Import.Tests;

/// <summary>The deactivation report against a real database (skipped unless <c>NPI_TEST_CONNECTION</c> is set).</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class DeactivationApplierTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "npi-deact-db-" + Guid.NewGuid().ToString("N"));

    public DeactivationApplierTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static async Task LoadSample()
    {
        await Scalar("WITH apc AS (DELETE FROM public.provider_change RETURNING 1), a0 AS (DELETE FROM public.provider_clinician_profile RETURNING 1), a1 AS (DELETE FROM public.provider_group_affiliation RETURNING 1), a2 AS (DELETE FROM public.provider_facility_affiliation RETURNING 1), a3 AS (DELETE FROM public.provider_exclusion RETURNING 1), a4 AS (DELETE FROM public.provider_medicare_enrollment RETURNING 1), a5 AS (DELETE FROM public.provider_order_referring RETURNING 1), a6 AS (DELETE FROM public.provider_opt_out RETURNING 1), a7 AS (DELETE FROM public.provider_revocation RETURNING 1), a8 AS (DELETE FROM public.provider_practice_summary RETURNING 1), a9 AS (DELETE FROM public.provider_part_d_summary RETURNING 1), a10 AS (DELETE FROM public.provider_top_service RETURNING 1), aip AS (DELETE FROM public.provider_industry_payment RETURNING 1), a AS (DELETE FROM public.provider_taxonomy RETURNING 1), bpn AS (DELETE FROM public.provider_medicare_pending RETURNING 1), brv AS (DELETE FROM public.provider_revalidation_due RETURNING 1), samx AS (DELETE FROM public.provider_sam_exclusion RETURNING 1), stmx AS (DELETE FROM public.provider_state_medicaid_exclusion RETURNING 1), plx AS (DELETE FROM public.provider_practice_location RETURNING 1), onx AS (DELETE FROM public.provider_other_name RETURNING 1), epx AS (DELETE FROM public.provider_endpoint RETURNING 1), otpx AS (DELETE FROM public.provider_otp_enrollment RETURNING 1), mipsx AS (DELETE FROM public.provider_mips_score RETURNING 1), b AS (DELETE FROM public.provider RETURNING 1), c AS (DELETE FROM public.import_run_error RETURNING 1), d AS (DELETE FROM public.import_run RETURNING 1) SELECT 0");
        await new NppesImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(new ImportOptions { File = Sample.Path });
    }

    /// <summary>A workbook shaped like CMS's: title row, header row, then one inline-string row per (npi, date).</summary>
    private string Report(params (string Npi, string Date)[] rows)
    {
        var sheet = new StringBuilder("""<row r="1"><c r="A1" t="inlineStr"><is><t>NPPES Deactivated Records as of Sep 14 2026</t></is></c></row><row r="2"><c r="A2" t="inlineStr"><is><t>NPI</t></is></c><c r="B2" t="inlineStr"><is><t>NPPES Deactivation Date</t></is></c></row>""");
        var n = 3;
        foreach (var (npi, date) in rows)
        {
            sheet.Append($"""<row r="{n}"><c r="A{n}" t="inlineStr"><is><t>{npi}</t></is></c><c r="B{n}" t="inlineStr"><is><t>{date}</t></is></c></row>""");
            n++;
        }

        var path = Path.Combine(_folder, "report.xlsx");
        using var stream = File.Create(path);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create);
        using var writer = new StreamWriter(zip.CreateEntry("xl/worksheets/sheet1.xml").Open(), new UTF8Encoding(false));
        writer.Write($"""<?xml version="1.0" encoding="UTF-8"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>{sheet}</sheetData></worksheet>""");
        return path;
    }

    private static DeactivationApplier NewApplier() => new(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System);

    [PostgresFact]
    public async Task Run_Report_SetsMissingDatesInsertsUnknownNpisAndLeavesTheRest()
    {
        await LoadSample();
        var path = Report(
            ("1000000001", "09/01/2026"),   // active provider: gets the date
            ("1000000003", "06/30/2020"),   // already deactivated on that date: unchanged
            ("1000000004", "01/15/2019"),   // reactivated in 2020, after this date: unchanged
            ("1999999999", "09/02/2026"),   // not in the database: inserted as a deactivated-only row
            ("ABC", "09/02/2026"));         // not an NPI: rejected

        var result = await NewApplier().Run(path, new DateOnly(2026, 9, 14));

        Assert.Equal(5, result.RowsRead);
        Assert.Equal(1, result.Updated);
        Assert.Equal(2, result.Unchanged);
        Assert.Equal(1, result.Inserted);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider WHERE npi = '1000000001' AND deactivation_date = '2026-09-01T00:00:00Z' AND last_name IS NOT NULL"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider WHERE npi = '1000000004' AND deactivation_date = '2019-01-01T00:00:00Z' AND reactivation_date = '2020-02-02T00:00:00Z'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider WHERE npi = '1999999999' AND deactivation_date = '2026-09-02T00:00:00Z' AND entity_type = 0 AND last_name IS NULL"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.import_run WHERE file_name = 'NPPES Deactivated NPI Report 20260914.xlsx' AND file_kind = 2 AND status = 2 AND updated = 1 AND inserted = 1 AND total_providers = (SELECT count(*) FROM public.provider)"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.import_run_error e JOIN public.import_run r ON r.id = e.import_run_id WHERE r.file_name = 'NPPES Deactivated NPI Report 20260914.xlsx'"));
    }

    [PostgresFact]
    public async Task Run_ReportThatDeactivatesTooManyProviders_StopsWithTheMassChangeGuard()
    {
        await LoadSample();
        var path = Report(("1000000001", "09/01/2026"));

        // 1 deactivation is above the (lowered) floor and above 2% of the 14 providers
        var ex = await Assert.ThrowsAsync<MassChangeException>(() => new DeactivationApplier(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System) { MassDeactivationFloor = 0 }
            .Run(path, new DateOnly(2026, 9, 14)));

        Assert.Contains("--AcceptMassChange=true", ex.Message, StringComparison.Ordinal);
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.import_run WHERE file_name = 'NPPES Deactivated NPI Report 20260914.xlsx' AND status = 3 AND (message COLLATE \"C\") LIKE '%AcceptMassChange%'"));
    }

    [PostgresFact]
    public async Task Run_ReportThatDeactivatesTooManyProviders_PassesWithAcceptMassChange()
    {
        await LoadSample();
        var path = Report(("1000000001", "09/01/2026"));

        var result = await new DeactivationApplier(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System) { MassDeactivationFloor = 0 }
            .Run(path, new DateOnly(2026, 9, 14), default, acceptMassChange: true);

        Assert.Equal(1, result.Updated);
    }

    [PostgresFact]
    public async Task Run_SameReportTwice_SecondRunChangesNothing()
    {
        await LoadSample();
        var path = Report(("1000000001", "09/01/2026"), ("1999999999", "09/02/2026"));
        await NewApplier().Run(path, new DateOnly(2026, 9, 14));

        var second = await NewApplier().Run(path, new DateOnly(2026, 9, 14));

        Assert.Equal(0, second.Updated);
        Assert.Equal(0, second.Inserted);
        Assert.Equal(2, second.Unchanged);
    }

    [PostgresFact]
    public async Task Run_DeactivatedAgainAfterReactivation_SetsTheNewDate()
    {
        await LoadSample();

        var result = await NewApplier().Run(Report(("1000000004", "03/03/2020")), new DateOnly(2026, 9, 14));

        Assert.Equal(1, result.Updated);
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider WHERE npi = '1000000004' AND deactivation_date = '2020-03-03T00:00:00Z'"));
    }
}
