namespace Nullref.NpiData.Import.Tests;

public class OpsChecksSpikeTests
{
    [Fact]
    public void SpikeQuery_StateMedicaid_ComparesOnlyRunsOfTheSameList()
    {
        var sql = OpsChecks.SpikeQuery(ImportFileKindConstants.StateMedicaidExclusion);

        Assert.Contains("source_url IS NOT DISTINCT FROM", sql);
    }

    [Fact]
    public void SpikeQuery_OtherKinds_CompareTheKindsLastTwoRuns()
    {
        Assert.DoesNotContain("source_url", OpsChecks.SpikeQuery(ImportFileKindConstants.OigLeie));
    }
}
