using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

public class FeatureControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper) : IntegrationTestBase(factory, outputHelper)
{
    private record FeaturesDto(bool BulkVerify, bool ExclusionBanner, bool RecruiterSignals, string? ChangeHistoryStart);

    [Fact]
    public async Task Get_Default_EveryUnreleasedFeatureIsOff()
    {
        var features = await ReadOk<FeaturesDto>(await _client.GetAsync($"api/v1/{FeatureController.ControllerMainPath}"));

        Assert.False(features.BulkVerify);
        Assert.False(features.ExclusionBanner);
        Assert.False(features.RecruiterSignals);
    }
}
