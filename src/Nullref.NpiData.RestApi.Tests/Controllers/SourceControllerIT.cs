using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

public class SourceControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper) : IntegrationTestBase(factory, outputHelper)
{
    private static string DomainPath => $"{BaseApiUrl}{SourceController.ControllerMainPath}";

    private record SourceDto(string Kind, string Name, string Publisher, string Group, string KeyedBy, string State, int? CadenceHours, string? OfficialUrl, string? LastLoadedTimestamp);
    private record GroupDto(string Title, string Value, List<SourceDto> Sources);
    private record CatalogDto(int SourceCount, int LoadedCount, int FreshCount, int StaleCount, List<GroupDto> Groups);

    [Fact]
    public async Task Get_Anonymous_ListsEverySourceInGroups()
    {
        var catalog = await ReadOk<CatalogDto>(await _client.GetAsync(DomainPath));

        var sources = catalog.Groups.SelectMany(x => x.Sources).ToList();
        Assert.Equal(catalog.SourceCount, sources.Count);
        Assert.True(sources.Count >= 40);
        Assert.Equal(sources.Count, sources.Select(x => x.Kind).Distinct().Count());
        Assert.All(sources, x => Assert.False(string.IsNullOrWhiteSpace(x.Publisher)));
        Assert.Contains(sources, x => x.Kind == "NppesFull" && x.State != "Unknown");
    }

    [Fact]
    public async Task Get_CountsTheSeededLoads()
    {
        var catalog = await ReadOk<CatalogDto>(await _client.GetAsync(DomainPath));

        Assert.Equal(2, catalog.LoadedCount); // the fixture seeds one NPPES full and one taxonomy load; the failed weekly does not count
    }

    [Fact]
    public async Task GetSource_KnownName_ReturnsIt()
    {
        var source = await ReadOk<SourceDto>(await _client.GetAsync($"{DomainPath}/OigLeie"));

        Assert.Equal("OigLeie", source.Kind);
        Assert.Equal("Missing", source.State);
    }

    [Fact]
    public async Task GetSource_NotASource_IsUnprocessable()
    {
        var response = await _client.GetAsync($"{DomainPath}/NotASource");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Get_CarriesNoProviderData()
    {
        var body = await (await _client.GetAsync(DomainPath)).Content.ReadAsStringAsync();

        Assert.DoesNotContain("lastName", body, StringComparison.OrdinalIgnoreCase);
    }
}
