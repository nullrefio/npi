using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

/// <summary>The market brief (executive release, V2): routes, binding and the 404 and 422 cases. Anonymous, like the rest of the API.</summary>
public class MarketControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper) : IntegrationTestBase(factory, outputHelper)
{
    private static string DomainPath => $"{BaseApiUrl}{MarketController.ControllerMainPath}";

    private record AreaDto(string Level, string Name);

    private record BriefDto(AreaDto Area);

    private record SpecialtyDto(string Slug);

    private record ListDto<T>(List<T> Items);

    private record OrganizationDto(string Npi);

    [Fact]
    public async Task Specialties_IsNotCapturedByTheSlugRoute()
    {
        var response = await _client.GetAsync($"{DomainPath}/{MarketController.SpecialtiesPath}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull((await ReadOk<ListDto<SpecialtyDto>>(response)).Items);
    }

    [Fact]
    public async Task Brief_National_AndByStateMetroAndCounty()
    {
        var national = await ReadOk<BriefDto>(await _client.GetAsync($"{DomainPath}/family-medicine"));
        var state = await ReadOk<BriefDto>(await _client.GetAsync($"{DomainPath}/family-medicine?state=GA"));
        var metro = await ReadOk<BriefDto>(await _client.GetAsync($"{DomainPath}/family-medicine?cbsa=12060"));
        var county = await ReadOk<BriefDto>(await _client.GetAsync($"{DomainPath}/family-medicine?county=13121"));

        Assert.Equal(["National", "State", "Metro", "County"], new[] { national, state, metro, county }.Select(x => x.Area.Level).ToList());
    }

    [Theory]
    [InlineData("no-such-specialty")]
    [InlineData("family-medicine?state=ZZ")]
    [InlineData("family-medicine?cbsa=99999")]
    [InlineData("family-medicine?county=99999")]
    public async Task Brief_Unknown_IsNotFound(string path)
    {
        var response = await _client.GetAsync($"{DomainPath}/{path}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("family-medicine?state=GA&county=13121")]
    [InlineData("family-medicine?cbsa=12060&county=13121")]
    [InlineData("family-medicine?county=1312")]
    [InlineData("family-medicine?cbsa=abcde")]
    [InlineData("family-medicine/employers?state=GA&cbsa=12060")]
    [InlineData("family-medicine/employers?pageSize=51")]
    public async Task Brief_InvalidArea_IsUnprocessable(string path)
    {
        var response = await _client.GetAsync($"{DomainPath}/{path}");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Theory]
    [InlineData("family_medicine")]
    public async Task Brief_ASlugWithAnUnderscore_IsNotARoute(string slug)
    {
        var response = await _client.GetAsync($"{DomainPath}/{slug}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Employers_ReturnsAPagedList()
    {
        var response = await _client.GetAsync($"{DomainPath}/family-medicine/employers?state=GA");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull((await ReadOk<PagedResponse<OrganizationDto>>(response)).Items);
    }

    private record MetricDto(List<object> Counties, string Name);

    [Theory]
    [InlineData("metric?metric=SupplyPer100k&slug=family-medicine")]
    [InlineData("metric?metric=SupplyGap&group=Primary%20care")]
    [InlineData("metric?metric=RetirementExposure&slug=family-medicine")]
    public async Task Metric_BySlugOrGroup_IsOk_AndNotCapturedByTheSlugRoute(string path)
    {
        var model = await ReadOk<MetricDto>(await _client.GetAsync($"{DomainPath}/{path}"));

        Assert.NotNull(model.Counties);
        Assert.False(string.IsNullOrEmpty(model.Name));
    }

    [Theory]
    [InlineData("metric?slug=family-medicine")]
    [InlineData("metric?metric=SupplyGap")]
    [InlineData("metric?metric=SupplyGap&slug=family-medicine&group=Primary%20care")]
    [InlineData("metric?metric=Bogus&slug=family-medicine")]
    public async Task Metric_InvalidRequest_IsUnprocessable(string path)
    {
        var response = await _client.GetAsync($"{DomainPath}/{path}");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Theory]
    [InlineData("metric?metric=SupplyGap&slug=no-such-specialty")]
    [InlineData("metric?metric=SupplyGap&group=Not%20a%20field")]
    [InlineData("metric?metric=LocumReadyShare&slug=family-medicine")]
    public async Task Metric_UnknownOrSwitchedOff_IsNotFound(string path)
    {
        var response = await _client.GetAsync($"{DomainPath}/{path}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
