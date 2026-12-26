using Microsoft.Extensions.Configuration;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Utilities;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>Bulk verify and CSV export (W4): every status, the license columns, the as-of columns, the caps and the CSV edge cases.</summary>
public class ProviderBulkTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private static readonly string UnknownNpi = NpiValidator.Complete("100000999");

    private static FeatureSettings Features(bool bulkVerify = true)
        => FeatureSettings.From(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Features:BulkVerify"] = bulkVerify ? "true" : "false" }).Build());

    private ProviderBulkService Service(bool bulkVerify = true) => GetService<ProviderBulkService>(ProviderService(), Features(bulkVerify));

    private static ProviderVerifyBatchRowModel Row(string? npi, string? lastName = null, string? state = null, string? number = null)
        => new() { Npi = npi, LastName = lastName, LicenseState = state, LicenseNumber = number };

    /// <summary>The result as header-keyed records.</summary>
    private static List<Dictionary<string, string>> Parse(ProviderBulkCsvModel csv)
    {
        var records = BulkCsv.Read(System.Text.Encoding.UTF8.GetString(csv.Content));
        var header = records[0];
        return records.Skip(1).Select(r => header.Select((h, i) => (h, v: i < r.Count ? r[i] : string.Empty)).ToDictionary(x => x.h, x => x.v)).ToList();
    }

    private async Task<List<Dictionary<string, string>>> Verify(params ProviderVerifyBatchRowModel[] rows)
        => Parse(await Service().Verify(new ProviderVerifyBatchModel { Rows = [.. rows] }));

    private void AddRun(ImportFileKindConstants kind, DateTime finished)
    {
        context.ImportRun.Add(new DbEntity.ImportRun
        {
            FileName = kind + ".csv", FileKind = kind, StartedTimestamp = finished.AddMinutes(-5), FinishedTimestamp = finished, Status = ImportRunStatusConstants.Succeeded,
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Verify_Off_AnswersNotFound()
    {
        var service = Service(bulkVerify: false);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.Verify(new ProviderVerifyBatchModel { Rows = [Row(MockNpis.SmithJane)] }));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.Verify(new ProviderVerifyBatchCsvModel { Csv = MockNpis.SmithJane }));
    }

    [Fact]
    public async Task Verify_EveryStatus_HasItsOwnColumnsAndTheRowNumber()
    {
        var rows = await Verify(
            Row(MockNpis.SmithJane, "smith"),
            Row(MockNpis.AdamsCarlDeactivated, "Adams"),
            Row(UnknownNpi, "Nobody"),
            Row("1234567890"),
            Row(null),
            Row(MockNpis.SmithJane, "Jones"));

        Assert.Equal(["1", "2", "3", "4", "5", "6"], rows.Select(r => r["row"]));

        var active = rows[0];
        Assert.Equal(["Yes", "Yes", "Active", "Yes"], [active["npi_valid"], active["found"], active["status"], active["last_name_match"]]);
        Assert.NotEmpty(active["name"]);
        Assert.NotEmpty(active["primary_taxonomy"]);
        Assert.Equal(string.Empty, active["deactivation_date"]);

        var deactivated = rows[1];
        Assert.Equal(["Yes", "Deactivated", "2020-06-30", "Yes"], [deactivated["found"], deactivated["status"], deactivated["deactivation_date"], deactivated["last_name_match"]]);

        var unknown = rows[2];
        Assert.Equal(["Yes", "No", "NotFound", "No", string.Empty, string.Empty], [unknown["npi_valid"], unknown["found"], unknown["status"], unknown["last_name_match"], unknown["name"], unknown["excluded"]]);

        var badCheckDigit = rows[3];
        Assert.Equal(["No", "No", "NotFound", "NotProvided"], [badCheckDigit["npi_valid"], badCheckDigit["found"], badCheckDigit["status"], badCheckDigit["last_name_match"]]);

        Assert.Equal(["No", "No", "NotFound"], [rows[4]["npi_valid"], rows[4]["found"], rows[4]["status"]]);
        Assert.Equal("No", rows[5]["last_name_match"]);
    }

    [Fact]
    public async Task Verify_Exclusion_IsCurrentOnlyAndNamesTheLists()
    {
        AddRun(ImportFileKindConstants.OigLeie, new DateTime(2026, 9, 10, 3, 0, 0, DateTimeKind.Utc));

        var rows = await Verify(Row(MockNpis.SmithersAlan), Row(MockNpis.BakerDanaReactivated), Row(MockNpis.SmithJane), Row(MockNpis.LeeSam));

        Assert.Equal("Yes", rows[0]["excluded"]);
        Assert.Equal(["Yes", "SAM"], [rows[3]["excluded"], rows[3]["exclusion_sources"]]);
        Assert.Equal("LEIE;SAM;MEDICAID-IA", rows[0]["exclusion_sources"]);
        Assert.Equal(["No", string.Empty], [rows[1]["excluded"], rows[1]["exclusion_sources"]]);
        Assert.Equal("No", rows[2]["excluded"]);
        Assert.All(rows, r => Assert.Equal("2026-09-10", r["as_of_oig_leie"]));
    }

    [Fact]
    public async Task Verify_ExclusionFileNeverLoaded_SaysNotLoadedRatherThanNo()
    {
        var row = Assert.Single(await Verify(Row(MockNpis.SmithJane)));

        Assert.Equal("NotLoaded", row["excluded"]);
        Assert.Equal(string.Empty, row["as_of_oig_leie"]);
    }

    [Fact]
    public async Task Verify_MedicareStatus_Revoked_OptedOut_Enrolled_NoData()
    {
        var rows = await Verify(Row(MockNpis.PatelAnilMd), Row(MockNpis.SmithJohn), Row(MockNpis.SmithJane), Row(MockNpis.LeeSam));

        Assert.Equal(["Revoked", "OptedOut", "Enrolled", "NoData"], rows.Select(r => r["medicare_status"]));
    }

    [Fact]
    public async Task Verify_License_FoundNotFoundNotLoadedNotProvided()
    {
        AddRun(ImportFileKindConstants.StateBoardTx, new DateTime(2026, 9, 5, 4, 0, 0, DateTimeKind.Utc));

        var rows = await Verify(
            Row(MockNpis.SmithRobertDallas, null, "TX", "50505"),
            Row(MockNpis.SmithRobertDallas, null, "tx", "00-70707"),
            Row(MockNpis.SmithRobertDallas, null, "TX", "99999"),
            Row(MockNpis.SmithRobertDallas, null, "GA", "12345"),
            Row(MockNpis.SmithRobertDallas, null, "TX", null),
            Row(MockNpis.SmithRobertDallas, null, "TX", "11111"));

        Assert.Equal(["Yes", "Active", "2027-06-30", "2026-09-05"], [rows[0]["license_found"], rows[0]["license_status"], rows[0]["license_expiration"], rows[0]["as_of_license_board"]]);
        Assert.Equal(["Yes", "2026-01-31"], [rows[1]["license_found"], rows[1]["license_expiration"]]);
        Assert.Equal(["No", string.Empty, string.Empty], [rows[2]["license_found"], rows[2]["license_status"], rows[2]["license_expiration"]]);
        Assert.Equal(["NotLoaded", "NotLoaded", "NotLoaded", string.Empty], [rows[3]["license_found"], rows[3]["license_status"], rows[3]["license_expiration"], rows[3]["as_of_license_board"]]);
        Assert.Equal("NotProvided", rows[4]["license_found"]);
        Assert.Equal(["Yes", "Inactive", string.Empty], [rows[5]["license_found"], rows[5]["license_status"], rows[5]["license_expiration"]]);
    }

    [Fact]
    public async Task Verify_AsOf_NppesIsTheLatestOfFullAndWeekly_AndEachCmsSourceHasItsOwnColumn()
    {
        AddRun(ImportFileKindConstants.NppesWeekly, new DateTime(2026, 10, 4, 6, 0, 0, DateTimeKind.Utc));
        AddRun(ImportFileKindConstants.CmsRevoked, new DateTime(2026, 9, 20, 1, 0, 0, DateTimeKind.Utc));

        var row = Assert.Single(await Verify(Row(MockNpis.SmithJane)));

        Assert.Equal("2026-10-04", row["as_of_nppes"]);
        Assert.Equal("2026-09-20", row["as_of_cms_revoked"]);
        Assert.Equal(string.Empty, row["as_of_cms_enrollment"]);
        Assert.Equal(string.Empty, row["as_of_cms_opt_out"]);
    }

    [Fact]
    public async Task Verify_DuplicateAndMixedCaseInput_GivesOneOutputRowPerInputRow()
    {
        var rows = await Verify(Row(" " + MockNpis.SmithJane + " "), Row(MockNpis.SmithJane), Row(MockNpis.SmithJane));

        Assert.Equal(3, rows.Count);
        Assert.All(rows, r => Assert.Equal(MockNpis.SmithJane, r["npi"]));
    }

    [Fact]
    public async Task Verify_MoreThanOneChunk_KeepsTheOrderAndTheNumbering()
    {
        var npis = new[] { MockNpis.SmithJane, MockNpis.AdamsCarlDeactivated, UnknownNpi, MockNpis.PatelAnilMd };
        var input = Enumerable.Range(0, ProviderBulkService.ChunkRows * 2 + 7).Select(i => Row(npis[i % npis.Length])).ToArray();

        var rows = await Verify(input);

        Assert.Equal(input.Length, rows.Count);
        Assert.Equal(Enumerable.Range(1, input.Length).Select(i => i.ToString()), rows.Select(r => r["row"]));
        Assert.Equal(input.Select(x => x.Npi), rows.Select(r => r["npi"]));
        Assert.Equal("NotFound", rows[2]["status"]);
        Assert.Equal("Deactivated", rows[ProviderBulkService.ChunkRows + 1]["status"]);
        Assert.Equal("Revoked", rows[ProviderBulkService.ChunkRows * 2 + 3]["medicare_status"]);
    }

    [Fact]
    public async Task Verify_Limits_ZeroAndOverFiveThousandRowsAreRefused()
    {
        var service = Service();

        await Assert.ThrowsAsync<RequestValidationException>(() => service.Verify(new ProviderVerifyBatchModel { Rows = [] }));
        var tooMany = Enumerable.Range(0, ProviderVerifyBatchModel.MaxRows + 1).Select(_ => Row(MockNpis.SmithJane)).ToList();
        await Assert.ThrowsAsync<RequestValidationException>(() => service.Verify(new ProviderVerifyBatchModel { Rows = tooMany }));
        var exactly = tooMany.Take(ProviderVerifyBatchModel.MaxRows).ToList();
        Assert.Equal(ProviderVerifyBatchModel.MaxRows, (await service.Verify(new ProviderVerifyBatchModel { Rows = exactly })).RowCount);
    }

    [Fact]
    public async Task Verify_Csv_ReadsHeaderColumnsByNameInAnyOrderAndCase()
    {
        var csv = $"Last Name,NPI,License-State,license_number,ignored\r\nSmith,{MockNpis.SmithJane},,,x\r\n\"Jones\",{MockNpis.JonesMaria},TX,44444,y\r\n\r\n";

        var rows = Parse(await Service().Verify(new ProviderVerifyBatchCsvModel { Csv = csv }));

        Assert.Equal(2, rows.Count);
        Assert.Equal(["Yes", "NotProvided"], [rows[0]["last_name_match"], rows[0]["license_found"]]);
        Assert.Equal("Yes", rows[1]["last_name_match"]);
    }

    [Fact]
    public async Task Verify_Csv_PlainListOfNpisWithNoHeaderIsAccepted()
    {
        var rows = Parse(await Service().Verify(new ProviderVerifyBatchCsvModel { Csv = $"﻿{MockNpis.SmithJane}\n{MockNpis.AdamsCarlDeactivated}" }));

        Assert.Equal(["Active", "Deactivated"], rows.Select(r => r["status"]));
    }

    [Theory]
    [InlineData("name,city\nSmith,Atlanta")]
    [InlineData("npi\n")]
    [InlineData("   ")]
    [InlineData("npi,last_name\n1234567890,\"unclosed")]
    public async Task Verify_Csv_UnusableFilesAreRefusedWithAMessage(string csv)
        => await Assert.ThrowsAsync<RequestValidationException>(() => Service().Verify(new ProviderVerifyBatchCsvModel { Csv = csv }));

    [Fact]
    public async Task Verify_NameFromThePublicFile_CannotRunAsAFormulaInASpreadsheet()
    {
        var provider = context.Provider.First(x => x.Npi == MockNpis.SmithJane);
        provider.LastName = "=HYPERLINK(\"http://x\")";
        context.SaveChanges();
        context.ChangeTracker.Clear();

        var text = System.Text.Encoding.UTF8.GetString((await Service().Verify(new ProviderVerifyBatchModel { Rows = [Row(MockNpis.SmithJane)] })).Content);

        Assert.DoesNotContain(",=HYPERLINK", text);
        Assert.Contains("'=HYPERLINK", text);
    }

    [Fact]
    public async Task Export_IsTheSearchInTheSearchsOrder_WithAsOfDates()
    {
        AddRun(ImportFileKindConstants.NppesFull, new DateTime(2026, 9, 30, 0, 0, 0, DateTimeKind.Utc));
        var query = new ProviderListQueryModel { StateFilter = ["GA"] };

        var csv = await Service().Export(query);
        var rows = Parse(csv);
        var onScreen = await ProviderService().Get(new ProviderListQueryModel { StateFilter = ["GA"] });

        Assert.Equal(onScreen.Items.Select(x => x.Npi), rows.Select(r => r["npi"]));
        Assert.Equal(onScreen.TotalItems, csv.TotalMatches);
        Assert.False(csv.Truncated);
        Assert.All(rows, r => Assert.Equal("2026-09-30", r["as_of_nppes"]));
        Assert.All(rows, r => Assert.Equal("Active", r["status"]));
    }

    [Fact]
    public async Task Export_DistanceSearch_KeepsTheNearestFirstOrderAndSuppressesAddressesLikeTheScreen()
    {
        var onScreen = await ProviderService().Get(new ProviderListQueryModel { NearPostalCode = "30303", Status = ProviderStatusFilterConstants.All, PageSize = 100 });

        var csv = await Service().Export(new ProviderListQueryModel { NearPostalCode = "30303", Status = ProviderStatusFilterConstants.All, PageNumber = 7 });

        Assert.Equal(onScreen.Items.Select(x => x.Npi), Parse(csv).Select(r => r["npi"]));
        Assert.Equal(onScreen.TotalItems, csv.TotalMatches);
    }

    [Fact]
    public async Task Export_IgnoresTheCallersPaging_AndMoreThanOnePageIsOneFile()
    {
        var csv = await Service().Export(new ProviderListQueryModel { PageNumber = 3, PageSize = 5, Status = ProviderStatusFilterConstants.All });

        Assert.Equal((int)csv.TotalMatches, csv.RowCount);
        Assert.True(csv.RowCount >= MockNpis.FixedProviderCount);
    }

    [Fact]
    public async Task Export_OverTheCap_HoldsTheFirstTenThousandAndSaysSo()
    {
        var template = context.Provider.AsNoTracking().First(x => x.Npi == MockNpis.SmithJane);
        const int extra = ProviderBulkService.ExportMaxRows + 5;
        var run = context.ImportRun.First();
        for (var i = 0; i < extra; i++)
        {
            context.Provider.Add(new DbEntity.Provider
            {
                Npi = NpiValidator.Complete($"2{i:00000000}"), EntityType = template.EntityType, LastName = "ZZBULK", FirstName = "Row", SourceHash = "x",
                PracticeState = "GA", PracticePostalCode5 = "30303", LastImportRunId = run.Id,
            });
        }

        context.SaveChanges();
        context.ChangeTracker.Clear();

        var csv = await Service().Export(new ProviderListQueryModel { LastName = "ZZBULK" });

        Assert.Equal(Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Services.ProviderService.CountCap + 1, csv.TotalMatches);
        Assert.Equal(ProviderBulkService.ExportMaxRows, csv.RowCount);
        Assert.True(csv.Truncated);
        Assert.Equal(ProviderBulkService.ExportMaxRows, Parse(csv).Count);
    }

    [Fact]
    public async Task Export_NoMatches_IsJustTheHeader()
    {
        var csv = await Service().Export(new ProviderListQueryModel { LastName = "NoSuchName" });

        Assert.Equal(0, csv.RowCount);
        Assert.False(csv.Truncated);
        Assert.Single(BulkCsv.Read(System.Text.Encoding.UTF8.GetString(csv.Content)));
    }

    [Theory]
    [InlineData("a,b\r\n1,2\r\n", 2, 2)]
    [InlineData("a,\"b,c\",d\n\"x \"\"q\"\" y\",2,3", 2, 3)]
    [InlineData("\"multi\nline\",2\n3,4\n", 2, 2)]
    [InlineData("a,b\n\n\n1,2", 2, 2)]
    public void Csv_ReadsQuotesCommasLineBreaksAndBlankLines(string text, int records, int fields)
    {
        var read = BulkCsv.Read(text);

        Assert.Equal(records, read.Count);
        Assert.All(read, r => Assert.Equal(fields, r.Count));
    }

    [Fact]
    public void Csv_WriteThenRead_RoundTripsAwkwardValues()
    {
        string[] cells = ["plain", "with,comma", "with \"quote\"", "line\nbreak", string.Empty];

        var back = BulkCsv.Read(BulkCsv.Line(cells));

        Assert.Equal(cells, Assert.Single(back));
    }
}
