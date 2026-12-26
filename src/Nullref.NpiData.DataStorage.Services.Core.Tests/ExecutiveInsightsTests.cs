using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Landing.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.ProviderChange.Services;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The chart data behind the landing, facility and change pages (executive phase 1, G7).</summary>
public class ExecutiveInsightsTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private static readonly DateTime Computed = new(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc);

    private LandingService Landing() => GetService<LandingService>();

    private void Supply(string county, string code, int count, int years0To9 = 0, int years10To19 = 0)
    {
        context.MarketSupply.Add(new DbEntity.MarketSupply
        {
            CountyFips = county, TaxonomyCode = code, ProviderCount = count, KnownGraduationYearCount = years0To9 + years10To19,
            Years0To9 = years0To9, Years10To19 = years10To19, ComputedTimestamp = Computed,
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

    [Fact]
    public async Task SpecialtyInsights_WithNoComputedRows_IsEmptyButNotAnError()
    {
        var model = await Landing().GetSpecialtyInsights("family-medicine", null);

        Assert.Equal("family-medicine", model.Slug);
        Assert.Empty(model.Counties);
        Assert.Null(model.GraduationBands);
        Assert.Null(model.SupplyComputed);
    }

    [Fact]
    public async Task SpecialtyInsights_UnknownSlug_IsNotFound() =>
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Landing().GetSpecialtyInsights("underwater-basket-weaving", null));

    [Fact]
    public async Task SpecialtyInsights_SumsTheCountiesAndScopesToAState()
    {
        Supply("13121", "207Q00000X", 10, years0To9: 4, years10To19: 2);
        Supply("13089", "207Q00000X", 5, years0To9: 1);
        Supply("48453", "207Q00000X", 7, years10To19: 3);
        Supply("13121", "208D00000X", 99);

        var national = await Landing().GetSpecialtyInsights("family-medicine", null);
        // counties with a population but no clinicians stay in the list with a zero count, so the map can shade them
        Assert.Equal(22, national.Counties.Sum(x => x.ProviderCount));
        Assert.Equal(10, national.Counties.Single(x => x.CountyFips == "13121").ProviderCount);
        Assert.Equal(22, national.GraduationBands!.ProviderCount);
        Assert.Equal(5, national.GraduationBands.Years0To9);
        Assert.Equal(5, national.GraduationBands.Years10To19);
        Assert.Equal(["Georgia", "Texas"], national.TopAreas.Select(x => x.Label).ToList());
        Assert.NotNull(national.SupplyComputed);

        var georgia = await Landing().GetSpecialtyInsights("family-medicine", "ga");
        Assert.Equal("GA", georgia.State);
        Assert.All(georgia.Counties, x => Assert.StartsWith("13", x.CountyFips));
        Assert.Equal(15, georgia.Counties.Sum(x => x.ProviderCount));
        Assert.Equal(15, georgia.GraduationBands!.ProviderCount);
    }

    [Fact]
    public async Task LocationInsights_AStateHasItsTopSpecialties_AndAnUnknownStateIsNotFound()
    {
        var model = await Landing().GetLocationInsights("GA", null);

        Assert.Equal("State", model.Scope);
        Assert.Equal("family-medicine", model.TopSpecialties[0].Code);
        Assert.Equal(900, model.TopSpecialties[0].Value);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Landing().GetLocationInsights("ZZ", null));
    }

    [Fact]
    public async Task LocationInsights_ACityIsScopedToTheCity_WithoutCounties()
    {
        Supply("13121", "207Q00000X", 10);
        var model = await Landing().GetLocationInsights("GA", "atlanta");

        Assert.Equal("City", model.Scope);
        Assert.Equal(300, model.TopSpecialties[0].Value);
        Assert.Empty(model.Counties);
    }

    [Fact]
    public async Task RegistryInsights_TotalsTheSpecialtiesAcrossStates()
    {
        var model = await Landing().GetRegistryInsights();

        Assert.Equal("Country", model.Scope);
        Assert.Equal(900 + 700 + 3 + 25, model.TopSpecialties.Single(x => x.Code == "family-medicine").Value);
    }

    [Fact]
    public async Task CountyInsights_ListsTheSpecialtiesOfOneCounty_AndABadCodeIsNotFound()
    {
        Supply("13121", "207Q00000X", 10);
        Supply("13121", "208D00000X", 30);

        var model = await Landing().GetCountyInsights("13121");
        Assert.Equal(2, model.TopSpecialties.Count);
        Assert.Equal(30, model.TopSpecialties[0].Value);
        Assert.Empty((await Landing().GetCountyInsights("99999")).TopSpecialties);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Landing().GetCountyInsights("13x21"));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Landing().GetCountyInsights("131"));
    }

    [Fact]
    public async Task ClinicianSpecialties_CountsEachAffiliatedClinicianOnceByPrimarySpecialty()
    {
        var model = await GetService<FacilityService>().GetClinicianSpecialties(MockEnrichment.PeachtreeGeneralCcn);

        Assert.True(model.Total >= 1);
        Assert.Equal(model.Total, model.Items.Sum(x => x.Count) + model.OtherCount);
        Assert.All(model.Items, x => Assert.False(string.IsNullOrWhiteSpace(x.Name)));
    }

    [Fact]
    public async Task ClinicianSpecialties_ABadCcn_IsRejected_AndAFacilityWithoutClinicians_IsEmpty()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => GetService<FacilityService>().GetClinicianSpecialties("12"));
        var empty = await GetService<FacilityService>().GetClinicianSpecialties("ZZZZZZ");
        Assert.Equal(0, empty.Total);
        Assert.Empty(empty.Items);
    }

    [Fact]
    public async Task Weekly_WithNoChanges_HasNoRows()
    {
        var model = await GetService<ProviderChangeService>().GetWeekly();

        Assert.False(model.HasRows);
        Assert.Empty(model.Weeks);
    }

    [Fact]
    public async Task Weekly_GroupsTheLastCompleteWeeks_AndLeavesOutTheCurrentOne()
    {
        var today = dateService.CurrentDate;
        var thisMonday = new DateTime(today.Year, today.Month, today.Day, 12, 0, 0, DateTimeKind.Utc);
        thisMonday = thisMonday.AddDays(-(((int)thisMonday.DayOfWeek + 6) % 7));
        long sequence = 0;
        void Add(ProviderChangeTypeConstants type, DateTime at)
        {
            var provider = context.Provider.AsNoTracking().First();
            var change = new DbEntity.ProviderChange
            {
                ProviderId = provider.Id, Npi = provider.Npi, ChangeType = type, ImportRunId = context.ImportRun.AsNoTracking().First().Id,
                DetectedTimestamp = at, Summary = "x",
            };
            context.ProviderChange.Add(change);
            context.Entry(change).Property(x => x.Sequence).CurrentValue = ++sequence;
            context.SaveChanges();
            context.ChangeTracker.Clear();
        }

        Add(ProviderChangeTypeConstants.NameChanged, thisMonday.AddDays(-3));
        Add(ProviderChangeTypeConstants.NameChanged, thisMonday.AddDays(-2));
        Add(ProviderChangeTypeConstants.MedicareRevoked, thisMonday.AddDays(-4));
        Add(ProviderChangeTypeConstants.ExclusionAdded, thisMonday.AddDays(-1));
        Add(ProviderChangeTypeConstants.NameChanged, thisMonday.AddHours(1));

        var model = await GetService<ProviderChangeService>().GetWeekly();

        Assert.True(model.HasRows);
        Assert.Equal(ProviderChangeService.WeeklyWeeks, model.Weeks.Count);
        var last = model.Weeks[^1];
        Assert.Equal(2, last.Registry);
        Assert.Equal(1, last.Medicare);
        Assert.Equal(1, last.ExclusionsAndLicenses);
        Assert.Equal(4, model.Weeks.Sum(x => x.Registry + x.Medicare + x.ExclusionsAndLicenses));
    }
}
