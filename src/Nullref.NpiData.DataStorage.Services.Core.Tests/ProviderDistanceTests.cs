using Nullref.NpiData.Infrastructure.Geolocation;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The distance search (E6.2): ZIP centre, radius, sort, and what happens when the gateway cannot help.</summary>
public class ProviderDistanceTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private Task<PaginatedResponseModel<ProviderListModel>> Search(ProviderListQueryModel query) => ProviderService().Get(query);

    [Fact]
    public async Task Near_DefaultRadius_ListsProvidersWithinTwentyFiveMiles_NearestFirst()
    {
        var page = await Search(new ProviderListQueryModel { NearPostalCode = "30303", Status = ProviderStatusFilterConstants.All, PageSize = 100 });

        Assert.NotEmpty(page.Items);
        Assert.All(page.Items, x => Assert.Contains(x.PracticePostalCode![..5], new[] { "30303", "30342" }));
        Assert.Equal(0, page.Items.First().DistanceMiles);
        Assert.Equal(page.Items.Select(x => x.DistanceMiles).OrderBy(x => x).ToList(), page.Items.Select(x => x.DistanceMiles).ToList());
        var buckhead = page.Items.First(x => x.PracticePostalCode!.StartsWith("30342"));
        Assert.InRange(buckhead.DistanceMiles!.Value, 8, 10);
        Assert.Equal("DistanceMiles,Asc", page.Order);
        Assert.Empty(Geolocation.Calls);
    }

    [Fact]
    public async Task Near_SmallRadius_KeepsOnlyTheCentreZip()
    {
        var page = await Search(new ProviderListQueryModel { NearPostalCode = "30303", RadiusMiles = 5, Status = ProviderStatusFilterConstants.All, PageSize = 100 });

        Assert.All(page.Items, x => Assert.StartsWith("30303", x.PracticePostalCode));
        Assert.All(page.Items, x => Assert.Equal(0, x.DistanceMiles));
        Assert.Contains(page.Items, x => x.Npi == MockNpis.SmithJohn);
        Assert.DoesNotContain(page.Items, x => x.Npi == MockNpis.SmithJane);
    }

    [Fact]
    public async Task Near_AcceptsZipPlusFour()
    {
        var page = await Search(new ProviderListQueryModel { NearPostalCode = "30303-0001", RadiusMiles = 5, Status = ProviderStatusFilterConstants.All });

        Assert.Contains(page.Items, x => x.Npi == MockNpis.SmithJohn);
    }

    [Fact]
    public async Task Near_DistanceDescending_PutsTheFarthestFirst()
    {
        var page = await Search(new ProviderListQueryModel { NearPostalCode = "30303", Order = "DistanceMiles,Desc", Status = ProviderStatusFilterConstants.All, PageSize = 100 });

        Assert.Equal(page.Items.Select(x => x.DistanceMiles).OrderByDescending(x => x).ToList(), page.Items.Select(x => x.DistanceMiles).ToList());
        Assert.Equal("DistanceMiles,Desc", page.Order);
    }

    [Fact]
    public async Task Near_OtherSortKeepsTheFilterAndStillShowsDistance()
    {
        var page = await Search(new ProviderListQueryModel { NearPostalCode = "30303", Order = "LastName,Asc", Status = ProviderStatusFilterConstants.All, PageSize = 100 });

        Assert.Equal(page.Items.Select(x => x.LastName).Order(StringComparer.Ordinal).ToList(), page.Items.Select(x => x.LastName).ToList());
        Assert.All(page.Items, x => Assert.NotNull(x.DistanceMiles));
    }

    [Fact]
    public async Task Near_PagesDoNotOverlap_AndTieBreakIsStable()
    {
        var all = await Search(new ProviderListQueryModel { NearPostalCode = "30303", Status = ProviderStatusFilterConstants.All, PageSize = 100 });
        var one = await Search(new ProviderListQueryModel { NearPostalCode = "30303", Status = ProviderStatusFilterConstants.All, PageSize = 2, PageNumber = 1 });
        var two = await Search(new ProviderListQueryModel { NearPostalCode = "30303", Status = ProviderStatusFilterConstants.All, PageSize = 2, PageNumber = 2 });

        Assert.Equal(all.Items.Take(4).Select(x => x.Npi).ToList(), one.Items.Concat(two.Items).Select(x => x.Npi).ToList());
        Assert.Equal(all.TotalItems, one.TotalItems);
    }

    [Fact]
    public async Task Near_ProvidersWithoutCoordinatesAreNotInTheResults()
    {
        var page = await Search(new ProviderListQueryModel { NearPostalCode = "33101", RadiusMiles = 100, Status = ProviderStatusFilterConstants.All, PageSize = 100 });

        Assert.Contains(page.Items, x => x.Npi == MockNpis.MainStreetPharmacy);
        // Miami 33130 is stored as unresolved: not found by distance, though it is a few miles away
        Assert.DoesNotContain(page.Items, x => x.Npi == MockNpis.GarciaLuisThreeTaxonomies);
    }

    [Fact]
    public async Task Near_CombinesWithOtherFilters()
    {
        var page = await Search(new ProviderListQueryModel { NearPostalCode = "30303", StateFilter = ["GA"], Search = "smith", Status = ProviderStatusFilterConstants.All, PageSize = 100 });

        Assert.NotEmpty(page.Items);
        Assert.All(page.Items, x => Assert.Contains("SMITH", x.LastName));
    }

    [Fact]
    public async Task Near_UncachedZip_IsResolvedOnceThroughTheGatewayAndStored()
    {
        Geolocation.Answers["30301"] = new ZipLocation("30301", ZipLookupOutcome.Resolved, 33.7490, -84.3880, "GA");

        var first = await Search(new ProviderListQueryModel { NearPostalCode = "30301", RadiusMiles = 25, Status = ProviderStatusFilterConstants.All });
        var second = await Search(new ProviderListQueryModel { NearPostalCode = "30301", RadiusMiles = 25, Status = ProviderStatusFilterConstants.All });

        Assert.Equal(["30301"], Geolocation.Calls);
        Assert.NotEmpty(first.Items);
        Assert.Equal(first.Items.Select(x => x.Npi), second.Items.Select(x => x.Npi));
        Assert.Single(context.ZipGeo.Where(x => x.Zip5 == "30301" && x.IsResolved));
    }

    [Fact]
    public async Task Near_UnknownZip_Is422_AndRememberedSoTheGatewayIsAskedOnce()
    {
        var query = () => new ProviderListQueryModel { NearPostalCode = "00000" };

        await Assert.ThrowsAsync<RequestValidationException>(() => Search(query()));
        await Assert.ThrowsAsync<RequestValidationException>(() => Search(query()));

        Assert.Equal(["00000"], Geolocation.Calls);
        Assert.Single(context.ZipGeo.Where(x => x.Zip5 == "00000" && !x.IsResolved));
    }

    [Fact]
    public async Task Near_GatewayDown_Is503Exception_AndNothingIsCached()
    {
        Geolocation.Down = true;

        await Assert.ThrowsAsync<GeolocationUnavailableException>(() => Search(new ProviderListQueryModel { NearPostalCode = "30301" }));

        Assert.Empty(context.ZipGeo.Where(x => x.Zip5 == "30301"));
    }

    [Fact]
    public async Task Near_CachedZip_DoesNotNeedTheGateway()
    {
        Geolocation.Down = true;

        var page = await Search(new ProviderListQueryModel { NearPostalCode = "77002", RadiusMiles = 10, Status = ProviderStatusFilterConstants.All });

        Assert.Contains(page.Items, x => x.Npi == MockNpis.NguyenLinhMdDots);
        Assert.Contains(page.Items, x => x.Npi == MockNpis.KimDanielPeds);
    }

    [Fact]
    public async Task NoNearZip_LeavesDistanceNull()
    {
        var page = await Search(new ProviderListQueryModel { Search = "smith" });

        Assert.All(page.Items, x => Assert.Null(x.DistanceMiles));
    }

    [Theory]
    [InlineData("3030", null)]
    [InlineData("30303", 0)]
    [InlineData("30303", 101)]
    [InlineData(null, 10)]
    public async Task Near_InvalidInput_IsRejected(string? zip, int? radius)
        => await Assert.ThrowsAsync<RequestValidationException>(() => Search(new ProviderListQueryModel { NearPostalCode = zip, RadiusMiles = radius }));

    [Fact]
    public void Haversine_MatchesKnownDistances()
    {
        // Los Angeles to New York, about 2,445 miles
        Assert.InRange(Features.Provider.Services.ProviderService.HaversineMiles(34.0522, -118.2437, 40.7128, -74.0060), 2440, 2450);
        Assert.Equal(0, Features.Provider.Services.ProviderService.HaversineMiles(33.75, -84.39, 33.75, -84.39));
    }
}
