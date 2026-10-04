using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The CMS practice activity enrichment (E5.2): the detail section and the two filters.</summary>
public class ProviderPracticeActivityTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private async Task<List<string>> Search(ProviderListQueryModel query)
        => (await ProviderService().Get(query)).Items.Select(x => x.Npi).OrderBy(x => x).ToList();

    private static List<string> Npis(params string[] npis) => npis.OrderBy(x => x).ToList();

    [Fact]
    public async Task Find_WithAllThree_HasTotalsRankedServicesAndPartD()
    {
        var activity = (await ProviderService().Get(MockNpis.SmithJane)).PracticeActivity!;

        Assert.Equal(2023, activity.Medicare!.DataYear);
        Assert.Equal(412, activity.Medicare.Beneficiaries);
        Assert.Equal(1980, activity.Medicare.Services);
        Assert.Equal(123457, activity.Medicare.PaymentDollars);
        Assert.Equal(2023, activity.TopServicesDataYear);
        Assert.Equal(["99213", "99214", "G0439"], activity.TopServices.Select(x => x.HcpcsCode).ToList());
        Assert.Equal([1, 2, 3], activity.TopServices.Select(x => x.Rank).ToList());
        Assert.Null(activity.TopServices[1].Beneficiaries);
        Assert.Equal(2450, activity.PartD!.Claims);
        Assert.Equal(310, activity.PartD.Beneficiaries);
    }

    [Fact]
    public async Task Find_SuppressedCounts_AreNullInsideAnExistingSection()
    {
        var activity = (await ProviderService().Get(MockNpis.PatelAnilMd)).PracticeActivity!;

        Assert.Null(activity.Medicare!.Beneficiaries);
        Assert.Equal(300, activity.Medicare.Services);
        Assert.Null(activity.PartD);
        Assert.Equal("27447", activity.TopServices[0].HcpcsCode);
    }

    [Fact]
    public async Task Find_PartDOnly_HasNoMedicareTotalsAndNoServices()
    {
        var activity = (await ProviderService().Get(MockNpis.SmithJohn)).PracticeActivity!;

        Assert.Null(activity.Medicare);
        Assert.Empty(activity.TopServices);
        Assert.Null(activity.TopServicesDataYear);
        Assert.Equal(14, activity.PartD!.Claims);
        Assert.Null(activity.PartD.Beneficiaries);
    }

    [Fact]
    public async Task Find_NpiInNoActivityFile_HasNullPracticeActivity()
        => Assert.Null((await ProviderService().Get(MockNpis.LeeSam)).PracticeActivity);

    [Fact]
    public async Task Search_PerformsHcpcs_MatchesAnyListedCode()
    {
        Assert.Equal(Npis(MockNpis.PatelAnilMd), await Search(new ProviderListQueryModel { PerformsHcpcsFilter = ["27447"] }));
        Assert.Equal(Npis(MockNpis.SmithJane, MockNpis.PatelAnilMd), await Search(new ProviderListQueryModel { PerformsHcpcsFilter = ["99214"] }));
        Assert.Equal(Npis(MockNpis.SmithJane, MockNpis.PatelAnilMd), await Search(new ProviderListQueryModel { PerformsHcpcsFilter = ["g0439", "27447"] }));
    }

    [Fact]
    public async Task Search_PrescribesInPartD_ReturnsOnlyProvidersInTheFile()
        => Assert.Equal(Npis(MockNpis.SmithJane, MockNpis.SmithJohn), await Search(new ProviderListQueryModel { PrescribesInPartD = true }));

    [Fact]
    public async Task Search_PrescribesFalse_AppliesNoFilter()
        => Assert.Equal(await Search(new ProviderListQueryModel()), await Search(new ProviderListQueryModel { PrescribesInPartD = false }));

    [Fact]
    public async Task Search_HcpcsCombinedWithMedicareEnrolled_Narrows()
        => Assert.Equal(Npis(MockNpis.SmithJane, MockNpis.PatelAnilMd), await Search(new ProviderListQueryModel { PerformsHcpcsFilter = ["99214"], MedicareEnrolled = true }));

    [Fact]
    public async Task Search_MalformedHcpcsOrTooMany_Is422()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Get(new ProviderListQueryModel { PerformsHcpcsFilter = ["123"] }));
        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Get(new ProviderListQueryModel { PerformsHcpcsFilter = Enumerable.Range(0, 21).Select(i => $"9921{(char)('A' + i)}").ToList() }));
    }
}
