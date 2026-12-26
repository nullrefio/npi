using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The HRSA shortage designation enrichment (E6.3): the county-level section and the filter.</summary>
public class ProviderShortageTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private async Task<List<string>> Search(params HpsaDisciplineConstants[] disciplines)
        => (await ProviderService().Get(new ProviderListQueryModel
        {
            InShortageCountyFilter = disciplines.ToList(), Status = ProviderStatusFilterConstants.All, PageSize = 100,
        })).Items.Select(x => x.Npi).ToList();

    [Fact]
    public async Task Find_InADesignatedCounty_ListsGeographicAndPopulationDesignations()
    {
        var areas = (await ProviderService().Get(MockNpis.SmithJane)).ShortageAreas!;

        Assert.Equal(["1139999991", "1139999992"], areas.Select(x => x.HpsaId).ToList());
        Assert.Equal(HpsaDisciplineConstants.PrimaryCare, areas[0].Discipline);
        Assert.Equal(HpsaDesignationTypeConstants.Geographic, areas[0].DesignationType);
        Assert.Equal(17, areas[0].Score);
        Assert.Equal("13121", areas[0].CountyFips);
        Assert.Equal(HpsaStatusConstants.ProposedForWithdrawal, areas[1].Status);
    }

    [Fact]
    public async Task Find_CountyWithNoDesignation_HasNullNotAnEmptyStatement()
        => Assert.Null((await ProviderService().Get(MockNpis.JonesMaria)).ShortageAreas);

    [Fact]
    public async Task Find_CountyWithOnlyAFacilityDesignation_IsNotLinked()
        => Assert.Null((await ProviderService().Get(MockNpis.SmithRobertDallas)).ShortageAreas);

    [Fact]
    public async Task Find_ZipWithNoCounty_HasNull()
        => Assert.Null((await ProviderService().Get(MockNpis.TaylorAlex)).ShortageAreas);

    [Fact]
    public async Task Batch_AttachesPerProvider()
    {
        var items = (await ProviderService().Get(new ProviderBatchQueryModel { NpiFilter = [MockNpis.SmithJane, MockNpis.JonesMaria, MockNpis.KimGraceCardio] })).Items;

        Assert.Equal(2, items.Single(x => x.Npi == MockNpis.SmithJane).ShortageAreas!.Count);
        Assert.Null(items.Single(x => x.Npi == MockNpis.JonesMaria).ShortageAreas);
        Assert.Equal(HpsaDisciplineConstants.Dental, items.Single(x => x.Npi == MockNpis.KimGraceCardio).ShortageAreas!.Single().Discipline);
    }

    [Fact]
    public async Task Search_ByDiscipline_MatchesTheCountyOfThePracticeZip()
    {
        var primary = await Search(HpsaDisciplineConstants.PrimaryCare);
        Assert.Contains(MockNpis.SmithJane, primary);
        Assert.Contains(MockNpis.SmithJohn, primary);
        Assert.DoesNotContain(MockNpis.JonesMaria, primary);
        Assert.DoesNotContain(MockNpis.SmithRobertDallas, primary);
        Assert.DoesNotContain(MockNpis.KimGraceCardio, primary);
    }

    [Fact]
    public async Task Search_SeveralDisciplines_IsAnyOf()
    {
        var either = await Search(HpsaDisciplineConstants.PrimaryCare, HpsaDisciplineConstants.Dental);
        Assert.Contains(MockNpis.SmithJane, either);
        Assert.Contains(MockNpis.KimGraceCardio, either);

        var dental = await Search(HpsaDisciplineConstants.Dental);
        Assert.DoesNotContain(MockNpis.SmithJane, dental);
        Assert.Contains(MockNpis.NguyenLinhMdDots, dental);
    }

    [Fact]
    public async Task Search_EmptyFilter_AppliesNone()
        => Assert.Contains(MockNpis.JonesMaria, await Search());

    [Fact]
    public void Validate_TooManyOrUnknownDisciplines_IsRejected()
    {
        Assert.Throws<RequestValidationException>(() => new ProviderListQueryModel { InShortageCountyFilter = [(HpsaDisciplineConstants)1, (HpsaDisciplineConstants)2, (HpsaDisciplineConstants)3, (HpsaDisciplineConstants)1] }.Validate());
        Assert.Throws<RequestValidationException>(() => new ProviderListQueryModel { InShortageCountyFilter = [(HpsaDisciplineConstants)9] }.Validate());
    }
}
