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
        Assert.Equal("1128(b)(4): license revocation, suspension or surrender", entry.ExclusionTypeText);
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
    public async Task Search_ExcludedOnly_ReturnsOnlyCurrentExclusionsFromEitherList()
        => Assert.Equal(new[] { MockNpis.SmithersAlan, MockNpis.LeeSam, MockNpis.TaylorAlex }.OrderBy(x => x).ToList(), await Search(new ProviderListQueryModel { ExclusionStatus = ExclusionFilterConstants.ExcludedOnly, Status = ProviderStatusFilterConstants.All }));

    [Fact]
    public async Task Search_NotExcluded_DropsOnlyCurrentExclusions()
    {
        var all = await Search(new ProviderListQueryModel { Status = ProviderStatusFilterConstants.All });
        var not = await Search(new ProviderListQueryModel { ExclusionStatus = ExclusionFilterConstants.NotExcluded, Status = ProviderStatusFilterConstants.All });

        Assert.Equal(all.Where(x => x != MockNpis.SmithersAlan && x != MockNpis.LeeSam && x != MockNpis.TaylorAlex).ToList(), not);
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

    // ---- SAM.gov (X4) ----

    [Fact]
    public async Task Find_SamOnly_IsExcludedAndSamWordingIsSams()
    {
        var model = await ProviderService().Get(MockNpis.LeeSam);

        Assert.True(model.IsExcluded);
        Assert.Empty(model.Exclusions);
        var entry = Assert.Single(model.SamExclusions);
        Assert.True(entry.IsCurrent);
        Assert.True(entry.IsIndefinite);
        Assert.Null(entry.TerminationDate);
        Assert.Equal("OPM", entry.ExcludingAgency);
        Assert.Equal("Reciprocal", entry.ExclusionProgram);
        Assert.Equal("Prohibition/Restriction", entry.ExclusionType);
        Assert.Equal(new NodaTime.LocalDate(2022, 4, 1), entry.ActiveDate);
    }

    [Fact]
    public async Task Find_OnBothLists_ShowsBothAndRepeatedSamListingOnce()
    {
        var model = await ProviderService().Get(MockNpis.SmithersAlan);

        Assert.True(model.IsExcluded);
        Assert.Single(model.Exclusions);
        var entry = Assert.Single(model.SamExclusions);
        Assert.Equal("HHS", entry.ExcludingAgency);
    }

    [Fact]
    public async Task Find_SamEntryPastItsTerminationDate_IsListedButNotCurrent()
    {
        var model = await ProviderService().Get(MockNpis.BakerDanaReactivated);

        Assert.False(model.IsExcluded);
        var entry = Assert.Single(model.SamExclusions);
        Assert.False(entry.IsCurrent);
        Assert.False(entry.IsIndefinite);
        Assert.Equal(new NodaTime.LocalDate(2023, 6, 1), entry.TerminationDate);
    }

    [Fact]
    public async Task Search_List_FlagsASamOnlyProvider()
    {
        var page = await ProviderService().Get(new ProviderListQueryModel { NpiFilter = [MockNpis.LeeSam, MockNpis.SmithJane] });

        Assert.True(page.Items.Single(x => x.Npi == MockNpis.LeeSam).IsExcluded);
        Assert.False(page.Items.Single(x => x.Npi == MockNpis.SmithJane).IsExcluded);
    }

    [Fact]
    public async Task Verify_SamOnly_IsExcluded()
    {
        var result = await ProviderService().Verify(new ProviderVerifyModel { Npi = MockNpis.LeeSam, LastName = "Lee" });

        Assert.True(result.IsMatch);
        Assert.True(result.IsExcluded);
    }

    // ---- state Medicaid lists (X4.2) ----

    [Fact]
    public async Task Find_StateListOnly_IsExcludedWithTheStatesOwnWording()
    {
        var model = await ProviderService().Get(MockNpis.TaylorAlex);

        Assert.True(model.IsExcluded);
        Assert.Empty(model.Exclusions);
        Assert.Empty(model.SamExclusions);
        var entry = Assert.Single(model.StateMedicaidExclusions);
        Assert.True(entry.IsCurrent);
        Assert.Equal("NY", entry.StateCode);
        Assert.Equal("NYS Medicaid Exclusion List", entry.ListName);
        Assert.Null(entry.ActionText);
        Assert.Equal(new NodaTime.LocalDate(2021, 5, 1), entry.EffectiveDate);
    }

    [Fact]
    public async Task Find_StateEntryWhoseTermEnded_IsListedButNotCurrent()
    {
        var model = await ProviderService().Get(MockNpis.JonesMaria);

        Assert.False(model.IsExcluded);
        var entry = Assert.Single(model.StateMedicaidExclusions);
        Assert.False(entry.IsCurrent);
        Assert.Equal(new NodaTime.LocalDate(2023, 1, 5), entry.EndDate);
    }

    [Fact]
    public async Task Find_OnSeveralLists_ShowsEachListSeparately()
    {
        var model = await ProviderService().Get(MockNpis.SmithersAlan);

        Assert.Single(model.Exclusions);
        Assert.Single(model.SamExclusions);
        var state = Assert.Single(model.StateMedicaidExclusions);
        Assert.Equal(("IA", "Termination"), (state.StateCode, state.ActionText));
    }

    [Fact]
    public async Task Search_ListAndVerify_CountAStateListOnlyProvider()
    {
        var page = await ProviderService().Get(new ProviderListQueryModel { NpiFilter = [MockNpis.TaylorAlex, MockNpis.JonesMaria] });
        var verify = await ProviderService().Verify(new ProviderVerifyModel { Npi = MockNpis.TaylorAlex, LastName = "Taylor" });
        var ended = await ProviderService().Verify(new ProviderVerifyModel { Npi = MockNpis.JonesMaria, LastName = "Jones" });

        Assert.True(page.Items.Single(x => x.Npi == MockNpis.TaylorAlex).IsExcluded);
        Assert.False(page.Items.Single(x => x.Npi == MockNpis.JonesMaria).IsExcluded);
        Assert.True(verify.IsExcluded);
        Assert.False(ended.IsExcluded);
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
