namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

public class ImportRunServiceTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private ImportRunService Service() => GetService<ImportRunService>();

    [Fact]
    public async Task Get_NoFilter_ReturnsAllRunsNewestFirst()
    {
        var page = await Service().Get(new ImportRunListQueryModel());

        Assert.Equal(3, page.TotalItems);
        Assert.Equal([MockDataSeeder.FailedFileName, MockDataSeeder.FullFileName, MockDataSeeder.TaxonomyFileName], page.Items.Select(x => x.FileName).ToList());
    }

    [Fact]
    public async Task StateExclusionCoverage_ListsEachLoadedStateOnce_WithListingsAndProviders()
    {
        var coverage = (await Service().StateExclusionCoverage()).Items;

        Assert.Equal(["AZ", "IA", "NY"], coverage.Select(x => x.StateCode).ToList());
        Assert.All(coverage, x =>
        {
            Assert.NotEmpty(x.ListName);
            Assert.True(x.Listings >= x.Providers && x.Providers >= 1);
        });
    }

    [Fact]
    public async Task Get_StatusFilterFailed_ReturnsTheFailedRun()
    {
        var page = await Service().Get(new ImportRunListQueryModel { StatusFilter = [ImportRunStatusConstants.Failed] });

        var run = Assert.Single(page.Items);
        Assert.Equal(ImportFileKindConstants.NppesWeekly, run.FileKind);
        Assert.Equal(2, run.Rejected);
    }

    [Fact]
    public async Task Get_FileKindFilter_ReturnsThatKind()
    {
        var page = await Service().Get(new ImportRunListQueryModel { FileKindFilter = [ImportFileKindConstants.NuccTaxonomy] });

        Assert.Equal(MockDataSeeder.TaxonomyFileName, Assert.Single(page.Items).FileName);
    }

    [Fact]
    public async Task Get_EverySortableField_SortsAscendingAndDescending()
    {
        foreach (var field in SortableFields.Of<ImportRunListModel>())
        {
            var asc = await Service().Get(new ImportRunListQueryModel { PageSize = 100, Order = $"{field},Asc" });
            var desc = await Service().Get(new ImportRunListQueryModel { PageSize = 100, Order = $"{field},Desc" });

            Assert.Equal(3, asc.Items.Count);
            Assert.Equal(asc.Items.Select(x => x.ImportRunId).Order().ToList(), desc.Items.Select(x => x.ImportRunId).Order().ToList());
        }
    }

    [Fact]
    public async Task Get_PageSizeAboveMaximum_Throws422()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(new ImportRunListQueryModel { PageSize = ImportRunListQueryModel.MaxPageSize + 1 }));
    }

    [Fact]
    public async Task Find_FailedRun_ReturnsItsErrors()
    {
        var id = context.ImportRun.Single(x => x.FileName == MockDataSeeder.FailedFileName).Id;

        var run = await Service().Get(id);

        Assert.Equal(ImportRunStatusConstants.Failed, run.Status);
        Assert.Equal([4, 9], run.Errors.Select(x => x.RowNumber).Order().ToList());
        Assert.Equal("1234567890", run.Errors.Single(x => x.RowNumber == 4).Npi);
        Assert.Null(run.Errors.Single(x => x.RowNumber == 9).Npi);
    }

    [Fact]
    public async Task Find_UnknownId_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get(Guid.NewGuid()));
    }

    [Fact]
    public async Task Latest_ReturnsTheLastSucceededProviderRun()
    {
        var run = await Service().Get();

        Assert.Equal(MockDataSeeder.FullFileName, run.FileName);
        Assert.Equal(ImportRunStatusConstants.Succeeded, run.Status);
        Assert.NotNull(run.FinishedTimestamp);
    }

    [Fact]
    public async Task Latest_IgnoresTheTaxonomyRunEvenWhenNewer()
    {
        var taxonomyRun = context.ImportRun.Single(x => x.FileName == MockDataSeeder.TaxonomyFileName);
        taxonomyRun.FinishedTimestamp = DateTime.UtcNow;
        await context.SaveChangesAsync();

        var run = await Service().Get();

        Assert.Equal(ImportFileKindConstants.NppesFull, run.FileKind);
    }

    [Fact]
    public async Task Latest_AWeeklyRunThatSucceededLater_IsLatest()
    {
        context.ImportRun.Add(new DbEntity.ImportRun
        {
            FileName = "weekly-ok.csv",
            FileKind = ImportFileKindConstants.NppesWeekly,
            Status = ImportRunStatusConstants.Succeeded,
            StartedTimestamp = new DateTime(2026, 9, 20, 1, 0, 0, DateTimeKind.Utc),
            FinishedTimestamp = new DateTime(2026, 9, 20, 1, 5, 0, DateTimeKind.Utc),
        });
        await context.SaveChangesAsync();

        var run = await Service().Get();

        Assert.Equal("weekly-ok.csv", run.FileName);
    }

    [Fact]
    public async Task Latest_NoSuccessfulRun_ThrowsNotFound()
    {
        context.ImportRun.RemoveRange(context.ImportRun.Where(x => x.Status == ImportRunStatusConstants.Succeeded));
        await context.SaveChangesAsync();

        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get());
    }
}
