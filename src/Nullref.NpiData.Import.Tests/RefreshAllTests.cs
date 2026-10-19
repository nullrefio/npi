using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests;

/// <summary>The plan behind <c>refresh-all</c> (E9): which files in the drop folder are new, in what order.</summary>
public class RefreshAllTests
{
    private static readonly IReadOnlySet<(ImportFileKindConstants, string, long)> None = new HashSet<(ImportFileKindConstants, string, long)>();

    [Fact]
    public void Order_NamesOnlyRegisteredSnapshotSources_OnceEach()
    {
        Assert.Equal(RefreshPlanner.Order.Length, RefreshPlanner.Order.Distinct().Count());
        Assert.All(RefreshPlanner.Order, name => Assert.IsAssignableFrom<ISnapshotImportSource>(SourceRegistry.Find(name)));
        // every enrichment snapshot source is in the order, except what is not a file import and the NPPES side files, which the `update` command owns (plan X1)
        var missing = SourceRegistry.All.OfType<ISnapshotImportSource>().Select(x => x.Name).Where(x => !x.StartsWith("Nppes", StringComparison.Ordinal)).Except(RefreshPlanner.Order).ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void Plan_ImportsOnlyWhatHasAFile_InDependencyOrder()
    {
        var plan = RefreshPlanner.Plan([("OigLeie.csv", 100), ("CmsClinicians.csv", 200), ("CensusZctaCounty.txt", 300)], None, null);

        Assert.Equal(["CensusZctaCounty", "CmsClinicians", "OigLeie"], plan.Where(x => x.Import).Select(x => x.Source).ToList());
        Assert.Equal("no file in the folder", plan.Single(x => x.Source == "CmsOptOut").Reason);
    }

    [Fact]
    public void Plan_Only_PlansJustTheNamedSources()
    {
        var only = new HashSet<string> { "OigLeie" };
        var plan = RefreshPlanner.Plan([("OigLeie.csv", 100), ("CmsClinicians.csv", 200)], None, null, only);

        Assert.Equal("OigLeie", plan.Single().Source);
        Assert.True(plan.Single().Import);
    }

    [Fact]
    public void Plan_Force_ReloadsAFileThatWasAlreadyLoaded()
    {
        IReadOnlySet<(ImportFileKindConstants, string, long)> loaded = new HashSet<(ImportFileKindConstants, string, long)> { (ImportFileKindConstants.OigLeie, "OigLeie.csv", 100) };

        Assert.False(RefreshPlanner.Plan([("OigLeie.csv", 100)], loaded, null).Single(x => x.Source == "OigLeie").Import);
        Assert.True(RefreshPlanner.Plan([("OigLeie.csv", 100)], loaded, null, force: true).Single(x => x.Source == "OigLeie").Import);
    }

    [Fact]
    public void Plan_AFileAlreadyLoadedWithTheSameNameAndSize_IsSkipped_ButAChangedOneIsNot()
    {
        IReadOnlySet<(ImportFileKindConstants, string, long)> loaded = new HashSet<(ImportFileKindConstants, string, long)> { (ImportFileKindConstants.OigLeie, "OigLeie.csv", 100) };

        Assert.False(RefreshPlanner.Plan([("OigLeie.csv", 100)], loaded, null).Single(x => x.Source == "OigLeie").Import);
        Assert.True(RefreshPlanner.Plan([("OigLeie.csv", 101)], loaded, null).Single(x => x.Source == "OigLeie").Import);
    }

    [Fact]
    public void Plan_YearlySource_TakesTheYearFromTheFileNameOrTheOption_OrIsSkipped()
    {
        var fromName = RefreshPlanner.Plan([("CmsPartDByProvider_2023.csv", 1)], None, null).Single(x => x.Source == "CmsPartDByProvider");
        Assert.True(fromName.Import);
        Assert.Equal(2023, fromName.DataYear);

        var fromOption = RefreshPlanner.Plan([("CmsPartDByProvider.csv", 1)], None, 2022).Single(x => x.Source == "CmsPartDByProvider");
        Assert.Equal(2022, fromOption.DataYear);

        var neither = RefreshPlanner.Plan([("CmsPartDByProvider.csv", 1)], None, null).Single(x => x.Source == "CmsPartDByProvider");
        Assert.False(neither.Import);
        Assert.Contains("data year", neither.Reason);
    }

    [Fact]
    public void Plan_AFamilyOfFiles_LoadsEveryNewFileInNameOrder_AndEnrollmentsBeforeOwners()
    {
        IReadOnlySet<(ImportFileKindConstants, string, long)> loaded = new HashSet<(ImportFileKindConstants, string, long)> { (ImportFileKindConstants.CmsFacilityEnrollment, "CmsFacilityEnrollment_Hospice.csv", 5) };
        var plan = RefreshPlanner.Plan(
            [("CmsFacilityOwners_Hospital.csv", 9), ("CmsFacilityEnrollment_Hospital.csv", 1), ("CmsFacilityEnrollment_Hospice.csv", 5), ("CmsFacilityEnrollment_SNF.csv", 2), ("CmsFacility.csv", 3)],
            loaded,
            null);

        // the older CmsFacility source is not confused with the longer names
        Assert.Equal(["CmsFacility.csv"], plan.Where(x => x.Source == "CmsFacility" && x.File is not null).Select(x => x.File).ToList());
        Assert.Equal(
            ["CmsFacilityEnrollment_Hospice.csv:False", "CmsFacilityEnrollment_Hospital.csv:True", "CmsFacilityEnrollment_SNF.csv:True"],
            plan.Where(x => x.Source == "CmsFacilityEnrollment").Select(x => $"{x.File}:{x.Import}").ToList());
        var imports = plan.Where(x => x.Import).Select(x => x.File).ToList();
        Assert.True(imports.IndexOf("CmsFacilityEnrollment_SNF.csv") < imports.IndexOf("CmsFacilityOwners_Hospital.csv"));
    }

    [Fact]
    public void Plan_SeveralYears_TakesTheLatest()
    {
        var step = RefreshPlanner.Plan([("CmsUtilizationByProvider_2022.csv", 1), ("CmsUtilizationByProvider_2023.csv", 1)], None, null).Single(x => x.Source == "CmsUtilizationByProvider");

        Assert.Equal("CmsUtilizationByProvider_2023.csv", step.File);
        Assert.Equal(2023, step.DataYear);
    }

    [Fact]
    public void Plan_OneSourcesNameIsNotAnotherSourcesPrefix()
    {
        // CmsUtilizationByProvider must not claim a CmsUtilizationByProviderAndService-style file, and OpenPayments files stay with their own source
        var plan = RefreshPlanner.Plan([("CmsOpenPaymentsGeneral_2024.csv", 1), ("CmsOpenPaymentsGeneralExtra.csv", 1)], None, null);

        Assert.Equal("CmsOpenPaymentsGeneral_2024.csv", plan.Single(x => x.Source == "CmsOpenPaymentsGeneral").File);
        Assert.Equal("no file in the folder", plan.Single(x => x.Source == "CmsOpenPaymentsResearch").Reason);
    }
}
