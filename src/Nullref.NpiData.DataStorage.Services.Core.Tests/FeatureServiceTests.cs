using Microsoft.Extensions.Configuration;
using Nullref.NpiData.DataStorage.Services.Core.Features.Feature.Services;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

public class FeatureServiceTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private static FeatureSettings Read(params (string Key, string Value)[] values)
        => FeatureSettings.From(new ConfigurationBuilder().AddInMemoryCollection(values.Select(x => new KeyValuePair<string, string?>(x.Key, x.Value))).Build());

    [Fact]
    public void Settings_NoSection_AreOff()
    {
        var settings = Read();

        Assert.False(settings.BulkVerify);
        Assert.False(settings.ExclusionBanner);
    }

    [Fact]
    public async Task Get_ReportsEachSwitchOnItsOwn()
    {
        var model = await GetService<FeatureService>(Read(("Features:ExclusionBanner", "true"))).Get();

        Assert.True(model.ExclusionBanner);
        Assert.False(model.BulkVerify);
    }
}
