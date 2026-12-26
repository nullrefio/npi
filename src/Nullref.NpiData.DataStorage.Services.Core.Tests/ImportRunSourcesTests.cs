namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The per-source views of the run history: <c>LatestBySource</c> and <c>Sources</c> (plan E1.3).</summary>
public class ImportRunSourcesTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private ImportRunService Service() => GetService<ImportRunService>();

    private static readonly DateTime Base = new(2026, 9, 1, 12, 0, 0, DateTimeKind.Utc);

    private void AddLeieRun(string file, ImportRunStatusConstants status, int hoursAfterBase, int unmatched = 0, DateTime? asOf = null, int? dataYear = null)
    {
        context.ImportRun.Add(new DbEntity.ImportRun
        {
            FileName = file,
            FileKind = ImportFileKindConstants.OigLeie,
            FileSizeBytes = 100,
            StartedTimestamp = Base.AddHours(hoursAfterBase),
            FinishedTimestamp = Base.AddHours(hoursAfterBase).AddMinutes(5),
            Status = status,
            RowsRead = 10,
            Inserted = 8,
            Unmatched = unmatched,
            SourceAsOfDate = asOf,
            SourceDataYear = dataYear,
            SourceUrl = "https://oig.hhs.gov/exclusions/exclusions_list.asp",
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

    [Fact]
    public async Task LatestBySource_ReturnsTheNewestSucceededRunOfThatKindOnly()
    {
        AddLeieRun("old.csv", ImportRunStatusConstants.Succeeded, 0);
        AddLeieRun("new.csv", ImportRunStatusConstants.Succeeded, 10, unmatched: 3, asOf: new DateTime(2026, 8, 1, 0, 0, 0, DateTimeKind.Utc), dataYear: 2026);
        AddLeieRun("failed.csv", ImportRunStatusConstants.Failed, 20);

        var run = await Service().Get(ImportFileKindConstants.OigLeie);

        Assert.Equal("new.csv", run.FileName);
        Assert.Equal(3, run.Unmatched);
        Assert.Equal(new NodaTime.LocalDate(2026, 8, 1), run.SourceAsOfDate);
        Assert.Equal(2026, run.SourceDataYear);
        Assert.Equal("https://oig.hhs.gov/exclusions/exclusions_list.asp", run.SourceUrl);
    }

    [Fact]
    public async Task LatestBySource_NeverLoaded_ReturnsNotFoundError()
    {
        var run = await Service().Get(ImportFileKindConstants.CmsClinicians);
        Assert.Equal("Not found.", Assert.Single(run.Errors).Message);
    }

    [Theory]
    [InlineData(ImportFileKindConstants.Unknown)]
    [InlineData((ImportFileKindConstants)999)]
    public async Task LatestBySource_NotASource_ReturnsNotFoundError(ImportFileKindConstants kind)
    {
        var run = await Service().Get(kind);
        Assert.Equal("Not found.", Assert.Single(run.Errors).Message);
    }

    [Fact]
    public async Task Sources_ReturnsOneRunPerKind_NewestFirst_AndSkipsFailedOnes()
    {
        AddLeieRun("old.csv", ImportRunStatusConstants.Succeeded, 0);
        AddLeieRun("new.csv", ImportRunStatusConstants.Succeeded, 10);
        AddLeieRun("failed.csv", ImportRunStatusConstants.Failed, 20);

        var sources = await Service().Sources();

        // mock data: NppesFull (succeeded) and NuccTaxonomy (succeeded) plus the NppesWeekly run that failed, so not listed
        Assert.Equal(3, sources.Items.Count);
        Assert.Equal(sources.Items.Select(x => x.FileKind).Distinct().Count(), sources.Items.Count);
        Assert.DoesNotContain(sources.Items, x => x.FileKind == ImportFileKindConstants.NppesWeekly);
        Assert.Equal("new.csv", sources.Items.Single(x => x.FileKind == ImportFileKindConstants.OigLeie).FileName);
        Assert.Equal(sources.Items.OrderByDescending(x => x.FinishedTimestamp).Select(x => x.ImportRunId), sources.Items.Select(x => x.ImportRunId));
    }

    [Fact]
    public async Task Sources_TwoRunsFinishAtTheSameInstant_ReturnsExactlyOne()
    {
        AddLeieRun("a.csv", ImportRunStatusConstants.Succeeded, 0);
        AddLeieRun("b.csv", ImportRunStatusConstants.Succeeded, 0);

        var sources = await Service().Sources();

        Assert.Single(sources.Items, x => x.FileKind == ImportFileKindConstants.OigLeie);
    }
}
