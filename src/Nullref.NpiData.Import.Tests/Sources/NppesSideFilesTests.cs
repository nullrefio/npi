using System.IO.Compression;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>The three NPPES side files (plan X1): practice locations, other names and endpoints, monthly (whole table) and weekly (listed NPIs only).</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class NppesSideFilesTests
{
    private static string SamplePath(string name) => Path.Combine(AppContext.BaseDirectory, "Samples", name);

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static async Task Arrange()
    {
        await Scalar("WITH apc AS (DELETE FROM public.provider_change RETURNING 1), a0 AS (DELETE FROM public.provider_clinician_profile RETURNING 1), a1 AS (DELETE FROM public.provider_group_affiliation RETURNING 1), a2 AS (DELETE FROM public.provider_facility_affiliation RETURNING 1), a3 AS (DELETE FROM public.provider_exclusion RETURNING 1), a4 AS (DELETE FROM public.provider_medicare_enrollment RETURNING 1), a5 AS (DELETE FROM public.provider_order_referring RETURNING 1), a6 AS (DELETE FROM public.provider_opt_out RETURNING 1), a7 AS (DELETE FROM public.provider_revocation RETURNING 1), a8 AS (DELETE FROM public.provider_practice_summary RETURNING 1), a9 AS (DELETE FROM public.provider_part_d_summary RETURNING 1), a10 AS (DELETE FROM public.provider_top_service RETURNING 1), aip AS (DELETE FROM public.provider_industry_payment RETURNING 1), a AS (DELETE FROM public.provider_taxonomy RETURNING 1), bpn AS (DELETE FROM public.provider_medicare_pending RETURNING 1), brv AS (DELETE FROM public.provider_revalidation_due RETURNING 1), samx AS (DELETE FROM public.provider_sam_exclusion RETURNING 1), stmx AS (DELETE FROM public.provider_state_medicaid_exclusion RETURNING 1), plx AS (DELETE FROM public.provider_practice_location RETURNING 1), onx AS (DELETE FROM public.provider_other_name RETURNING 1), epx AS (DELETE FROM public.provider_endpoint RETURNING 1), otpx AS (DELETE FROM public.provider_otp_enrollment RETURNING 1), mipsx AS (DELETE FROM public.provider_mips_score RETURNING 1), b AS (DELETE FROM public.provider RETURNING 1), c AS (DELETE FROM public.import_run_error RETURNING 1), d AS (DELETE FROM public.import_run RETURNING 1) SELECT 0");
        await new NppesImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(new ImportOptions { File = Sample.Path });
    }

    private static Task<SnapshotImportResult> Import(ISnapshotImportSource source, string file) =>
        new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(source, new SnapshotImportOptions { File = file });

    /// <summary>A copy of a sample under an NPPES style name, so the importer sees a monthly or weekly file.</summary>
    private static string AsFile(string sample, string name)
    {
        var folder = Path.Combine(Path.GetTempPath(), "nppes-side-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, name);
        File.Copy(SamplePath(sample), path);
        return path;
    }

    [Theory]
    [InlineData("pl_pfile_20050523-20260913.csv", false)]
    [InlineData("endpoint_pfile_20050523-20261004.csv", false)]
    [InlineData("pl_pfile_20260928-20261004.csv", true)]
    [InlineData("othername_pfile_20260921-20260927.csv", true)]
    [InlineData("nppes-pl-sample.csv", false)]
    [InlineData("/x/y/pl_pfile_20260928-20261004.csv", true)]
    public void IsWeekly_ReadsTheDateRangeInTheFileName(string name, bool weekly) => Assert.Equal(weekly, NppesSideFile.IsWeekly(name));

    [Theory]
    [InlineData("nppes-pl-sample.csv", typeof(NppesPracticeLocationSource))]
    [InlineData("nppes-othername-sample.csv", typeof(NppesOtherNameSource))]
    [InlineData("nppes-endpoint-sample.csv", typeof(NppesEndpointSource))]
    public void Header_OfTheSample_Resolves(string sample, Type sourceType)
    {
        var source = (ISnapshotImportSource)sourceType.GetField("Instance")!.GetValue(null)!;
        var columns = File.ReadLines(SamplePath(sample)).First().Split("\",\"").Select(x => x.Trim('"')).ToList();

        Assert.Equal(columns.Count, SourceHeader.Resolve(source.Columns, columns).ColumnCount);
        Assert.Equal("NPI", source.Columns.NpiColumn);
    }

    [Fact]
    public void FaxAndAffiliationAddresses_CannotBeRead()
    {
        var pl = SourceHeader.Resolve(NppesPracticeLocationSource.Instance.Columns, File.ReadLines(SamplePath("nppes-pl-sample.csv")).First().Split("\",\"").Select(x => x.Trim('"')).ToList());
        var plRow = new SourceRow(1, new string[pl.ColumnCount], pl, new SourceStats());
        Assert.Throws<InvalidOperationException>(() => plRow.Raw("Provider Practice Location Address - Fax Number"));

        var ep = SourceHeader.Resolve(NppesEndpointSource.Instance.Columns, File.ReadLines(SamplePath("nppes-endpoint-sample.csv")).First().Split("\",\"").Select(x => x.Trim('"')).ToList());
        var epRow = new SourceRow(1, new string[ep.ColumnCount], ep, new SourceStats());
        Assert.Throws<InvalidOperationException>(() => epRow.Raw("Affiliation Address Line One"));
        Assert.Throws<InvalidOperationException>(() => epRow.Raw("Other Use Description"));
        Assert.Throws<InvalidOperationException>(() => epRow.Raw("Content Type"));
    }

    [Fact]
    public void ExtractSideFiles_TakesTheThreeDataFilesAndNotTheHeaderOnlyOnes()
    {
        var folder = Path.Combine(Path.GetTempPath(), "nppes-zip-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var zip = Path.Combine(folder, "bundle.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            foreach (var name in new[]
            {
                "npidata_pfile_20260928-20261004.csv", "pl_pfile_20260928-20261004.csv", "pl_pfile_20260928-20261004_fileheader.csv", "othername_pfile_20260928-20261004.csv",
                "endpoint_pfile_20260928-20261004.csv", "endpoint_pfile_20260928-20261004_fileheader.csv", "NPPES_Data_Dissemination_Readme_v.2.pdf",
            })
            {
                using var writer = new StreamWriter(archive.CreateEntry(name).Open());
                writer.Write("x");
            }
        }

        var found = NppesUpdater.ExtractSideFiles(zip, folder);

        Assert.Equal(["endpoint_pfile_20260928-20261004.csv", "othername_pfile_20260928-20261004.csv", "pl_pfile_20260928-20261004.csv"], found.Select(x => Path.GetFileName(x.Path)).Order().ToList());
        Assert.Contains(found, x => x.Source == NppesPracticeLocationSource.Instance && Path.GetFileName(x.Path).StartsWith("pl_", StringComparison.Ordinal));
        Assert.Contains(found, x => x.Source == NppesOtherNameSource.Instance);
        Assert.Contains(found, x => x.Source == NppesEndpointSource.Instance);
        Assert.False(File.Exists(Path.Combine(folder, "npidata_pfile_20260928-20261004.csv")));
    }

    [PostgresFact]
    public async Task PracticeLocations_AreKeptInFileOrderWithDerivedZipAndDigitPhones()
    {
        await Arrange();

        var result = await Import(NppesPracticeLocationSource.Instance, SamplePath("nppes-pl-sample.csv"));

        Assert.True(result.Finished);
        Assert.Equal(6, result.RowsRead);
        Assert.Equal(1, result.Rejected); // no address at all
        Assert.Equal(1, result.Unmatched); // 9999999991
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.provider_practice_location"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_practice_location l JOIN public.provider p ON p.id = l.provider_id WHERE p.npi = '1000000001' AND l.ordinal = 1 AND l.address_line1 = '1 TEST ST' AND l.address_line2 = 'SUITE 2' AND l.postal_code = '303031234' AND l.postal_code5 = '30303' AND l.phone = '4045550101' AND l.phone_extension = '12' AND l.state = 'GA'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_practice_location l JOIN public.provider p ON p.id = l.provider_id WHERE p.npi = '1000000001' AND l.ordinal = 2 AND l.postal_code5 = '30030' AND l.phone_extension IS NULL"));
        // a Canadian postal code has no ZIP5
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_practice_location l JOIN public.provider p ON p.id = l.provider_id WHERE p.npi = '1000000001' AND l.ordinal = 3 AND l.postal_code = 'M5V 2T6' AND l.postal_code5 IS NULL AND l.country_code = 'CA' AND l.phone IS NULL"));
    }

    [PostgresFact]
    public async Task PracticeLocations_MonthlyFileReplacesEverything_WeeklyFileOnlyTheListedNpis()
    {
        await Arrange();
        await Import(NppesPracticeLocationSource.Instance, AsFile("nppes-pl-sample.csv", "pl_pfile_20050523-20260913.csv"));
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.provider_practice_location"));

        // a weekly file that lists only 1000000002 (one location, a different address): 1000000001 keeps its three
        var weekly = Path.Combine(Path.GetTempPath(), "nppes-side-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(weekly);
        var weeklyPath = Path.Combine(weekly, "pl_pfile_20260928-20261004.csv");
        var lines = File.ReadAllLines(SamplePath("nppes-pl-sample.csv"));
        File.WriteAllLines(weeklyPath, [lines[0], "\"1000000002\",\"11 NEW WAY\",\"\",\"AUSTIN\",\"TX\",\"78702\",\"US\",\"\",\"\",\"\""]);
        await Import(NppesPracticeLocationSource.Instance, weeklyPath);

        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.provider_practice_location l JOIN public.provider p ON p.id = l.provider_id WHERE p.npi = '1000000001'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_practice_location l JOIN public.provider p ON p.id = l.provider_id WHERE p.npi = '1000000002' AND l.address_line1 = '11 NEW WAY' AND l.ordinal = 1"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.provider_practice_location WHERE address_line1 = '10 CLINIC WAY'"));

        // a monthly file lists every NPI and so clears a provider that is no longer in it
        var monthly = Path.Combine(weekly, "pl_pfile_20050523-20261004.csv");
        File.WriteAllLines(monthly, [lines[0], "\"1000000002\",\"12 LATEST ST\",\"\",\"AUSTIN\",\"TX\",\"78703\",\"US\",\"\",\"\",\"\""]);
        await Import(NppesPracticeLocationSource.Instance, monthly);
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_practice_location"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.provider_practice_location l JOIN public.provider p ON p.id = l.provider_id WHERE p.npi = '1000000001'"));
    }

    [PostgresFact]
    public async Task OtherNames_KeepTheTypeAndCollapseRepeats()
    {
        await Arrange();

        var result = await Import(NppesOtherNameSource.Instance, SamplePath("nppes-othername-sample.csv"));

        Assert.Equal(7, result.RowsRead);
        Assert.Equal(1, result.Rejected); // empty name
        Assert.Equal(1, result.Unmatched);
        Assert.Equal(1, result.Counters["name_type_unknown"]);
        // "Acme Walk-In" is listed twice with one type: kept once, with the later created date
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.provider_other_name"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_other_name n JOIN public.provider p ON p.id = n.provider_id WHERE p.npi = '1000000002' AND n.name = 'Acme Walk-In' AND n.name_type = 3 AND n.created_date = '2026-09-28'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_other_name WHERE name = 'Acme Clinic Old Name' AND name_type = 4"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_other_name WHERE name = 'Acme Other' AND name_type = 5"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_other_name WHERE name = 'Odd Type Name' AND name_type = 0"));
    }

    [PostgresFact]
    public async Task Endpoints_KeepTheAddressAsPublished_AndNeverTheAffiliationAddress()
    {
        await Arrange();

        var result = await Import(NppesEndpointSource.Instance, SamplePath("nppes-endpoint-sample.csv"));

        Assert.Equal(6, result.RowsRead);
        Assert.Equal(1, result.Rejected); // empty endpoint
        Assert.Equal(1, result.Unmatched);
        Assert.Equal(1, result.Counters["affiliation_flag_unreadable"]); // "maybe"
        // the repeated FHIR listing is kept once
        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.provider_endpoint"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_endpoint WHERE endpoint_type = 'DIRECT' AND endpoint = 'test@direct.example.org' AND is_affiliated = false AND use_code IS NULL"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_endpoint WHERE endpoint_type = 'FHIR' AND endpoint = 'https://fhir.example.org/r4' AND is_affiliated AND affiliation_name = 'ACME HEALTH SYSTEM' AND use_code = 'HIE' AND use_description = 'Health Information Exchange'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_endpoint WHERE endpoint_type = 'OTHERS' AND is_affiliated IS NULL"));
    }
}
