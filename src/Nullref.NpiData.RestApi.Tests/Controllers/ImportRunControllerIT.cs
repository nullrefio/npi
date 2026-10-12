using Microsoft.Extensions.DependencyInjection;
using Nullref.NpiData.DataStorage;
using Nullref.NpiData.MockData;
using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

public class ImportRunControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper) : IntegrationTestBase(factory, outputHelper)
{
    private static string DomainPath => $"{BaseApiUrl}{ImportRunController.ControllerMainPath}";

    private record ErrorDto(int RowNumber, string? Npi, string Message);
    private record CoverageDto(string StateCode, string ListName, int Listings, int Providers);
    private record RunDto(Guid ImportRunId, string FileName, string FileKind, string Status, int Rejected, int Unmatched, string? SourceAsOfDate, int? SourceDataYear, string? SourceUrl, List<ErrorDto>? Errors);

    [Fact]
    public async Task Get_ReturnsPage()
    {
        var page = await ReadOk<PagedResponse<RunDto>>(await _client.GetAsync(DomainPath));

        Assert.Equal(3, page.TotalItems);
        Assert.Equal(MockDataSeeder.FailedFileName, page.Items.First().FileName);
    }

    [Fact]
    public async Task Get_StatusFilter_ReturnsOnlyThatStatus()
    {
        var page = await ReadOk<PagedResponse<RunDto>>(await _client.GetAsync($"{DomainPath}?statusFilter=Failed"));

        Assert.Equal("Failed", Assert.Single(page.Items).Status);
    }

    [Fact]
    public async Task GetLatest_ReturnsTheLastSuccessfulProviderLoad()
    {
        var run = await ReadOk<RunDto>(await _client.GetAsync($"{DomainPath}/{ImportRunController.LatestPath}"));

        Assert.Equal(MockDataSeeder.FullFileName, run.FileName);
        Assert.Equal("Succeeded", run.Status);
        Assert.Equal("NppesFull", run.FileKind);
    }

    [Fact]
    public async Task GetImportRun_Failed_ReturnsItsErrors()
    {
        var page = await ReadOk<PagedResponse<RunDto>>(await _client.GetAsync($"{DomainPath}?statusFilter=Failed"));
        var id = page.Items.Single().ImportRunId;

        var run = await ReadOk<RunDto>(await _client.GetAsync($"{DomainPath}/{id}"));

        Assert.Equal(2, run.Errors!.Count);
        Assert.Contains(run.Errors, x => x.RowNumber == 4 && x.Npi == "1234567890");
    }

    [Fact]
    public async Task GetImportRun_Unknown_Returns404()
    {
        var response = await _client.GetAsync($"{DomainPath}/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetImportRun_NotAGuid_DoesNotMatchTheRoute()
    {
        var response = await _client.GetAsync($"{DomainPath}/not-a-guid");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetLatest_NoSuccessfulRun_Returns404()
    {
        using var isolated = new CustomWebApplicationFactory();
        using (var scope = isolated.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<DataContext>();
            context.ImportRun.RemoveRange(context.ImportRun.Where(x => x.Status == ImportRunStatusConstants.Succeeded));
            await context.SaveChangesAsync();
        }

        var response = await isolated.CreateClient().GetAsync($"{DomainPath}/{ImportRunController.LatestPath}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetSources_ReturnsTheLatestSucceededRunOfEachKind()
    {
        var list = await ReadOk<ListResponse<RunDto>>(await _client.GetAsync($"{DomainPath}/{ImportRunController.SourcesPath}"));

        // mock data: a succeeded NPPES full run and a succeeded taxonomy run; the weekly run failed
        Assert.Equal(["NppesFull", "NuccTaxonomy"], list.Items.Select(x => x.FileKind).Order().ToList());
        Assert.All(list.Items, x => Assert.Equal("Succeeded", x.Status));
    }

    [Fact]
    public async Task GetStateExclusionCoverage_IsAnonymousAndListsTheLoadedStates()
    {
        var list = await ReadOk<ListResponse<CoverageDto>>(await _client.GetAsync($"{DomainPath}/{ImportRunController.StateExclusionCoveragePath}"));

        Assert.Equal(["AZ", "IA", "NY"], list.Items.Select(x => x.StateCode).ToList());
        Assert.All(list.Items, x => Assert.True(x.Providers >= 1));
    }

    [Fact]
    public async Task GetLatestBySource_ReturnsThatSourcesRun()
    {
        var run = await ReadOk<RunDto>(await _client.GetAsync($"{DomainPath}/by-source/NuccTaxonomy"));

        Assert.Equal(MockDataSeeder.TaxonomyFileName, run.FileName);
        Assert.Equal(0, run.Unmatched);
    }

    [Fact]
    public async Task GetLatestBySource_NumericKindIsAccepted()
    {
        var run = await ReadOk<RunDto>(await _client.GetAsync($"{DomainPath}/by-source/{(int)ImportFileKindConstants.NppesFull}"));

        Assert.Equal("NppesFull", run.FileKind);
    }

    [Fact]
    public async Task GetLatestBySource_SourceNeverLoaded_ReturnsNotFoundError()
    {
        var run = await ReadOk<RunDto>(await _client.GetAsync($"{DomainPath}/by-source/OigLeie"));

        Assert.Equal("Not found.", Assert.Single(run.Errors!).Message);
    }

    [Fact]
    public async Task GetLatestBySource_Unknown_ReturnsNotFoundError()
    {
        var run = await ReadOk<RunDto>(await _client.GetAsync($"{DomainPath}/by-source/Unknown"));

        Assert.Equal("Not found.", Assert.Single(run.Errors!).Message);
    }

    [Fact]
    public async Task GetLatestBySource_NotAKind_Returns400Or422()
    {
        var response = await _client.GetAsync($"{DomainPath}/by-source/Nope");

        Assert.True(response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity or HttpStatusCode.NotFound, response.StatusCode.ToString());
    }
}
