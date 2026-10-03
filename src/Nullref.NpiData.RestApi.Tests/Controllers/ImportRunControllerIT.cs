using Microsoft.Extensions.DependencyInjection;
using Nullref.NpiData.DataStorage;
using Nullref.NpiData.MockData;
using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

public class ImportRunControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper) : IntegrationTestBase(factory, outputHelper)
{
    private static string DomainPath => $"{BaseApiUrl}{ImportRunController.ControllerMainPath}";

    private record ErrorDto(int RowNumber, string? Npi, string Message);
    private record RunDto(Guid ImportRunId, string FileName, string FileKind, string Status, int Rejected, List<ErrorDto>? Errors);

    [Fact]
    public async Task Get_AnonymousRequest_Succeeds()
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
}
