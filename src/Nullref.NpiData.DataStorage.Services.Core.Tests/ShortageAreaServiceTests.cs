using Nullref.NpiData.DataStorage.Services.Core.Features.ShortageArea.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.ShortageArea.Services;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The shortage map's county summary and county detail (plan M2), and the county filter of the provider search.</summary>
public class ShortageAreaServiceTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private ShortageAreaService Service() => GetService<ShortageAreaService>();

    [Fact]
    public async Task CountySummary_CombinesHpsaDisciplinesAndMua_OneRowPerCountyAndLayer()
    {
        var items = (await Service().Get()).Items;

        var fultonPrimary = items.Single(x => x.CountyFips == "13121" && x.Layer == ShortageMapLayerConstants.PrimaryCare);
        Assert.Equal(1, fultonPrimary.DesignationCount);
        Assert.Equal(17, fultonPrimary.Score);

        Assert.Equal(12, items.Single(x => x.CountyFips == "13121" && x.Layer == ShortageMapLayerConstants.MentalHealth).Score);
        Assert.Equal(14, items.Single(x => x.CountyFips == "48201" && x.Layer == ShortageMapLayerConstants.Dental).Score);

        var fultonMua = items.Single(x => x.CountyFips == "13121" && x.Layer == ShortageMapLayerConstants.MedicallyUnderserved);
        Assert.Equal(2, fultonMua.DesignationCount);
        Assert.Equal(48.1m, fultonMua.Score);

        Assert.Null(items.Single(x => x.CountyFips == "48453").Score);
    }

    [Fact]
    public async Task CountySummary_LeavesOutFacilityDesignations()
        => Assert.DoesNotContain((await Service().Get()).Items, x => x.CountyFips == "48113");

    [Fact]
    public async Task CountySummary_IsOrderedByCountyThenLayer()
    {
        var items = (await Service().Get()).Items;
        var sorted = items.OrderBy(x => x.CountyFips, StringComparer.Ordinal).ThenBy(x => x.Layer).ToList();
        Assert.Equal(sorted.Select(x => (x.CountyFips, x.Layer)), items.Select(x => (x.CountyFips, x.Layer)));
    }

    [Fact]
    public async Task County_ListsDesignationsOfEveryLayerWithTheirScores()
    {
        var detail = await Service().Get("13121");

        Assert.Equal("Fulton County", detail.CountyName);
        Assert.Equal(
            ["PrimaryCare:1139999991", "MentalHealth:1139999992", "MedicallyUnderserved:00872", "MedicallyUnderserved:00871"],
            detail.Designations.Select(x => $"{x.Layer}:{x.DesignationId}").ToList());
        Assert.Equal("Geographic", detail.Designations[0].DesignationType);
        Assert.Equal("ProposedForWithdrawal", detail.Designations[1].Status);
    }

    [Fact]
    public async Task County_CountsActiveProvidersByPracticeZipCounty()
    {
        var detail = await Service().Get("13121");

        var expected = context.Provider.Count(p => (p.DeactivationDate == null || p.ReactivationDate > p.DeactivationDate)
            && (p.PracticePostalCode5 == "30342" || p.PracticePostalCode5 == "30303"));
        Assert.True(expected > 0);
        Assert.Equal(expected, detail.ActiveProviderCount);
    }

    [Fact]
    public async Task County_TopSpecialties_AreMostCommonFirstAndNamed()
    {
        var detail = await Service().Get("13121");

        Assert.NotEmpty(detail.TopSpecialties);
        Assert.InRange(detail.TopSpecialties.Count, 1, 10);
        Assert.Equal(detail.TopSpecialties.OrderByDescending(x => x.ProviderCount).Select(x => x.ProviderCount), detail.TopSpecialties.Select(x => x.ProviderCount));
        Assert.True(detail.TopSpecialties.Sum(x => x.ProviderCount) <= detail.ActiveProviderCount);
        Assert.All(detail.TopSpecialties, x => Assert.False(string.IsNullOrWhiteSpace(x.DisplayName)));
    }

    [Fact]
    public async Task County_WithNoDesignations_IsAnEmptyListNotAnError()
    {
        var detail = await Service().Get("17031");

        Assert.Empty(detail.Designations);
        Assert.Equal("17031", detail.CountyFips);
    }

    [Fact]
    public async Task County_FacilityOnlyCounty_ListsNoDesignations()
        => Assert.Empty((await Service().Get("48113")).Designations);

    [Fact]
    public async Task County_UnknownCounty_HasNoDataAndNoName()
    {
        var detail = await Service().Get("99999");

        Assert.Null(detail.CountyName);
        Assert.Equal(0, detail.ActiveProviderCount);
        Assert.Empty(detail.TopSpecialties);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1312")]
    [InlineData("131211")]
    [InlineData("13a21")]
    public async Task County_BadFips_IsRejected(string fips)
        => await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(fips));

    [Fact]
    public async Task ProviderSearch_ByCountyFips_MatchesThePracticeZipCounty()
    {
        var npis = (await ProviderService().Get(new ProviderListQueryModel { CountyFipsFilter = ["13121"], Status = ProviderStatusFilterConstants.All, PageSize = 100 }))
            .Items.Select(x => x.Npi).ToList();

        Assert.Contains(MockNpis.SmithJane, npis);
        Assert.Contains(MockNpis.SmithJohn, npis);
        Assert.DoesNotContain(MockNpis.JonesMaria, npis);
        Assert.DoesNotContain(MockNpis.TaylorAlex, npis);
    }

    [Fact]
    public async Task ProviderSearch_SeveralCounties_IsAnyOf()
    {
        var npis = (await ProviderService().Get(new ProviderListQueryModel { CountyFipsFilter = ["13121", "48201"], Status = ProviderStatusFilterConstants.All, PageSize = 100 }))
            .Items.Select(x => x.Npi).ToList();

        Assert.Contains(MockNpis.SmithJane, npis);
        Assert.Contains(MockNpis.KimGraceCardio, npis);
    }

    [Fact]
    public void Validate_CountyFipsFilter_RejectsBadCodesAndTooMany()
    {
        Assert.Throws<RequestValidationException>(() => new ProviderListQueryModel { CountyFipsFilter = ["1312"] }.Validate());
        Assert.Throws<RequestValidationException>(() => new ProviderListQueryModel { CountyFipsFilter = ["abcde"] }.Validate());
        Assert.Throws<RequestValidationException>(() => new ProviderListQueryModel { CountyFipsFilter = Enumerable.Range(10000, 21).Select(x => x.ToString()).ToList() }.Validate());
        new ProviderListQueryModel { CountyFipsFilter = Enumerable.Range(10000, 20).Select(x => x.ToString()).ToList() }.Validate();
    }
}
