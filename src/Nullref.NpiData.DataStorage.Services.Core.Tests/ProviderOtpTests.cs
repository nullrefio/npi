using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The Medicare opioid treatment program listing (X6): the "since" date on the Medicare section and the filter.</summary>
public class ProviderOtpTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private async Task<List<string>> Search(bool? isOtp)
        => (await ProviderService().Get(new ProviderListQueryModel
        {
            IsOpioidTreatmentProgram = isOtp, Status = ProviderStatusFilterConstants.All, PageSize = 100,
        })).Items.Select(x => x.Npi).ToList();

    [Fact]
    public async Task Find_ListedProgram_HasTheEffectiveDate()
        => Assert.Equal(new LocalDate(2018, 1, 15), (await ProviderService().Get(MockNpis.SmithJohn)).Medicare!.OpioidTreatmentProgramSince);

    [Fact]
    public async Task Find_ProviderNotInTheFile_HasNullNotAnAnswer()
        => Assert.Null((await ProviderService().Get(MockNpis.SmithJane)).Medicare?.OpioidTreatmentProgramSince);

    [Fact]
    public async Task Search_True_KeepsOnlyListedPrograms()
        => Assert.Equal([MockNpis.SmithJohn], await Search(true));

    [Fact]
    public async Task Search_FalseOrUnset_AppliesNoFilter()
    {
        var all = await Search(null);

        Assert.Equal(all, await Search(false));
        Assert.Contains(MockNpis.SmithJane, all);
    }
}
