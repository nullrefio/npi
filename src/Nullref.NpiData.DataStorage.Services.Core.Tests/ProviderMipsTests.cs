using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The CMS MIPS scores on the provider page (X8): per reporting source, null when absent, no filter.</summary>
public class ProviderMipsTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    [Fact]
    public async Task Find_ClinicianInTheFile_ListsIndividualFirstAndKeepsNullScoresNull()
    {
        var scores = (await ProviderService().Get(MockNpis.SmithJane)).MipsScores!;

        Assert.Equal(["individual", "group"], scores.Select(x => x.ReportingSource).ToList());
        Assert.Equal(87.2722m, scores[0].FinalScore);
        Assert.Null(scores[0].PromotingInteroperabilityScore);
        Assert.Null(scores[0].OrgPacId);
        Assert.Equal("0042100513", scores[1].OrgPacId);
        Assert.Equal(0m, scores[1].FinalScore);
        Assert.Null(scores[1].QualityScore);
    }

    [Fact]
    public async Task Find_ClinicianNotInTheFile_HasNullNotAnEmptyList()
        => Assert.Null((await ProviderService().Get(MockNpis.JonesMaria)).MipsScores);
}
