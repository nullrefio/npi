using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Utilities;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The CMS Medicare enrollment enrichment (E4.2): the detail section and the three filters.</summary>
public class ProviderMedicareTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private async Task<List<string>> Search(ProviderListQueryModel query)
        => (await ProviderService().Get(query)).Items.Select(x => x.Npi).OrderBy(x => x).ToList();

    private static List<string> Npis(params string[] npis) => npis.OrderBy(x => x).ToList();

    [Fact]
    public async Task Find_Enrolled_HasStatesTypesAndOrderReferring()
    {
        var medicare = (await ProviderService().Get(MockNpis.SmithJane)).Medicare!;

        Assert.True(medicare.Enrolled);
        Assert.Equal(["FL", "GA"], medicare.EnrollmentStates);
        Assert.Equal(["PRACTITIONER - FAMILY PRACTICE"], medicare.EnrollmentTypes);
        Assert.True(medicare.CanOrderAndRefer);
        Assert.True(medicare.OrderReferring!.PartB);
        Assert.True(medicare.OrderReferring.Dme);
        Assert.False(medicare.OrderReferring.Hospice);
        Assert.False(medicare.OptedOut);
        Assert.False(medicare.Revoked);
    }

    [Fact]
    public async Task Find_CurrentOptOut_IsOptedOutWithTheEndDate()
    {
        var medicare = (await ProviderService().Get(MockNpis.SmithJohn)).Medicare!;

        Assert.True(medicare.OptedOut);
        Assert.Equal(new NodaTime.LocalDate(2099, 12, 31), medicare.OptOutUntil);
        Assert.False(medicare.Enrolled);
        Assert.Null(medicare.CanOrderAndRefer);
        Assert.Null(medicare.OrderReferring);
        Assert.Empty(medicare.EnrollmentStates);
    }

    [Fact]
    public async Task Find_EndedOptOut_IsListedButNotCurrent()
    {
        var medicare = (await ProviderService().Get(MockNpis.JonesMaria)).Medicare!;

        Assert.False(medicare.OptedOut);
        Assert.Null(medicare.OptOutUntil);
        var period = Assert.Single(medicare.OptOuts);
        Assert.False(period.IsCurrent);
        Assert.Equal(new NodaTime.LocalDate(2017, 1, 1), period.EndDate);
    }

    [Fact]
    public async Task Find_Revoked_StatesDateReasonAndBar()
    {
        var medicare = (await ProviderService().Get(MockNpis.PatelAnilMd)).Medicare!;

        Assert.True(medicare.Enrolled);
        Assert.True(medicare.Revoked);
        var revocation = Assert.Single(medicare.Revocations);
        Assert.Equal(new NodaTime.LocalDate(2023, 3, 15), revocation.RevocationDate);
        Assert.Equal("Felony conviction", revocation.ReasonDescription);
        Assert.Equal(new NodaTime.LocalDate(2026, 3, 15), revocation.ReenrollmentBarEndDate);
    }

    [Fact]
    public async Task Find_NpiInNoMedicareFile_HasNullMedicareNotNotEnrolled()
        => Assert.Null((await ProviderService().Get(MockNpis.LeeSam)).Medicare);

    [Fact]
    public async Task Search_MedicareEnrolled_ReturnsOnlyProvidersWithAnEnrollment()
        => Assert.Equal(Npis(MockNpis.SmithJane, MockNpis.PatelAnilMd), await Search(new ProviderListQueryModel { MedicareEnrolled = true }));

    [Fact]
    public async Task Search_MedicareOptedOut_ReturnsOnlyCurrentOptOuts()
        => Assert.Equal(Npis(MockNpis.SmithJohn), await Search(new ProviderListQueryModel { MedicareOptedOut = true }));

    [Fact]
    public async Task Search_CanOrderAndRefer_ReturnsOnlyListedProviders()
        => Assert.Equal(Npis(MockNpis.SmithJane), await Search(new ProviderListQueryModel { CanOrderAndRefer = true }));

    [Fact]
    public async Task Search_FalseFlags_ApplyNoFilter()
    {
        var all = await Search(new ProviderListQueryModel());
        var flagged = await Search(new ProviderListQueryModel { MedicareEnrolled = false, MedicareOptedOut = false, CanOrderAndRefer = false });

        Assert.Equal(all, flagged);
    }

    [Fact]
    public async Task Search_MedicareFilters_CombineWithAnExistingFilter()
        => Assert.Equal(Npis(MockNpis.SmithJane), await Search(new ProviderListQueryModel { MedicareEnrolled = true, GraduationYearTo = 2010, OffersTelehealth = true }));

    [Fact]
    public async Task FindMany_FillsMedicareForEachProvider()
    {
        var result = await ProviderService().Get(new ProviderBatchQueryModel { NpiFilter = [MockNpis.SmithJane, MockNpis.LeeSam] });

        Assert.NotNull(result.Items.Single(x => x.Npi == MockNpis.SmithJane).Medicare);
        Assert.Null(result.Items.Single(x => x.Npi == MockNpis.LeeSam).Medicare);
    }

    [Fact]
    public async Task Find_Pending_IsPendingAndNothingElse()
    {
        var medicare = (await ProviderService().Get(MockNpis.TaylorAlex)).Medicare!;

        Assert.True(medicare.EnrollmentPending);
        Assert.Equal([PendingEnrollmentCategoryConstants.Physician], medicare.EnrollmentPendingCategories);
        Assert.False(medicare.Enrolled);
        Assert.False(medicare.Revoked);
        Assert.Null(medicare.RevalidationDueDate);
    }

    [Fact]
    public async Task Find_RevalidationDue_ShowsTheNextDateAndNeverAPastOne()
    {
        var jane = (await ProviderService().Get(MockNpis.SmithJane)).Medicare!;
        Assert.Equal(new NodaTime.LocalDate(2099, 6, 30), jane.RevalidationDueDate);
        Assert.False(jane.EnrollmentPending);

        // SMITH John has only a date in the past: the section exists (the file lists him) but no due date is shown
        var john = (await ProviderService().Get(MockNpis.SmithJohn)).Medicare!;
        Assert.Null(john.RevalidationDueDate);
    }

    [Fact]
    public async Task Search_MedicareEnrollmentPending_ReturnsOnlyListedProviders()
        => Assert.Equal(Npis(MockNpis.TaylorAlex), await Search(new ProviderListQueryModel { MedicareEnrollmentPending = true }));

    [Fact]
    public async Task Search_MedicareEnrollmentPendingFalse_AppliesNoFilter()
        => Assert.Equal(await Search(new ProviderListQueryModel()), await Search(new ProviderListQueryModel { MedicareEnrollmentPending = false }));

    // PPEF (executive phase 1, G3): bills through, Medicare specialties, enrollment locations and the two filters

    [Fact]
    public async Task Find_BillsThrough_ListsTheOrganizationWithItsNpiAndName()
    {
        var medicare = (await ProviderService().Get(MockNpis.SmithJane)).Medicare!;

        var organization = Assert.Single(medicare.BillsThrough);
        Assert.Equal(MockNpis.GeneralHospital, organization.OrganizationNpi);
        Assert.False(string.IsNullOrWhiteSpace(organization.OrganizationName));
        Assert.Equal("GA", organization.EnrollmentState);
    }

    [Fact]
    public async Task Find_MedicareSpecialties_PrimaryFirstThenSecondary_WithCrosswalkedNames()
    {
        var medicare = (await ProviderService().Get(MockNpis.SmithJane)).Medicare!;

        Assert.Equal(["14-08", "14-11"], medicare.MedicareSpecialties.Select(x => x.ProviderTypeCode).ToList());
        Assert.Equal([true, false], medicare.MedicareSpecialties.Select(x => x.IsPrimary).ToList());
        Assert.Equal(["Allopathic & Osteopathic Physicians; Family Medicine"], medicare.MedicareSpecialties[0].NuccNames);
        Assert.Equal(["Allopathic & Osteopathic Physicians; Internal Medicine"], medicare.MedicareSpecialties[1].NuccNames);
    }

    [Fact]
    public async Task Find_EnrollmentLocations_AreDistinctAndSortedByState()
    {
        var medicare = (await ProviderService().Get(MockNpis.SmithJane)).Medicare!;

        Assert.Equal([("FL", "MIAMI", "33101"), ("GA", "ATLANTA", "30342")], medicare.EnrollmentLocations.Select(x => (x.State!, x.City!, x.Zip5!)).ToList());
    }

    [Fact]
    public async Task Find_ProviderWithoutPpefRows_HasEmptyListsNotNull()
    {
        var medicare = (await ProviderService().Get(MockNpis.SmithJohn)).Medicare!;

        Assert.Empty(medicare.BillsThrough);
        Assert.Empty(medicare.MedicareSpecialties);
        Assert.Empty(medicare.EnrollmentLocations);
    }

    [Fact]
    public async Task Search_ReassignsToNpi_ReturnsTheCliniciansWhoBillThroughTheOrganization()
    {
        Assert.Equal(Npis(MockNpis.SmithJane, MockNpis.PatelAnilMd), await Search(new ProviderListQueryModel { ReassignsToNpi = MockNpis.GeneralHospital }));
        Assert.Empty(await Search(new ProviderListQueryModel { ReassignsToNpi = "1999999999" }));
        // an individual's NPI is not an organization: nobody bills through it
        Assert.Empty(await Search(new ProviderListQueryModel { ReassignsToNpi = MockNpis.SmithJane }));
        // combined with another filter it narrows
        Assert.Equal(Npis(MockNpis.SmithJane), await Search(new ProviderListQueryModel { ReassignsToNpi = MockNpis.GeneralHospital, MedicareSpecialtyFilter = ["14-08"] }));
    }

    [Fact]
    public async Task Search_MedicareSpecialtyFilter_MatchesPrimaryTypesAndSecondarySpecialties()
    {
        Assert.Equal(Npis(MockNpis.SmithJane), await Search(new ProviderListQueryModel { MedicareSpecialtyFilter = ["14-08"] }));
        // 14-11 is Patel's primary type and Jane's secondary specialty
        Assert.Equal(Npis(MockNpis.SmithJane, MockNpis.PatelAnilMd), await Search(new ProviderListQueryModel { MedicareSpecialtyFilter = ["14-11"] }));
        Assert.Equal(Npis(MockNpis.SmithJane, MockNpis.PatelAnilMd), await Search(new ProviderListQueryModel { MedicareSpecialtyFilter = ["14-08", "14-11"] }));
        Assert.Empty(await Search(new ProviderListQueryModel { MedicareSpecialtyFilter = ["99-99"] }));
    }

    [Fact]
    public void Validate_PpefFilters_RejectBadValues()
    {
        Assert.ThrowsAny<Exception>(() => new ProviderListQueryModel { ReassignsToNpi = "12345" }.Validate());
        Assert.ThrowsAny<Exception>(() => new ProviderListQueryModel { MedicareSpecialtyFilter = ["14-08;"] }.Validate());
        Assert.ThrowsAny<Exception>(() => new ProviderListQueryModel { MedicareSpecialtyFilter = [.. Enumerable.Repeat("14-08", ProviderListQueryModel.MaxMedicareSpecialtyFilterItems + 1)] }.Validate());
        new ProviderListQueryModel { ReassignsToNpi = MockNpis.GeneralHospital, MedicareSpecialtyFilter = ["14-08", "A0"] }.Validate();
    }

    [Fact]
    public void Build_MedicareSpecialties_OnePerCode_PrimaryWinsOverSecondary_AndUnmappedHasNoNames()
    {
        var crosswalk = new Dictionary<string, List<string>> { ["08"] = ["Family Medicine"] };

        var list = MedicareSpecialtyBuilder.Build(
            [("14-08", "FAMILY"), ("14-08", "FAMILY"), (null, null)],
            [("14-08", null), ("30-99", "OTHER"), ("14-70", "UNMAPPED")],
            crosswalk);

        Assert.Equal(["14-08", "14-70", "30-99"], list.Select(x => x.ProviderTypeCode).ToList());
        Assert.Equal([true, false, false], list.Select(x => x.IsPrimary).ToList());
        Assert.Equal(["Family Medicine"], list[0].NuccNames);
        Assert.Empty(list[1].NuccNames);
        Assert.Equal("08", "14-08".ToCrosswalkCode());
        Assert.Equal("A0", "A0".ToCrosswalkCode());
    }
}
