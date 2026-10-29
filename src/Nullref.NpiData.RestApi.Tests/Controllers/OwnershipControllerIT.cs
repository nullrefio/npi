using Nullref.NpiData.MockData;
using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

/// <summary>The neutral ownership explorer (executive phase 1, G5).</summary>
public class OwnershipControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper) : IntegrationTestBase(factory, outputHelper)
{
    private static string DomainPath => $"{BaseApiUrl}{OwnershipController.ControllerMainPath}";

    private record SummaryDto(int FacilityCount, List<object> Types, List<object> Flags);

    private record OwnerRowDto(string OwnerPacId, string? Name, int FacilityCount);

    private record OwnerDto(string OwnerPacId, string? Name, int FacilityCount, List<object> Facilities);

    [Fact]
    public async Task Summary_ReturnsTheCounts()
    {
        var summary = await ReadOk<SummaryDto>(await _client.GetAsync($"{DomainPath}/summary"));

        Assert.Equal(2, summary.FacilityCount);
        Assert.NotEmpty(summary.Flags);
    }

    [Fact]
    public async Task Owners_AreOrganizationsOnly()
    {
        var page = await ReadOk<PagedResponse<OwnerRowDto>>(await _client.GetAsync($"{DomainPath}/owners"));

        Assert.Equal([MockEnrichment.SharedOwnerPacId, MockEnrichment.PrivateEquityOwnerPacId], page.Items.Select(x => x.OwnerPacId).ToList());
    }

    [Fact]
    public async Task Owner_ReturnsTheFacilities_AndAPersonIsNotFound()
    {
        var owner = await ReadOk<OwnerDto>(await _client.GetAsync($"{DomainPath}/owner/{MockEnrichment.SharedOwnerPacId}"));
        Assert.Equal(2, owner.FacilityCount);
        Assert.Equal(2, owner.Facilities.Count);

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/owner/0100000010")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/owner/0999999999")).StatusCode);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("12345678901")]
    public async Task Owner_ABadPacId_IsNotARoute(string pacId)
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/owner/{pacId}")).StatusCode);
    }

    [Theory]
    [InlineData("summary?state=ZZZ")]
    [InlineData("summary?facilityType=99")]
    [InlineData("owners?flag=99")]
    [InlineData("owners?pageSize=500")]
    public async Task BadQueries_AreRejected(string query)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.GetAsync($"{DomainPath}/{query}")).StatusCode);
    }

    [Fact]
    public async Task MapPoint_OwnershipLayer_IsNotCapturedByTheLayerRoute()
    {
        var response = await _client.GetAsync($"{BaseApiUrl}{MapPointController.ControllerMainPath}/ownership?flag=PrivateEquity");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
