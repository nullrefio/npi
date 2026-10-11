using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.VaFacility.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.VaFacility.Services;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The VA facility lookup (plan W8.2).</summary>
public class VaFacilityServiceTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private VaFacilityService Service() => GetService<VaFacilityService>();

    [Fact]
    public async Task Get_NoSearch_ListsEveryFacilityByName()
    {
        var page = await Service().Get(new VaFacilityListQueryModel());
        Assert.Equal(3, page.TotalItems);
        Assert.Equal(["Atlanta VA Clinic (no location)", "Atlanta VA Medical Center", "Dallas VA Medical Center"], page.Items.Select(x => x.Name).ToList());
    }

    [Fact]
    public async Task Get_SearchByNameCityIdAndState()
    {
        Assert.Equal("vha_549", Assert.Single((await Service().Get(new VaFacilityListQueryModel { Search = "dallas" })).Items).VaFacilityId);
        Assert.Equal("vha_508", Assert.Single((await Service().Get(new VaFacilityListQueryModel { Search = "decatur" })).Items).VaFacilityId);
        Assert.Equal(2, (await Service().Get(new VaFacilityListQueryModel { Search = "vha_508" })).TotalItems);
        Assert.Equal(2, (await Service().Get(new VaFacilityListQueryModel { StateFilter = ["ga"] })).TotalItems);
        Assert.Empty((await Service().Get(new VaFacilityListQueryModel { Search = "atlanta dallas" })).Items);
    }

    [Fact]
    public async Task Find_ReturnsOneFacility_AndUnknownIsNotFound()
    {
        var facility = await Service().Get("vha_508");
        Assert.Equal("Atlanta VA Medical Center", facility.Name);
        Assert.Equal(33.7945, facility.Latitude);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get("vha_000"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("vha 508")]
    [InlineData("vha-508")]
    [InlineData("123456789012345678901")]
    public async Task Find_BadId_Throws422(string id) =>
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(id));

    [Fact]
    public async Task Get_PageSizeOverTheLimit_Throws422() =>
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(new VaFacilityListQueryModel { PageSize = VaFacilityListQueryModel.MaxPageSize + 1 }));

    [Fact]
    public async Task Get_BadStateFilter_Throws422() =>
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(new VaFacilityListQueryModel { StateFilter = ["Georgia"] }));
}
