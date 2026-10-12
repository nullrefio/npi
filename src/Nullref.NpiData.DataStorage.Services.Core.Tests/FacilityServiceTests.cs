using Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Services;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

public class FacilityServiceTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private FacilityService Service() => GetService<FacilityService>();

    [Fact]
    public async Task Get_NoSearch_ListsEveryFacilityByName()
    {
        var page = await Service().Get(new FacilityListQueryModel());

        Assert.Equal(3, page.TotalItems);
        Assert.Equal(["DECATUR LONG TERM ACUTE CARE", "HOUSTON REHABILITATION INSTITUTE", "PEACHTREE GENERAL HOSPITAL"], page.Items.Select(x => x.Name).ToList());
    }

    [Fact]
    public async Task Get_SearchByNameWordCaseInsensitive()
    {
        var page = await Service().Get(new FacilityListQueryModel { Search = "peachtree" });

        Assert.Equal(MockEnrichment.PeachtreeGeneralCcn, Assert.Single(page.Items).Ccn);
    }

    [Fact]
    public async Task Get_SearchByCityAndByCcn()
    {
        Assert.Equal(MockEnrichment.HoustonRehabCcn, Assert.Single((await Service().Get(new FacilityListQueryModel { Search = "houston" })).Items).Ccn);
        Assert.Equal(MockEnrichment.DecaturLtacCcn, Assert.Single((await Service().Get(new FacilityListQueryModel { Search = "1120" })).Items).Ccn);
    }

    [Fact]
    public async Task Get_TwoWords_BothMustMatch()
    {
        Assert.Single((await Service().Get(new FacilityListQueryModel { Search = "decatur long" })).Items);
        Assert.Empty((await Service().Get(new FacilityListQueryModel { Search = "decatur houston" })).Items);
    }

    [Fact]
    public async Task Get_StateAndTypeFilters()
    {
        Assert.Equal(2, (await Service().Get(new FacilityListQueryModel { StateFilter = ["ga"] })).TotalItems);
        Assert.Equal(MockEnrichment.HoustonRehabCcn, Assert.Single((await Service().Get(new FacilityListQueryModel { FacilityTypeFilter = [FacilityTypeConstants.InpatientRehab] })).Items).Ccn);
        Assert.Equal(MockEnrichment.PeachtreeGeneralCcn, Assert.Single((await Service().Get(new FacilityListQueryModel { StateFilter = ["GA"], FacilityTypeFilter = [FacilityTypeConstants.Hospital, FacilityTypeConstants.Dialysis] })).Items).Ccn);
    }

    [Fact]
    public async Task Get_Paging_ReturnsTheRequestedPage()
    {
        var page = await Service().Get(new FacilityListQueryModel { PageSize = 2, PageNumber = 2 });

        Assert.Equal(3, page.TotalItems);
        Assert.Equal("PEACHTREE GENERAL HOSPITAL", Assert.Single(page.Items).Name);
    }

    [Theory]
    [InlineData("Name")]
    [InlineData("City")]
    [InlineData("State")]
    [InlineData("Ccn")]
    [InlineData("FacilityType")]
    public async Task Get_EverySortableField_Sorts(string field)
    {
        Assert.Contains(field, SortableFields.Of<FacilityListModel>());

        var ascending = await Service().Get(new FacilityListQueryModel { Order = $"{field},Asc" });
        SortableFields.AssertOrdered(ascending.Items, field, true);
        var descending = await Service().Get(new FacilityListQueryModel { Order = $"{field},Desc" });
        SortableFields.AssertOrdered(descending.Items, field, false);
    }

    [Fact]
    public async Task Find_ReturnsTheFacilityAndItsAffiliatedProviderCount()
    {
        var model = await Service().Get(MockEnrichment.PeachtreeGeneralCcn);

        Assert.Equal("PEACHTREE GENERAL HOSPITAL", model.Name);
        Assert.Equal(FacilityTypeConstants.Hospital, model.FacilityType);
        Assert.Equal(4, model.OverallStarRating);
        Assert.Equal(3, model.AffiliatedProviderCount);
        Assert.Null((await Service().Get(MockEnrichment.DecaturLtacCcn)).OverallStarRating);
    }

    [Fact]
    public async Task Find_LowercaseAndSpaces_AreNormalized()
    {
        Assert.Equal(MockEnrichment.HoustonRehabCcn, (await Service().Get(" " + MockEnrichment.HoustonRehabCcn + " ")).Ccn);
    }

    [Fact]
    public async Task Find_UnknownCcn_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get(MockEnrichment.UnlistedCcn));
    }

    [Theory]
    [InlineData("")]
    [InlineData("1234")]
    [InlineData("12345!")]
    public async Task Find_BadCcn_Throws422(string ccn)
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(ccn));
    }

    [Theory]
    [InlineData(0, 25)]
    [InlineData(1, 101)]
    public async Task Get_BadPaging_Throws422OrIsRaised(int page, int size)
    {
        if (size > FacilityListQueryModel.MaxPageSize)
        {
            await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(new FacilityListQueryModel { PageNumber = page, PageSize = size }));
        }
        else
        {
            Assert.Equal(1, (await Service().Get(new FacilityListQueryModel { PageNumber = page, PageSize = size })).PageNumber);
        }
    }

    [Fact]
    public async Task Get_Is340B_KeepsOnlyFacilitiesWithAnActiveEntity()
    {
        // Houston Rehab's entity ended in 2022, so only Peachtree General remains
        var page = await Service().Get(new FacilityListQueryModel { Is340B = true });
        Assert.Equal(MockEnrichment.PeachtreeGeneralCcn, Assert.Single(page.Items).Ccn);

        // false lists the others; not set lists all
        Assert.Equal(2, (await Service().Get(new FacilityListQueryModel { Is340B = false })).TotalItems);
        Assert.Equal(3, (await Service().Get(new FacilityListQueryModel())).TotalItems);
    }

    [Fact]
    public async Task Find_Shows340BParticipation_ActiveAndEnded()
    {
        var peachtree = await Service().Get(MockEnrichment.PeachtreeGeneralCcn);
        Assert.Equal("DSH110001", peachtree.Program340B!.Entity340BId);
        Assert.True(peachtree.Program340B.IsActive);
        Assert.Null(peachtree.Program340B.TerminatedDate);
        Assert.Equal(new LocalDate(2003, 7, 1), peachtree.Program340B.ParticipatingSince);

        var houston = await Service().Get(MockEnrichment.HoustonRehabCcn);
        Assert.False(houston.Program340B!.IsActive);
        Assert.Equal(new LocalDate(2022, 6, 30), houston.Program340B.TerminatedDate);

        // no entity lists the CCN: null, which is not a statement that the facility is outside the program
        Assert.Null((await Service().Get(MockEnrichment.DecaturLtacCcn)).Program340B);
    }

    // ---- enrollment and owners (plan X6.2) ----

    [Fact]
    public async Task Find_ShowsTheEnrollmentWithOwnersOrderedByOwnershipFirst()
    {
        var enrollment = (await Service().Get(MockEnrichment.PeachtreeGeneralCcn)).Enrollment!;

        Assert.Equal("O20200101000001", enrollment.EnrollmentId);
        Assert.Equal(MockNpis.GeneralHospital, enrollment.Npi);
        Assert.True(enrollment.HasProviderProfile);
        Assert.Equal("PEACHTREE GENERAL HOSPITAL LLC", enrollment.OrganizationName);
        Assert.Equal("PEACHTREE GENERAL HOSPITAL", enrollment.DoingBusinessAs);
        Assert.Equal("LLC", enrollment.OrganizationStructure);
        // ownership interests by percentage, then the other roles by code; a nameless owner is still listed
        Assert.Equal(
            ["FIXTURE HEALTH HOLDINGS LLC", "FIXTURE CAPITAL PARTNERS LP", "JANE Q DOE", null],
            enrollment.Owners.Select(x => x.OwnerName).ToList());
        var holding = enrollment.Owners[0];
        Assert.Equal(60m, holding.OwnershipPercent);
        Assert.Equal(OwnerTypeConstants.Organization, holding.OwnerType);
        Assert.True(holding.IsHoldingCompany);
        Assert.False(holding.IsPrivateEquity);
        Assert.Equal(new NodaTime.LocalDate(2015, 6, 1), holding.AssociationDate);
        Assert.True(enrollment.Owners[1].IsPrivateEquity);
        var person = enrollment.Owners[2];
        Assert.Equal(OwnerTypeConstants.Individual, person.OwnerType);
        Assert.Equal("CHAIR OF THE BOARD", person.OwnerTitle);
        Assert.Null(person.OwnershipPercent);
        Assert.Null(person.IsHoldingCompany);
    }

    [Fact]
    public async Task Find_CountsTheOtherEnrollmentsOfEachOwner()
    {
        var owners = (await Service().Get(MockEnrichment.PeachtreeGeneralCcn)).Enrollment!.Owners;

        Assert.Equal(1, owners.Single(x => x.OwnerPacId == MockEnrichment.SharedOwnerPacId).OtherEnrollmentCount);
        Assert.Equal(0, owners.Single(x => x.OwnerPacId == MockEnrichment.PrivateEquityOwnerPacId).OtherEnrollmentCount);
    }

    [Fact]
    public async Task Find_AnEnrollmentWhoseNpiIsNotLoaded_HasNoProfile_AndAFacilityWithoutEnrollmentHasNone()
    {
        var decatur = (await Service().Get(MockEnrichment.DecaturLtacCcn)).Enrollment!;
        Assert.False(decatur.HasProviderProfile);
        Assert.Equal(MockEnrichment.DecaturEnrollmentNpi, decatur.Npi);
        Assert.Equal(1, Assert.Single(decatur.Owners).OtherEnrollmentCount);

        Assert.Null((await Service().Get(MockEnrichment.HoustonRehabCcn)).Enrollment);
    }

    [Theory]
    [InlineData("0100000001")]
    [InlineData("100000001")]
    public async Task Get_OwnerPacId_ListsTheFacilitiesSharingTheOwner(string pac)
    {
        var page = await Service().Get(new FacilityListQueryModel { OwnerPacId = pac });

        Assert.Equal([MockEnrichment.PeachtreeGeneralCcn, MockEnrichment.DecaturLtacCcn], page.Items.Select(x => x.Ccn).Order(StringComparer.Ordinal).ToList());
    }

    [Fact]
    public async Task Get_OwnerPacId_OfOneEnrollmentOrNoneOrCombinedWithAnotherFilter()
    {
        Assert.Equal(MockEnrichment.PeachtreeGeneralCcn, Assert.Single((await Service().Get(new FacilityListQueryModel { OwnerPacId = MockEnrichment.PrivateEquityOwnerPacId })).Items).Ccn);
        Assert.Empty((await Service().Get(new FacilityListQueryModel { OwnerPacId = "0999999999" })).Items);
        Assert.Equal(MockEnrichment.DecaturLtacCcn, Assert.Single((await Service().Get(new FacilityListQueryModel { OwnerPacId = MockEnrichment.SharedOwnerPacId, FacilityTypeFilter = [FacilityTypeConstants.LongTermCare] })).Items).Ccn);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("12345678901")]
    [InlineData("12 34")]
    public async Task Get_BadOwnerPacId_Throws422(string pac)
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(new FacilityListQueryModel { OwnerPacId = pac }));
    }
}
