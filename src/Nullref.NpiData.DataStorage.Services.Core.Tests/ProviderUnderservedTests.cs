using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The HRSA MUA/P and health center enrichment of the provider area context (X7.2): the county-level lines, the site count and the filter.</summary>
public class ProviderUnderservedTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private async Task<List<string>> Search(bool? inUnderservedCounty)
        => (await ProviderService().Get(new ProviderListQueryModel
        {
            InUnderservedCounty = inUnderservedCounty, Status = ProviderStatusFilterConstants.All, PageSize = 100,
        })).Items.Select(x => x.Npi).ToList();

    [Fact]
    public async Task Find_InACountyWithMuaP_ListsTheDesignationsInOrder()
    {
        var areas = (await ProviderService().Get(MockNpis.SmithJane)).AreaContext!.UnderservedAreas!;

        Assert.Equal(["00871", "00872"], areas.Select(x => x.DesignationId).ToList());
        Assert.All(areas, x => Assert.Equal(ShortageMapLayerConstants.MedicallyUnderserved, x.Layer));
        Assert.Equal("Mua", areas[0].DesignationType);
        Assert.Equal(55.2m, areas[0].Score);
    }

    [Fact]
    public async Task Find_InACountyWithoutMuaP_HasNullNotAnEmptyList()
    {
        var context = (await ProviderService().Get(MockNpis.SmithRobertDallas)).AreaContext;

        Assert.NotNull(context);
        Assert.Null(context!.UnderservedAreas);
    }

    [Fact]
    public async Task Find_CountsHealthCenterSitesWithinTenMiles_UsingFileCoordinatesOrTheZipCentre()
    {
        // 30342 is about 9 miles from 30303: both Atlanta sites count (one has its own coordinates, one falls back to the ZIP centre); the Austin one does not.
        Assert.Equal(2, (await ProviderService().Get(MockNpis.SmithJane)).AreaContext!.HealthCenterSitesWithin10Miles);
        Assert.Equal(0, (await ProviderService().Get(MockNpis.SmithRobertDallas)).AreaContext!.HealthCenterSitesWithin10Miles);
    }

    [Fact]
    public async Task Search_InUnderservedCounty_KeepsOnlyCountiesWithAMuaP()
    {
        var items = await Search(true);

        Assert.Contains(MockNpis.SmithJane, items);
        Assert.Contains(MockNpis.JonesMaria, items);
        Assert.DoesNotContain(MockNpis.SmithRobertDallas, items);
        Assert.DoesNotContain(MockNpis.TaylorAlex, items);
    }

    [Fact]
    public async Task Search_FalseOrUnset_AppliesNoFilter()
    {
        var all = await Search(null);

        Assert.Equal(all, await Search(false));
        Assert.Contains(MockNpis.SmithRobertDallas, all);
    }
}
