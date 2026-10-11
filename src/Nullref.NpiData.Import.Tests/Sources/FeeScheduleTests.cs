using System.IO.Compression;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.FeeSchedule;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>
/// The Medicare Physician Fee Schedule importer (plan W6) against the real 2026 CMS GPCI and county files and a sample of the relative value file (the
/// code descriptions in the sample are replaced, they belong to the AMA).
/// </summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class FeeScheduleTests
{
    private static string Sample(string name) => Path.Combine(AppContext.BaseDirectory, "Samples", "fee-schedule", name);

    private static string Folder() => Path.Combine(AppContext.BaseDirectory, "Samples", "fee-schedule");

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static FeeScheduleImporter Importer() => new(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System);

    [Fact]
    public void Rvu_KeepsOnlyPayableCodes_AndNaMeansNoAmount()
    {
        var (rows, skipped, release) = FeeScheduleFiles.ReadRvu(new StreamReader(Sample("PPRRVU2026_Oct_nonQPP.csv")));

        // status I, X and E are left out; A, R and T are payable
        Assert.Equal(3, skipped);
        Assert.Equal(["27447", "36591", "71046", "90471", "93000", "99211", "99213", "99214"], rows.Select(x => x.HcpcsCode).ToList());
        Assert.Equal("08/26/2026", release?.Replace("RELEASED ", string.Empty));

        var knee = rows.Single(x => x.HcpcsCode == "27447");
        Assert.Null(knee.NonFacilityPeRvu);
        Assert.Equal(11.58m, knee.FacilityPeRvu);
        Assert.Equal("090", knee.GlobalDays);
        Assert.Equal(33.4009m, knee.ConversionFactor);

        var injection = rows.Single(x => x.HcpcsCode == "36591");
        Assert.Equal("T", injection.Status);
        Assert.Equal(0.90m, injection.NonFacilityPeRvu);
        Assert.Null(injection.FacilityPeRvu);

        Assert.Equal("26", rows.Single(x => x.HcpcsCode == "71046").Modifier);
        Assert.Null(rows.Single(x => x.HcpcsCode == "99213").Modifier);
    }

    [Fact]
    public void Rvu_AFileWhoseColumnsMoved_IsRefused()
    {
        var text = File.ReadAllText(Sample("PPRRVU2026_Oct_nonQPP.csv"));
        var shifted = text.Replace("HCPCS,MOD,DESCRIPTION,CODE,PAYMENT,RVU,PE RVU", "HCPCS,MOD,DESCRIPTION,CODE,PAYMENT,PE RVU,RVU", StringComparison.Ordinal);
        var ex = Assert.Throws<FeeScheduleFormatException>(() => FeeScheduleFiles.ReadRvu(new StringReader(shifted)));
        Assert.Contains("layout changed", ex.Message);
        Assert.Throws<FeeScheduleFormatException>(() => FeeScheduleFiles.ReadRvu(new StringReader("a,b,c\n1,2,3\n")));
    }

    [Fact]
    public void Gpci_UsesTheWorkIndexWithTheFloor_AndReadsBothYearsLayouts()
    {
        var gpci = FeeScheduleFiles.ReadGpci(new StreamReader(Sample("GPCI2026.csv")));
        Assert.Equal(109, gpci.Count);
        var alabama = gpci.Single(x => x.State == "AL");
        Assert.Equal(("10112", "00", "ALABAMA"), (alabama.CarrierNumber, alabama.LocalityCode, alabama.Name));
        Assert.Equal((1.000m, 0.875m, 0.566m), (alabama.Work, alabama.PracticeExpense, alabama.Malpractice));

        // the footnote star is not part of the name; Alaska's floor of 1.5
        Assert.Equal("ALASKA", gpci.Single(x => x.State == "AK").Name);
        Assert.Equal(1.500m, gpci.Single(x => x.State == "AK").Work);

        var older = FeeScheduleFiles.ReadGpci(new StreamReader(Path.Combine(AppContext.BaseDirectory, "Samples", "fee-schedule-2025", "GPCI2025.csv")));
        Assert.Equal(0.869m, older.Single(x => x.State == "AL").PracticeExpense);
        Assert.Equal(1m, older.Single(x => x.State == "AL").Work);
    }

    [Fact]
    public void Amount_IsTheCmsFormula_RoundedToTheCent()
    {
        var gpci = FeeScheduleFiles.ReadGpci(new StreamReader(Sample("GPCI2026.csv")));
        var (rows, _, _) = FeeScheduleFiles.ReadRvu(new StreamReader(Sample("PPRRVU2026_Oct_nonQPP.csv")));
        var office = rows.Single(x => x.HcpcsCode == "99213");

        // Alabama: (1.30 x 1.000 + 1.46 x 0.875 + 0.09 x 0.566) x 33.4009 = 87.79 ; facility (1.30 + 0.33 x 0.875 + 0.09 x 0.566) x 33.4009 = 54.77
        var alabama = gpci.Single(x => x.State == "AL");
        Assert.Equal(87.79m, FeeScheduleCalculator.Amount(office.WorkRvu, office.NonFacilityPeRvu, office.MalpracticeRvu, alabama, office.ConversionFactor));
        Assert.Equal(54.77m, FeeScheduleCalculator.Amount(office.WorkRvu, office.FacilityPeRvu, office.MalpracticeRvu, alabama, office.ConversionFactor));

        // Manhattan: (1.30 x 1.064 + 1.46 x 1.162 + 0.09 x 1.586) x 33.4009 = 107.63
        var manhattan = gpci.Single(x => x.State == "NY" && x.LocalityCode == "01");
        Assert.Equal(107.63m, FeeScheduleCalculator.Amount(office.WorkRvu, office.NonFacilityPeRvu, office.MalpracticeRvu, manhattan, office.ConversionFactor));

        // not applicable stays null, it is not zero
        Assert.Null(FeeScheduleCalculator.Amount(1m, null, 1m, alabama, 33m));
    }

    [Fact]
    public void Counties_EveryCountyIsInExactlyOneLocality_AndNothingIsGuessed()
    {
        var lines = LocalityCountyResolver.ReadLines(new StreamReader(Sample("26LOCCO.csv")));
        var result = LocalityCountyResolver.Resolve(lines, CountyDirectory.All);

        // every one of the 3,221 counties of the map is in one locality, none twice
        var fips = result.Counties.Select(x => x.CountyFips).ToList();
        Assert.Equal(fips.Count, fips.Distinct().Count());
        var missing = CountyDirectory.All.Select(x => x.Fips).Except(fips).ToList();
        Assert.Empty(missing);
        Assert.Equal(CountyDirectory.All.Count, fips.Count);

        // the only lines that cannot resolve are the territories the map does not draw
        Assert.All(result.Unresolved, x => Assert.Contains("VI", x));
        Assert.Equal(0, result.Conflicts);
    }

    [Theory]
    [InlineData("13121", "10212", "01")] // Fulton: Atlanta
    [InlineData("13129", "10212", "99")] // Gordon: rest of Georgia
    [InlineData("06037", "01182", "18")] // Los Angeles (the file misspells "Orange")
    [InlineData("06059", "01182", "18")] // Orange County, from "LOS ANGELES /ORAGNGE CNTY"
    [InlineData("12086", "09102", "04")] // Miami-Dade, from "DADE"
    [InlineData("11001", "12202", "01")] // the District
    [InlineData("51013", "12202", "01")] // Arlington, listed under the District's suburbs "IN VIRGINIA"
    [InlineData("24031", "12202", "01")] // Montgomery County, Maryland, "IN MARYLAND"
    [InlineData("24005", "12302", "01")] // Baltimore County
    [InlineData("24510", "12302", "01")] // Baltimore city
    [InlineData("51059", "12202", "01")] // Fairfax County
    [InlineData("51600", "12202", "01")] // Fairfax city
    [InlineData("51760", "11302", "00")] // Richmond city: the rest of Virginia
    [InlineData("29189", "05302", "01")] // St. Louis County, not the city
    [InlineData("29510", "05302", "01")] // St. Louis city
    [InlineData("29095", "05302", "02")] // Jackson: Kansas City
    [InlineData("48453", "04412", "31")] // Travis: Austin
    [InlineData("36081", "13292", "04")] // Queens
    [InlineData("36061", "13202", "01")] // Manhattan
    [InlineData("02020", "02102", "01")] // Anchorage
    public void Counties_ResolveToTheRightLocality(string fips, string carrier, string locality)
    {
        var lines = LocalityCountyResolver.ReadLines(new StreamReader(Sample("26LOCCO.csv")));
        var result = LocalityCountyResolver.Resolve(lines, CountyDirectory.All);
        var found = result.Counties.Single(x => x.CountyFips == fips);
        Assert.Equal((carrier, locality), (found.CarrierNumber, found.LocalityCode));
    }

    [Fact]
    public void Counties_ANameThatDoesNotMatchIsReported_NotGuessed()
    {
        var lines = new List<LocalityLine> { new("10112", "00", "ALABAMA", "TEST", "AUTAUGA, ATLANTIS"), new("10112", "99", "ALABAMA", "REST", "ALL OTHER COUNTIES") };
        var result = LocalityCountyResolver.Resolve(lines, CountyDirectory.All);
        Assert.Contains(result.Unresolved, x => x.Contains("ATLANTIS"));
        Assert.Equal("00", result.Counties.Single(x => x.CountyFips == "01001").LocalityCode);
        Assert.Equal("99", result.Counties.Single(x => x.CountyFips == "01003").LocalityCode);
    }

    [Fact]
    public void Plan_HasARateForEachPayableCodeAndLocality_NoneForAnAmountlessRow()
    {
        var gpci = FeeScheduleFiles.ReadGpci(new StreamReader(Sample("GPCI2026.csv")));
        var (rows, _, _) = FeeScheduleFiles.ReadRvu(new StreamReader(Sample("PPRRVU2026_Oct_nonQPP.csv")));
        var lines = LocalityCountyResolver.ReadLines(new StreamReader(Sample("26LOCCO.csv")));
        var plan = FeeScheduleImporter.Build(2026, rows, gpci, lines);

        Assert.Equal(109, plan.Localities.Count);
        Assert.Equal(8 * 109, plan.Rates.Count);
        var knee = plan.Rates.Where(x => x.HcpcsCode == "27447").ToList();
        Assert.All(knee, x => Assert.Null(x.NonFacility));
        Assert.All(knee, x => Assert.NotNull(x.Facility));
        Assert.Equal(87.79m, plan.Rates.Single(x => x is { HcpcsCode: "99213", CarrierNumber: "10112", LocalityCode: "00" }).NonFacility);
    }

    [Fact]
    public void Locate_FindsTheNonQppFile_AndUnpacksAZipWithoutTrustingItsPaths()
    {
        using var files = FeeScheduleImporter.Locate(Folder());
        Assert.EndsWith("PPRRVU2026_Oct_nonQPP.csv", files.Rvu);
        Assert.EndsWith("GPCI2026.csv", files.Gpci, StringComparison.Ordinal);

        var zip = Path.Combine(Path.GetTempPath(), "pfs-test-" + Guid.NewGuid().ToString("N") + ".zip");
        try
        {
            using (var archive = System.IO.Compression.ZipFile.Open(zip, System.IO.Compression.ZipArchiveMode.Create))
            {
                archive.CreateEntryFromFile(Sample("PPRRVU2026_Oct_nonQPP.csv"), "PPRRVU2026_Oct_nonQPP.csv");
                archive.CreateEntryFromFile(Sample("PPRRVU2026_Oct_nonQPP.csv"), "PPRRVU2026_Oct_QPP.csv");
                archive.CreateEntryFromFile(Sample("GPCI2026.csv"), "GPCI2026.csv");
                archive.CreateEntryFromFile(Sample("26LOCCO.csv"), "../../escape/26LOCCO.csv");
                archive.CreateEntryFromFile(Sample("26LOCCO.csv"), "notes.csv");
            }

            string temp;
            using (var unpacked = FeeScheduleImporter.Locate(zip))
            {
                temp = unpacked.Temp!;
                Assert.True(Directory.Exists(temp));
                Assert.EndsWith("PPRRVU2026_Oct_nonQPP.csv", unpacked.Rvu);
                Assert.StartsWith(temp, unpacked.Locality);
                Assert.Equal(4, Directory.GetFiles(temp).Length); // the two relative value files, the GPCI file and the county file: not notes.csv
            }

            Assert.False(Directory.Exists(temp));
        }
        finally
        {
            File.Delete(zip);
        }
    }

    [Fact]
    public async Task DryRun_ReadsAndCountsWithoutADatabase()
    {
        var result = await new FeeScheduleImporter(string.Empty, NullLoggerFactory.Instance, TimeProvider.System)
            .Run(new FeeScheduleOptions { Path = Folder(), Year = 2026, DryRun = true });
        Assert.False(result.Written);
        Assert.Equal(109, result.Localities);
        Assert.Equal(8 * 109, result.Rates);
        Assert.Equal(3221, result.Counties);
    }

    [PostgresFact]
    public async Task Import_ReplacesTheYear_KeepsThePreviousYear_AndDropsOlderOnes()
    {
        await Scalar("WITH a AS (DELETE FROM public.fee_schedule_rate RETURNING 1), b AS (DELETE FROM public.fee_schedule_locality_county RETURNING 1), c AS (DELETE FROM public.fee_schedule_locality RETURNING 1), e AS (DELETE FROM public.import_run_error WHERE import_run_id IN (SELECT id FROM public.import_run WHERE file_kind = 53) RETURNING 1) SELECT (SELECT count(*) FROM e)");
        await Scalar("DELETE FROM public.import_run WHERE file_kind = 53 RETURNING 0");

        var first = await Importer().Run(new FeeScheduleOptions { Path = Folder(), Year = 2026 });
        Assert.True(first.Written);
        Assert.Equal(8 * 109, await Scalar("SELECT count(*) FROM public.fee_schedule_rate WHERE year = 2026"));
        Assert.Equal(109, await Scalar("SELECT count(*) FROM public.fee_schedule_locality WHERE year = 2026"));
        Assert.Equal(3221, await Scalar("SELECT count(*) FROM public.fee_schedule_locality_county WHERE year = 2026"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.fee_schedule_rate WHERE year = 2026 AND hcpcs_code = '99213' AND carrier_number = '10112' AND locality_code = '00' AND non_facility_amount = 87.79 AND facility_amount = 54.77"));
        Assert.Equal(109, await Scalar("SELECT count(*) FROM public.fee_schedule_rate WHERE hcpcs_code = '27447' AND non_facility_amount IS NULL AND facility_amount IS NOT NULL"));

        // the run is recorded with the year and the release date
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.import_run WHERE file_kind = 53 AND status = 2 AND source_data_year = 2026 AND inserted = 872 AND source_as_of_date = '2026-08-26'"));

        // loading the same year again replaces it, it does not double it
        await Importer().Run(new FeeScheduleOptions { Path = Folder(), Year = 2026 });
        Assert.Equal(8 * 109, await Scalar("SELECT count(*) FROM public.fee_schedule_rate WHERE year = 2026"));

        // a second year sits next to it; a third pushes the oldest out
        await Importer().Run(new FeeScheduleOptions { Path = Folder(), Year = 2025 });
        Assert.Equal(2, await Scalar("SELECT count(DISTINCT year) FROM public.fee_schedule_rate"));
        await Importer().Run(new FeeScheduleOptions { Path = Folder(), Year = 2027 });
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.fee_schedule_rate WHERE year = 2025"));
        Assert.Equal(2, await Scalar("SELECT count(DISTINCT year) FROM public.fee_schedule_locality"));
    }

    [PostgresFact]
    public async Task Import_ABadFolder_FailsTheRunAndLeavesTheTablesAlone()
    {
        await Importer().Run(new FeeScheduleOptions { Path = Folder(), Year = 2026 });
        var before = await Scalar("SELECT count(*) FROM public.fee_schedule_rate");

        var empty = Directory.CreateTempSubdirectory();
        try
        {
            await Assert.ThrowsAsync<FileNotFoundException>(() => Importer().Run(new FeeScheduleOptions { Path = empty.FullName, Year = 2026 }));
        }
        finally
        {
            empty.Delete(true);
        }

        Assert.Equal(before, await Scalar("SELECT count(*) FROM public.fee_schedule_rate"));
    }
}
