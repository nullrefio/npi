using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>The 340B and VA facility sources (plan W8) against sample files and a real database. Neither source was run against its real service.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class FacilitySourcesTests
{
    private static string Sample(string name) => Path.Combine(AppContext.BaseDirectory, "Samples", name);

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static Task<SnapshotImportResult> Import(IImportSource source, string file) =>
        new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run((ISnapshotImportSource)source, new SnapshotImportOptions { File = file });

    private static async Task Reset(string table, int kind) =>
        await Scalar($"WITH a AS (DELETE FROM public.{table} RETURNING 1), b AS (DELETE FROM public.import_run_error WHERE import_run_id IN (SELECT id FROM public.import_run WHERE file_kind = {kind}) RETURNING 1), c AS (DELETE FROM public.import_run WHERE file_kind = {kind} RETURNING 1) SELECT 0");

    [Fact]
    public void Registry_KnowsBothSources_AndTheyAreNotKeyedByNpi()
    {
        Assert.Same(Hrsa340BSource.Instance, SourceRegistry.Find("Hrsa340B"));
        Assert.Same(VaFacilitiesSource.Instance, SourceRegistry.Find("vafacilities"));
        Assert.Equal(48, (int)Hrsa340BSource.Instance.Kind);
        Assert.Equal(49, (int)VaFacilitiesSource.Instance.Kind);
        Assert.Null(Hrsa340BSource.Instance.MatchTable);
        Assert.Null(VaFacilitiesSource.Instance.MatchTable);
        Assert.Contains(nameof(ImportFileKindConstants.Hrsa340B), RefreshPlanner.Order);
        Assert.Contains(nameof(ImportFileKindConstants.VaFacilities), RefreshPlanner.Order);
    }

    [PostgresFact]
    public async Task Hrsa340B_StoresEntities_LinksOnlyAWellFormedCcn_AndCollapsesRepeats()
    {
        await Reset("facility340b_entity", 48);

        var result = await Import(Hrsa340BSource.Instance, Sample("hrsa-340b-sample.csv"));

        // 6 rows: the repeat of DSH110001 collapses, the entity without a name is rejected
        Assert.True(result.Finished);
        Assert.Equal(6, result.RowsRead);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(1, result.Counters["ccn_unusable"]);
        Assert.Equal(1, result.Counters["zip_invalid"]);
        Assert.Equal(1, result.Counters["pharmacy_count_unreadable"]);
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.facility340b_entity"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.facility340b_entity WHERE entity340b_id = 'DSH110001' AND ccn = '110001' AND zip5 = '30342' AND name = 'SAMPLE GENERAL HOSPITAL' AND contract_pharmacy_count = 12 AND participating_since = '2005-01-01Z' AND terminated_date IS NULL"));
        // a five digit Medicare number is padded to a CCN
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.facility340b_entity WHERE entity340b_id = 'CAH340002' AND ccn = '010033'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.facility340b_entity WHERE entity340b_id = 'FQHC00003' AND ccn IS NULL AND terminated_date = '2022-12-31Z' AND participating_since = '2012-04-01Z'"));
        // a malformed CCN, a short ZIP and a non-number pharmacy count are left empty, not guessed
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.facility340b_entity WHERE entity340b_id = 'SCH000005' AND ccn IS NULL AND zip5 IS NULL"));

        var second = await Import(Hrsa340BSource.Instance, Sample("hrsa-340b-sample.csv"));
        Assert.Equal(4, second.Inserted);
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.facility340b_entity"));
    }

    [Fact]
    public void Hrsa340B_AcceptsTheLikelyAlternateHeaderSpellings()
    {
        var aliases = Hrsa340BSource.Instance.Columns.Aliases;
        Assert.Equal(Hrsa340BSource.EntityId, aliases["Covered Entity ID"]);
        Assert.Equal(Hrsa340BSource.MedicareNumber, aliases["CCN"]);
        Assert.Equal(Hrsa340BSource.StartDate, aliases["Participation Start Date"]);
    }

    [Fact]
    public async Task VaFetcher_ConvertsAPage_QuotesFields_AndReportsThePageCount()
    {
        var json = await File.ReadAllTextAsync(Sample("va-facilities-sample.json"));
        var writer = new StringWriter();

        var (rows, pages) = await VaFetcher.WriteCsv(json, writer);

        // the row with no id is skipped; the one without an address keeps empty cells
        Assert.Equal(3, rows);
        Assert.Equal(3, pages);
        var lines = writer.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal("\"vha_508\",\"Atlanta VA Medical Center\",\"VA Medical Center (VAMC)\",\"1670 Clairmont Road\",\"Decatur\",\"GA\",\"30033-4004\",\"33.7727\",\"-84.3166\",\"404-321-6111\",\"Primary Care; Mental Health Care\"", lines[0]);
        Assert.Contains("\"Atlanta VA Medical Center, \"\"Annex\"\"\"", lines[1]);
        Assert.StartsWith("\"vha_999\",\"Sample Clinic Without Address\",\"Outpatient Clinic\",\"\",\"\",\"\",\"\",\"45.5\",\"-122.6\"", lines[2]);
    }

    [Fact]
    public async Task VaFetcher_RejectsAnAnswerWithoutData_AndNeverPutsTheKeyInTheMessage()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => VaFetcher.WriteCsv("{\"errors\":[]}", new StringWriter()));

        var handler = new StubHandler(System.Net.HttpStatusCode.Forbidden);
        using var http = new HttpClient(handler);
        var path = Path.Combine(Path.GetTempPath(), $"va-{Guid.NewGuid():N}.csv");
        try
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => VaFetcher.Run(http, "SECRET-KEY", path, new StringWriter(), CancellationToken.None));
            Assert.Contains("403", ex.Message);
            Assert.DoesNotContain("SECRET-KEY", ex.Message);
            Assert.Equal("SECRET-KEY", handler.Seen!.Headers.GetValues("apikey").Single());
            Assert.DoesNotContain("SECRET-KEY", handler.Seen.RequestUri!.ToString());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task VaFetcher_PagesUntilTheLastPage()
    {
        var json = await File.ReadAllTextAsync(Sample("va-facilities-sample.json"));
        var handler = new StubHandler(System.Net.HttpStatusCode.OK, json);
        using var http = new HttpClient(handler);
        var path = Path.Combine(Path.GetTempPath(), $"va-{Guid.NewGuid():N}.csv");
        try
        {
            var total = await VaFetcher.Run(http, "k", path, new StringWriter(), CancellationToken.None);
            Assert.Equal(9, total);
            Assert.Equal(3, handler.Calls);
            Assert.Equal(1 + 9, (await File.ReadAllLinesAsync(path)).Length);
            Assert.Equal(string.Join(',', VaFacilitiesSource.Header), (await File.ReadAllLinesAsync(path))[0]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [PostgresFact]
    public async Task VaFacilities_FetchedFileImports_WithCoordinatesAndServices()
    {
        await Reset("va_facility", 49);
        var json = await File.ReadAllTextAsync(Sample("va-facilities-sample.json"));
        var path = Path.Combine(Path.GetTempPath(), $"VaFacilities-{Guid.NewGuid():N}.csv");
        try
        {
            await using (var stream = new FileStream(path, FileMode.Create))
            await using (var writer = new StreamWriter(stream, new UTF8Encoding(false)) { NewLine = "\r\n" })
            {
                await writer.WriteLineAsync(string.Join(',', VaFacilitiesSource.Header));
                await VaFetcher.WriteCsv(json, writer);
            }

            var result = await Import(VaFacilitiesSource.Instance, path);

            Assert.True(result.Finished);
            Assert.Equal(3, result.RowsRead);
            Assert.Equal(1, result.Counters["no_coordinates"]);
            Assert.Equal(3, await Scalar("SELECT count(*) FROM public.va_facility"));
            Assert.Equal(1, await Scalar("SELECT count(*) FROM public.va_facility WHERE va_facility_id = 'vha_508' AND zip5 = '30033' AND latitude > 33.77 AND longitude < -84.31 AND phone = '4043216111' AND services = 'Primary Care; Mental Health Care' AND state = 'GA'"));
            Assert.Equal(1, await Scalar("SELECT count(*) FROM public.va_facility WHERE va_facility_id = 'vha_508GA' AND latitude IS NULL"));
            Assert.Equal(1, await Scalar("SELECT count(*) FROM public.va_facility WHERE va_facility_id = 'vha_999' AND state IS NULL AND latitude = 45.5"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed class StubHandler(System.Net.HttpStatusCode status, string body = "{}") : HttpMessageHandler
    {
        public HttpRequestMessage? Seen { get; private set; }

        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Seen = request;
            Calls++;
            // each page reports page 1 of 3, so the fetcher follows its own page counter
            var page = request.RequestUri!.Query.Contains("page=3", StringComparison.Ordinal) ? 3 : 0;
            var text = page == 3 ? body.Replace("\"currentPage\": 1", "\"currentPage\": 3", StringComparison.Ordinal) : body;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(text) });
        }
    }
}
