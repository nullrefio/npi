using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

/// <summary>Staffing demand (executive release, V5.2). The mock data holds no cost report or nursing home hours, so the lists are empty; the service tests hold the content.</summary>
public class StaffingControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper) : IntegrationTestBase(factory, outputHelper)
{
    private static string DomainPath => $"{BaseApiUrl}{StaffingController.ControllerMainPath}";

    private record HospitalRowDto(string Ccn, decimal ContractLaborShare, bool IsOutlier);

    private record SummaryDto(object Hospitals, object NursingHomes, List<object> States);

    [Theory]
    [InlineData("hospitals")]
    [InlineData("hospitals?state=GA&outliers=true&order=ContractLabor,Desc")]
    [InlineData("nursing-homes")]
    [InlineData("nursing-homes?state=ga&ownerFlag=PrivateEquity&chainId=419")]
    public async Task Lists_AreOkAndEmptyWithoutTheFiles(string path)
    {
        var page = await ReadOk<PagedResponse<HospitalRowDto>>(await _client.GetAsync($"{DomainPath}/{path}"));

        Assert.Empty(page.Items);
    }

    [Fact]
    public async Task Summary_ReturnsTheSections()
    {
        var summary = await ReadOk<SummaryDto>(await _client.GetAsync($"{DomainPath}/summary"));

        Assert.NotNull(summary.Hospitals);
        Assert.NotNull(summary.NursingHomes);
        Assert.Empty(summary.States);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{DomainPath}/summary?state=GA")).StatusCode);
    }

    [Theory]
    [InlineData("hospitals?state=ZZZ")]
    [InlineData("hospitals?cbsa=12")]
    [InlineData("hospitals?pageSize=500")]
    [InlineData("hospitals?providerType=0")]
    [InlineData("nursing-homes?ownerFlag=ForProfit")]
    [InlineData("nursing-homes?chainId=0")]
    [InlineData("summary?state=Georgia")]
    public async Task BadQueries_AreRejected(string query)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.GetAsync($"{DomainPath}/{query}")).StatusCode);
    }
}
