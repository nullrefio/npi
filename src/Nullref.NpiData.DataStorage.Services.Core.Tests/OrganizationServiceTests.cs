using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Services;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>
/// The organization pages (executive phase 1, G4): the clinicians who bill Medicare through an organization, from the computed billing table.
/// The mock data has two clinicians (SMITH Jane, PATEL Anil) billing through GENERAL HOSPITAL OF ATLANTA; the tests add rows for a second organization.
/// </summary>
public class OrganizationServiceTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private OrganizationService Service()
    {
        var taxonomy = GetService<TaxonomyService>();
        return GetService<OrganizationService>(taxonomy, ProviderService());
    }

    private async Task Bill(string clinicianNpi, string organizationNpi)
    {
        var ids = await context.Provider.AsNoTracking().Where(x => x.Npi == clinicianNpi || x.Npi == organizationNpi).ToDictionaryAsync(x => x.Npi, x => x.Id);
        context.ProviderBillingOrganization.Add(new DbEntity.ProviderBillingOrganization
        {
            ProviderId = ids[clinicianNpi],
            OrganizationProviderId = ids[organizationNpi],
            IndividualEnrollmentId = "I" + clinicianNpi,
            OrganizationEnrollmentId = "O" + organizationNpi,
            ComputedTimestamp = new DateTime(2026, 7, 21, 0, 0, 0, DateTimeKind.Utc),
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Find_AnOrganizationClinicianBillsThrough_HasCountsBySpecialtyCredentialAndState()
    {
        var model = await Service().Get(MockNpis.GeneralHospital);

        Assert.Equal(MockNpis.GeneralHospital, model.Npi);
        Assert.Equal("GENERAL HOSPITAL OF ATLANTA", model.Name);
        Assert.Equal(2, model.ClinicianCount);
        Assert.Equal(model.ClinicianCount, model.Specialties.Sum(x => x.Count));
        Assert.Equal(model.Specialties.Count, model.SpecialtyCount);
        Assert.All(model.Specialties, x => Assert.False(string.IsNullOrWhiteSpace(x.Label)));
        Assert.Equal(model.ClinicianCount, model.Credentials.Sum(x => x.Count));
        Assert.Equal(model.StateCount, model.States.Count);
        Assert.Equal(new DateTime(2026, 7, 21), new DateTime(model.ComputedAt.Year, model.ComputedAt.Month, model.ComputedAt.Day));
    }

    [Fact]
    public async Task Find_TheOrganizationIsAlsoAnEnrolledFacility_CarriesItsEnrollmentAndOwners()
    {
        var model = await Service().Get(MockNpis.GeneralHospital);

        Assert.NotNull(model.Enrollment);
        Assert.NotEmpty(model.Enrollment!.Owners);
    }

    [Fact]
    public async Task Find_AnIndividualNpi_IsNotFound()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get(MockNpis.SmithJane));
    }

    [Fact]
    public async Task Find_AnOrganizationNobodyBillsThrough_IsNotFound()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get(MockNpis.MainStreetPharmacy));
    }

    [Fact]
    public async Task Find_AnUnknownNpi_IsNotFound_AndAMalformedOneIsInvalid()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get("1234567893"));
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get("12345"));
    }

    [Fact]
    public async Task Find_ADeactivatedClinician_IsNotCounted()
    {
        await Bill(MockNpis.AdamsCarlDeactivated, MockNpis.GeneralHospital);

        Assert.Equal(2, (await Service().Get(MockNpis.GeneralHospital)).ClinicianCount);
    }

    [Fact]
    public async Task Find_ASuppressedPracticeAddress_IsCountedButNotPlacedOnTheMap()
    {
        var before = await Service().Get(MockNpis.GeneralHospital);
        var janeId = (await context.Provider.AsNoTracking().FirstAsync(x => x.Npi == MockNpis.SmithJane)).Id;
        context.ProviderDisplaySuppression.Add(new DbEntity.ProviderDisplaySuppression { ProviderId = janeId, SuppressPracticeAddress = true, Reason = "test", ReviewedBy = "test", RequestedDate = DateTime.UtcNow });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var after = await Service().Get(MockNpis.GeneralHospital);

        Assert.Equal(before.ClinicianCount, after.ClinicianCount);
        Assert.Equal(before.Zips.Sum(x => x.Count) - 1, after.Zips.Sum(x => x.Count));
    }

    [Fact]
    public async Task Clinicians_ListTheBillingClinicians_AndFilterBySpecialtyAndState()
    {
        var all = await Service().Get(MockNpis.GeneralHospital, new OrganizationCliniciansQueryModel());
        Assert.Equal(new[] { MockNpis.SmithJane, MockNpis.PatelAnilMd }.Order().ToList(), all.Items.Select(x => x.Npi).Order().ToList());

        var family = await Service().Get(MockNpis.GeneralHospital, new OrganizationCliniciansQueryModel { TaxonomyCode = "207Q00000X" });
        Assert.Equal(MockNpis.SmithJane, Assert.Single(family.Items).Npi);

        var wrongState = await Service().Get(MockNpis.GeneralHospital, new OrganizationCliniciansQueryModel { State = "ZZ" });
        Assert.Empty(wrongState.Items);
    }

    [Fact]
    public async Task Clinicians_ASuppressedAddress_StaysHiddenOnTheRoster()
    {
        var janeId = (await context.Provider.AsNoTracking().FirstAsync(x => x.Npi == MockNpis.SmithJane)).Id;
        context.ProviderDisplaySuppression.Add(new DbEntity.ProviderDisplaySuppression { ProviderId = janeId, SuppressPracticeAddress = true, Reason = "test", ReviewedBy = "test", RequestedDate = DateTime.UtcNow });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var page = await Service().Get(MockNpis.GeneralHospital, new OrganizationCliniciansQueryModel());

        var jane = page.Items.Single(x => x.Npi == MockNpis.SmithJane);
        Assert.True(jane.AddressSuppressed);
        Assert.Equal(5, jane.PracticePostalCode!.Length);
    }

    [Fact]
    public async Task Clinicians_AnIndividualNpiOrAnOrganizationNobodyBillsThrough_IsNotFound()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get(MockNpis.SmithJane, new OrganizationCliniciansQueryModel()));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get(MockNpis.MainStreetPharmacy, new OrganizationCliniciansQueryModel()));
    }

    [Fact]
    public async Task Clinicians_PageSizeAboveFifty_IsInvalid()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(MockNpis.GeneralHospital, new OrganizationCliniciansQueryModel { PageSize = 51 }));
    }

    [Fact]
    public async Task Leaderboard_RanksOrganizationsByClinicians_AndBreaksTiesByNpi()
    {
        await Bill(MockNpis.SmithJohn, MockNpis.AcmePrimaryCare);
        await Bill(MockNpis.JonesMaria, MockNpis.AcmePrimaryCare);

        var ranked = await Service().Get(new OrganizationLeaderboardQueryModel());
        Assert.Equal([MockNpis.AcmePrimaryCare, MockNpis.GeneralHospital], ranked.Items.Select(x => x.Npi).ToList());
        Assert.Equal([2, 2], ranked.Items.Select(x => x.ClinicianCount).ToList());

        await Bill(MockNpis.TaylorAlex, MockNpis.AcmePrimaryCare);
        ranked = await Service().Get(new OrganizationLeaderboardQueryModel());
        Assert.Equal([MockNpis.AcmePrimaryCare, MockNpis.GeneralHospital], ranked.Items.Select(x => x.Npi).ToList());
        Assert.Equal([3, 2], ranked.Items.Select(x => x.ClinicianCount).ToList());
    }

    [Fact]
    public async Task Leaderboard_EmptyData_IsAnEmptyPage()
    {
        context.ProviderBillingOrganization.RemoveRange(context.ProviderBillingOrganization);
        await context.SaveChangesAsync();

        var ranked = await Service().Get(new OrganizationLeaderboardQueryModel());

        Assert.Empty(ranked.Items);
    }

    [Fact]
    public async Task Leaderboard_FiltersBySpecialtyCodeGroupAndState()
    {
        await Bill(MockNpis.SmithJohn, MockNpis.AcmePrimaryCare);

        var byCode = await Service().Get(new OrganizationLeaderboardQueryModel { TaxonomyCode = "207Q00000X" });
        var general = Assert.Single(byCode.Items);
        Assert.Equal(MockNpis.GeneralHospital, general.Npi);
        Assert.Equal(1, general.ClinicianCount);

        var byGroup = await Service().Get(new OrganizationLeaderboardQueryModel { Group = TaxonomyGroups.PrimaryCare });
        Assert.Contains(byGroup.Items, x => x.Npi == MockNpis.GeneralHospital);

        var byState = await Service().Get(new OrganizationLeaderboardQueryModel { State = "ga" });
        Assert.Equal(2, byState.Items.Count);

        var none = await Service().Get(new OrganizationLeaderboardQueryModel { State = "WY" });
        Assert.Empty(none.Items);
    }

    [Fact]
    public async Task Leaderboard_SearchMatchesTheOrganizationName()
    {
        await Bill(MockNpis.SmithJohn, MockNpis.AcmePrimaryCare);

        var found = await Service().Get(new OrganizationLeaderboardQueryModel { Search = "acme" });

        Assert.Equal(MockNpis.AcmePrimaryCare, Assert.Single(found.Items).Npi);
    }

    [Fact]
    public async Task Leaderboard_BothACodeAndAGroup_OrAPageSizeAboveFifty_OrAnUnknownGroup_IsInvalid()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(new OrganizationLeaderboardQueryModel { TaxonomyCode = "207Q00000X", Group = TaxonomyGroups.PrimaryCare }));
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(new OrganizationLeaderboardQueryModel { PageSize = 51 }));
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(new OrganizationLeaderboardQueryModel { Group = "Not a field" }));
    }

    [Fact]
    public async Task Search_OrganizationResults_CarryTheirBillingClinicianCount_InOneGroupedQuery_AndIndividualsCarryNone()
    {
        await Bill(MockNpis.SmithJohn, MockNpis.AcmePrimaryCare);

        var found = await ProviderService().Get(new ProviderListQueryModel { EntityTypeFilter = [NpiEntityTypeConstants.Organization], PageSize = 50 });

        Assert.Equal(2, found.Items.Single(x => x.Npi == MockNpis.GeneralHospital).BillingClinicianCount);
        Assert.Equal(1, found.Items.Single(x => x.Npi == MockNpis.AcmePrimaryCare).BillingClinicianCount);
        // an organization nobody bills through has no count (not zero: absent is not negative)
        Assert.Null(found.Items.Single(x => x.Npi == MockNpis.MainStreetPharmacy).BillingClinicianCount);

        var individuals = await ProviderService().Get(new ProviderListQueryModel { EntityTypeFilter = [NpiEntityTypeConstants.Individual], PageSize = 50 });
        Assert.All(individuals.Items, x => Assert.Null(x.BillingClinicianCount));
    }
}
