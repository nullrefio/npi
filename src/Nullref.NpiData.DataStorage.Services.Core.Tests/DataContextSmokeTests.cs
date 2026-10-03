namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>
/// Building the context is what makes <c>ContextBase</c> run its guards (every string has a
/// <c>MaxLength</c>, every value type is <c>[Required]</c>), so a missing annotation fails here
/// rather than at the first migration or the first request.
/// </summary>
public class DataContextSmokeTests
{
    private static DataContext NewContext()
    {
        var options = new DbContextOptionsBuilder<DataContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new DataContext(new ContextStartup("test-user"), options);
    }

    [Fact]
    public void Build_Context_ContainsEveryEntity()
    {
        // Arrange
        using var context = NewContext();

        // Act
        var names = context.Model.GetEntityTypes().Select(x => x.ClrType.Name).OrderBy(x => x).ToList();

        // Assert
        Assert.Equal(["ImportRun", "ImportRunError", "Provider", "ProviderTaxonomy", "Taxonomy"], names);
    }

    [Fact]
    public async Task Save_ProviderWithTaxonomyAndImportRun_RoundTripsWithNavigations()
    {
        // Arrange
        using var context = NewContext();
        var run = new DbEntity.ImportRun { FileName = "sample.csv", FileKind = ImportFileKindConstants.NppesFull, Status = ImportRunStatusConstants.Succeeded };
        var provider = new DbEntity.Provider
        {
            Npi = "1234567893",
            EntityType = NpiEntityTypeConstants.Individual,
            LastName = "SMITH",
            FirstName = "JANE",
            SourceHash = new string('A', DbEntity.Provider.MaxLengthValues.SourceHash),
            LastImportRunId = run.Id,
            ProviderTaxonomyList = [new DbEntity.ProviderTaxonomy { Slot = 1, TaxonomyCode = "207Q00000X", IsPrimary = true }],
        };
        context.ImportRun.Add(run);
        context.Provider.Add(provider);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        // Act
        var loaded = await context.Provider.Include(x => x.ProviderTaxonomyList).Include(x => x.LastImportRun).SingleAsync();

        // Assert
        Assert.Equal("1234567893", loaded.Npi);
        Assert.Single(loaded.ProviderTaxonomyList);
        Assert.Equal("207Q00000X", loaded.ProviderTaxonomyList[0].TaxonomyCode);
        Assert.Equal("sample.csv", loaded.LastImportRun.FileName);
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData("2020-01-01", null, false)]
    [InlineData("2020-01-01", "2021-01-01", true)]
    [InlineData("2021-01-01", "2020-01-01", false)]
    public void IsActive_DeactivationAndReactivationDates_Computed(string? deactivated, string? reactivated, bool expected)
    {
        // Arrange
        var provider = new DbEntity.Provider
        {
            DeactivationDate = deactivated is null ? null : DateTime.SpecifyKind(DateTime.Parse(deactivated), DateTimeKind.Utc),
            ReactivationDate = reactivated is null ? null : DateTime.SpecifyKind(DateTime.Parse(reactivated), DateTimeKind.Utc),
        };

        // Act
        var isActive = provider.IsActive;

        // Assert
        Assert.Equal(expected, isActive);
    }
}
