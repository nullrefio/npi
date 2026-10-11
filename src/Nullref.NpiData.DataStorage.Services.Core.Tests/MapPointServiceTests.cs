using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.MapPoint.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.MapPoint.Services;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The optional marker layers of the shortage map (plan W8).</summary>
public class MapPointServiceTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private MapPointService Service() => GetService<MapPointService>();

    [Fact]
    public async Task Hrsa340B_HasActiveEntitiesAtTheirZipCentre()
    {
        var items = (await Service().Get(MapPointLayers.Hrsa340B)).Items;

        // Houston Rehab ended in 2022; the Austin clinic has a ZIP centre but no CCN
        Assert.Equal(["DSH110001", "FQHC30001"], items.Select(x => x.Id).ToList());
        var peachtree = items.Single(x => x.Id == "DSH110001");
        Assert.Equal(33.88, peachtree.Latitude);
        Assert.Equal(-84.377, peachtree.Longitude);
        Assert.Equal(MockEnrichment.PeachtreeGeneralCcn, peachtree.Ccn);
        Assert.Null(items.Single(x => x.Id == "FQHC30001").Ccn);
    }

    [Fact]
    public async Task Hrsa340B_AnEntityWhoseZipHasNoCentre_IsLeftOut()
    {
        var entity = context.Facility340BEntity.Single(x => x.Entity340BId == "FQHC30001");
        entity.Zip5 = "99999";
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        Assert.Equal(["DSH110001"], (await Service().Get(MapPointLayers.Hrsa340B)).Items.Select(x => x.Id).ToList());
    }

    [Fact]
    public async Task VaFacilities_HaveTheirOwnCoordinates_AndOnesWithoutAreLeftOut()
    {
        var items = (await Service().Get(MapPointLayers.VaFacilities)).Items;
        Assert.Equal(["vha_508", "vha_549"], items.Select(x => x.Id).ToList());
        Assert.Equal(-96.774, items.Single(x => x.Id == "vha_549").Longitude);
    }

    [Fact]
    public async Task TheLayerNameIsMatchedWithoutCase_AndAnUnknownOneIsRejected()
    {
        Assert.NotEmpty((await Service().Get("vafacilities")).Items);
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get("Hospitals"));
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(""));
    }
}
