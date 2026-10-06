using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

public class ShortageAreaControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper) : IntegrationTestBase(factory, outputHelper)
{
    private static string DomainPath => $"{BaseApiUrl}{ShortageAreaController.ControllerMainPath}";

    private record ItemsDto<T>(List<T> Items);

    private record SummaryDto(string CountyFips, string Layer, int DesignationCount, decimal? Score);

    private record DesignationDto(string Layer, string DesignationId, string Name, string DesignationType, string Status);

    private record DetailDto(string CountyFips, string? CountyName, List<DesignationDto> Designations, int ActiveProviderCount);

    [Fact]
    public async Task GetCountySummary_ReturnsRowsWithLayersAsNames()
    {
        var raw = await (await _client.GetAsync($"{DomainPath}/{ShortageAreaController.CountySummaryPath}")).Content.ReadAsStringAsync();

        Assert.Contains("\"layer\":\"PrimaryCare\"", raw);
        Assert.Contains("\"layer\":\"MedicallyUnderserved\"", raw);
    }

    [Fact]
    public async Task GetCountySummary_IsAnonymous()
    {
        var list = await ReadOk<ItemsDto<SummaryDto>>(await _client.GetAsync($"{DomainPath}/county-summary"));

        Assert.Contains(list.Items, x => x.CountyFips == "13121" && x.Layer == "PrimaryCare");
    }

    [Fact]
    public async Task GetCounty_ReturnsDesignationsAndProviderCount()
    {
        var detail = await ReadOk<DetailDto>(await _client.GetAsync($"{DomainPath}/county/13121"));

        Assert.Equal("Fulton County", detail.CountyName);
        Assert.Equal(4, detail.Designations.Count);
        Assert.True(detail.ActiveProviderCount > 0);
    }

    [Theory]
    [InlineData("1312")]
    [InlineData("1312a")]
    [InlineData("131211")]
    public async Task GetCounty_BadFips_IsNotRouted(string fips)
        => Assert.Equal(System.Net.HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/county/{fips}")).StatusCode);

    [Fact]
    public async Task ProviderSearch_CountyFipsFilter_BindsRepeatedKeys()
    {
        var response = await _client.GetAsync($"{BaseApiUrl}provider?countyFipsFilter=13121&countyFipsFilter=48201&addressType=PracticeLocation&primaryTaxonomyOnly=true&status=Active&includeOtherNames=false&pageNumber=1&pageSize=10");

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ProviderSearch_BadCountyFips_Returns422()
    {
        var response = await _client.GetAsync($"{BaseApiUrl}provider?countyFipsFilter=12&addressType=PracticeLocation&primaryTaxonomyOnly=true&status=Active&includeOtherNames=false&pageNumber=1&pageSize=10");

        Assert.Equal(System.Net.HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }
}
