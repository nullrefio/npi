using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The HHS-OIG exclusion enrichment (E3.2): detail, list flag, filter and the verify flag.</summary>
public class ProviderExclusionTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private async Task<List<string>> Search(ProviderListQueryModel query)
        => (await ProviderService().Get(query)).Items.Select(x => x.Npi).OrderBy(x => x).ToList();

    [Fact]
    public async Task Find_CurrentExclusion_IsExcludedWithOigWording()
    {
        var model = await ProviderService().Get(MockNpis.SmithersAlan);

        Assert.True(model.IsExcluded);
        var entry = Assert.Single(model.Exclusions);
        Assert.True(entry.IsCurrent);
        Assert.Equal("1128b4", entry.ExclusionTypeCode);
        Assert.Equal("1128(b)(4): licence revocation, suspension or surrender", entry.ExclusionTypeText);
        Assert.Equal(new NodaTime.LocalDate(2024, 3, 12), entry.ExclusionDate);
        Assert.Null(entry.ReinstatementDate);
        Assert.Equal("PHYSICIAN (MD)", entry.ListedGeneral);
    }

    [Fact]
    public async Task Find_ReinstatedExclusion_IsListedButNotCurrent()
    {
        var model = await ProviderService().Get(MockNpis.BakerDanaReactivated);

        Assert.False(model.IsExcluded);
        var entry = Assert.Single(model.Exclusions);
        Assert.False(entry.IsCurrent);
        Assert.Equal(new NodaTime.LocalDate(2023, 6, 1), entry.ReinstatementDate);
    }

    [Fact]
    public async Task Find_NpiNotOnTheList_HasNoExclusions()
    {
        var model = await ProviderService().Get(MockNpis.SmithJane);

        Assert.False(model.IsExcluded);
        Assert.Empty(model.Exclusions);
    }

    [Fact]
    public async Task Search_ExcludedOnly_ReturnsOnlyCurrentExclusions()
        => Assert.Equal([MockNpis.SmithersAlan], await Search(new ProviderListQueryModel { ExclusionStatus = ExclusionFilterConstants.ExcludedOnly, Status = ProviderStatusFilterConstants.All }));

    [Fact]
    public async Task Search_NotExcluded_DropsOnlyCurrentExclusions()
    {
        var all = await Search(new ProviderListQueryModel { Status = ProviderStatusFilterConstants.All });
        var not = await Search(new ProviderListQueryModel { ExclusionStatus = ExclusionFilterConstants.NotExcluded, Status = ProviderStatusFilterConstants.All });

        Assert.Equal(all.Where(x => x != MockNpis.SmithersAlan).ToList(), not);
        Assert.Contains(MockNpis.BakerDanaReactivated, not);
    }

    [Fact]
    public async Task Search_AnyAndUnknown_ApplyNoFilter()
    {
        var any = await Search(new ProviderListQueryModel { ExclusionStatus = ExclusionFilterConstants.Any });
        var unknown = await Search(new ProviderListQueryModel { ExclusionStatus = ExclusionFilterConstants.Unknown });

        Assert.Equal(any, unknown);
        Assert.Contains(MockNpis.SmithersAlan, any);
    }

    [Fact]
    public async Task Search_List_FlagsOnlyTheExcludedRow()
    {
        var page = await ProviderService().Get(new ProviderListQueryModel { Search = "smith" });

        Assert.Contains(page.Items, x => x.Npi == MockNpis.SmithersAlan && x.IsExcluded);
        Assert.All(page.Items.Where(x => x.Npi != MockNpis.SmithersAlan), x => Assert.False(x.IsExcluded));
    }

    [Fact]
    public async Task Verify_MatchOfExcludedProvider_SaysSo()
    {
        var result = await ProviderService().Verify(new ProviderVerifyModel { Npi = MockNpis.SmithersAlan, LastName = "Smithers" });

        Assert.True(result.IsMatch);
        Assert.True(result.IsExcluded);
    }

    [Fact]
    public async Task Verify_WrongName_RevealsNothingAboutTheExclusion()
    {
        var result = await ProviderService().Verify(new ProviderVerifyModel { Npi = MockNpis.SmithersAlan, LastName = "Nobody" });

        Assert.False(result.IsMatch);
        Assert.False(result.IsExcluded);
    }

    [Fact]
    public async Task Verify_Reinstated_IsNotExcluded()
    {
        var result = await ProviderService().Verify(new ProviderVerifyModel { Npi = MockNpis.BakerDanaReactivated, LastName = "Baker" });

        Assert.True(result.IsMatch);
        Assert.False(result.IsExcluded);
    }

    [Theory]
    [InlineData("1128b4", "1128(b)(4)")]
    [InlineData("1128A1", "1128(a)(1)")]
    [InlineData("1156", "1156")]
    [InlineData("zz99", "zz99")]
    public void ExclusionTypeDisplay_Short(string code, string expected) => Assert.Equal(expected, ExclusionTypeDisplay.Short(code));

    [Fact]
    public void ExclusionTypeDisplay_UnknownCode_IsShownAsTheCode() => Assert.Equal("1128x9", ExclusionTypeDisplay.For(" 1128x9 "));
}
