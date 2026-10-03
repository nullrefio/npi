using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The CMS clinician enrichment (E2.3): the detail sections and the filters, each alone and combined with the existing ones.</summary>
public class ProviderEnrichmentTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private async Task<List<string>> Search(ProviderListQueryModel query)
        => (await ProviderService().Get(query)).Items.Select(x => x.Npi).OrderBy(x => x).ToList();

    private static List<string> Npis(params string[] npis) => npis.OrderBy(x => x).ToList();

    // ---- detail ----

    [Fact]
    public async Task Find_ClinicianWithEverything_HasTrainingGroupsAndFacilities()
    {
        var model = await ProviderService().Get(MockNpis.SmithJane);

        var training = Assert.IsType<ProviderTrainingModel>(model.Training);
        Assert.Equal(MockEnrichment.EmorySchool, training.MedicalSchool);
        Assert.Equal(2005, training.GraduationYear);
        Assert.Equal(dateService.CurrentDate.Year - 2005, training.YearsSinceGraduation);
        Assert.Equal("FAMILY PRACTICE", training.CmsPrimarySpecialty);
        Assert.Equal("GERIATRIC MEDICINE; SPORTS MEDICINE", training.CmsSecondarySpecialties);
        Assert.True(model.OffersTelehealth);
        Assert.Equal(MedicareAssignmentConstants.Yes, model.AcceptsMedicareAssignment);

        Assert.Equal(["DECATUR CLINIC", "PEACHTREE FAMILY CARE"], model.Groups.Select(x => x.GroupName).ToList());
        var peachtree = Assert.Single(model.Groups, x => x.GroupPacId == MockEnrichment.PeachtreeGroupPacId);
        Assert.Equal(12, peachtree.GroupMemberCount);
        Assert.Equal(MedicareAssignmentConstants.Yes, peachtree.AcceptsMedicareAssignment);
        Assert.Equal(MedicareAssignmentConstants.Maybe, Assert.Single(model.Groups, x => x.GroupPacId == MockEnrichment.DecaturGroupPacId).AcceptsMedicareAssignment);

        Assert.Equal([MockEnrichment.PeachtreeGeneralCcn, MockEnrichment.DecaturLtacCcn], model.Facilities.Select(x => x.FacilityCcn).ToList());
        var hospital = model.Facilities[0];
        Assert.Equal("PEACHTREE GENERAL HOSPITAL", hospital.FacilityName);
        Assert.Equal("GA", hospital.State);
        Assert.Equal(FacilityTypeConstants.LongTermCare, model.Facilities[1].FacilityType);
        Assert.Equal(MockEnrichment.PeachtreeGeneralCcn, model.Facilities[1].ParentCcn);
    }

    [Fact]
    public async Task Find_ProfileWithoutSchool_KeepsTheYearAndLeavesTheSchoolNull()
    {
        var model = await ProviderService().Get(MockNpis.JonesMaria);

        Assert.Null(model.Training!.MedicalSchool);
        Assert.Equal(2015, model.Training.GraduationYear);
        Assert.Empty(model.Groups);
        Assert.Empty(model.Facilities);
        Assert.Equal(MedicareAssignmentConstants.Unknown, model.AcceptsMedicareAssignment);
    }

    [Fact]
    public async Task Find_NpiCmsHasNoRecordOf_HasNullTrainingAndEmptyLists()
    {
        var model = await ProviderService().Get(MockNpis.LeeSam);

        Assert.Null(model.Training);
        Assert.Empty(model.Groups);
        Assert.Empty(model.Facilities);
        Assert.Null(model.OffersTelehealth);
        Assert.Equal(MedicareAssignmentConstants.Unknown, model.AcceptsMedicareAssignment);
    }

    [Fact]
    public async Task Find_FacilityMissingFromTheLookup_KeepsTheCcnWithoutAName()
    {
        var model = await ProviderService().Get(MockNpis.OkaforChidiRecent);

        var unlisted = Assert.Single(model.Facilities, x => x.FacilityCcn == MockEnrichment.UnlistedCcn);
        Assert.Null(unlisted.FacilityName);
        Assert.Null(unlisted.State);
        Assert.Equal("HOUSTON REHABILITATION INSTITUTE", Assert.Single(model.Facilities, x => x.FacilityCcn == MockEnrichment.HoustonRehabCcn).FacilityName);
    }

    [Fact]
    public async Task FindMany_ReturnsEnrichmentForEachProvider()
    {
        var result = await ProviderService().Get(new ProviderBatchQueryModel { NpiFilter = [MockNpis.SmithJane, MockNpis.PatelAnilMd, MockNpis.LeeSam] });

        Assert.Equal(3, result.Items.Count);
        Assert.Equal(2, result.Items.Single(x => x.Npi == MockNpis.SmithJane).Facilities.Count);
        Assert.Equal("HOUSTON REHABILITATION INSTITUTE", result.Items.Single(x => x.Npi == MockNpis.PatelAnilMd).Facilities.Single(x => x.FacilityType == FacilityTypeConstants.InpatientRehab).FacilityName);
        Assert.Null(result.Items.Single(x => x.Npi == MockNpis.LeeSam).Training);
    }

    // ---- filters ----

    [Fact]
    public async Task Search_GraduationYearRange_IsInclusiveAndSkipsUnknownClinicians()
    {
        Assert.Equal(Npis(MockNpis.SmithJane, MockNpis.PatelAnilMd), await Search(new() { GraduationYearFrom = 1998, GraduationYearTo = 2005 }));
        Assert.Equal(Npis(MockNpis.SmithJohn), await Search(new() { GraduationYearTo = 1990 }));
        Assert.Equal(Npis(MockNpis.OkaforChidiRecent), await Search(new() { GraduationYearFrom = 2020 }));
    }

    [Fact]
    public async Task Search_MedicalSchool_ContainsCaseInsensitive()
    {
        Assert.Equal(Npis(MockNpis.SmithJane, MockNpis.PatelAnilMd), await Search(new() { MedicalSchool = "emory" }));
        Assert.Empty(await Search(new() { MedicalSchool = "harvard" }));
    }

    [Fact]
    public async Task Search_FacilityCcn_AnyOfTheListed()
    {
        Assert.Equal(Npis(MockNpis.SmithJane, MockNpis.SmithJohn, MockNpis.PatelAnilMd), await Search(new() { FacilityCcnFilter = [MockEnrichment.PeachtreeGeneralCcn] }));
        Assert.Equal(Npis(MockNpis.PatelAnilMd, MockNpis.OkaforChidiRecent), await Search(new() { FacilityCcnFilter = [MockEnrichment.HoustonRehabCcn.ToLowerInvariant()] }));
        Assert.Equal(Npis(MockNpis.SmithJane, MockNpis.SmithJohn, MockNpis.PatelAnilMd, MockNpis.OkaforChidiRecent), await Search(new() { FacilityCcnFilter = [MockEnrichment.PeachtreeGeneralCcn, MockEnrichment.UnlistedCcn] }));
    }

    [Fact]
    public async Task Search_FacilityCcnTwoAffiliations_ReturnsTheProviderOnce()
    {
        var page = await ProviderService().Get(new ProviderListQueryModel { FacilityCcnFilter = [MockEnrichment.PeachtreeGeneralCcn, MockEnrichment.DecaturLtacCcn] });

        Assert.Equal(1, page.Items.Count(x => x.Npi == MockNpis.SmithJane));
        Assert.Equal(3, page.TotalItems);
    }

    [Fact]
    public async Task Search_GroupPacId_ListsTheGroupsClinicians()
    {
        Assert.Equal(Npis(MockNpis.SmithJane, MockNpis.SmithJohn, MockNpis.PatelAnilMd), await Search(new() { GroupPacId = MockEnrichment.PeachtreeGroupPacId }));
        Assert.Equal(Npis(MockNpis.SmithJane), await Search(new() { GroupPacId = MockEnrichment.DecaturGroupPacId }));
    }

    [Fact]
    public async Task Search_OffersTelehealth_TrueKeepsOnlyListedClinicians_FalseIsNoFilter()
    {
        Assert.Equal(Npis(MockNpis.SmithJane, MockNpis.JonesMaria, MockNpis.OkaforChidiRecent), await Search(new() { OffersTelehealth = true }));

        var all = (await ProviderService().Get(new ProviderListQueryModel())).TotalItems;
        Assert.Equal(all, (await ProviderService().Get(new ProviderListQueryModel { OffersTelehealth = false })).TotalItems);
    }

    [Fact]
    public async Task Search_AcceptsMedicareAssignment_MatchesYesAndMaybeNeverUnknown()
    {
        Assert.Equal(Npis(MockNpis.SmithJane, MockNpis.SmithJohn, MockNpis.PatelAnilMd), await Search(new() { AcceptsMedicareAssignment = true }));
    }

    [Fact]
    public async Task Search_EnrichmentFilters_CombineWithEachOtherAndWithTheExistingOnes()
    {
        Assert.Equal(Npis(MockNpis.SmithJane), await Search(new() { MedicalSchool = "emory", OffersTelehealth = true, StateFilter = ["GA"] }));
        Assert.Equal(Npis(MockNpis.SmithJane), await Search(new() { FacilityCcnFilter = [MockEnrichment.PeachtreeGeneralCcn], GraduationYearFrom = 2000, LastName = "smith" }));
        Assert.Equal(Npis(MockNpis.PatelAnilMd), await Search(new() { GroupPacId = MockEnrichment.PeachtreeGroupPacId, FacilityCcnFilter = [MockEnrichment.HoustonRehabCcn], TaxonomyFilter = ["207R00000X"] }));
        Assert.Empty(await Search(new() { GraduationYearFrom = 2020, MedicalSchool = "emory" }));
        Assert.Empty(await Search(new() { OffersTelehealth = true, Status = ProviderStatusFilterConstants.Deactivated }));
    }

    [Fact]
    public async Task Search_FreeTextWithEnrichmentFilter_StillRequiresEveryWord()
    {
        Assert.Equal(Npis(MockNpis.SmithJane), await Search(new() { Search = "smith jane", FacilityCcnFilter = [MockEnrichment.DecaturLtacCcn] }));
        Assert.Empty(await Search(new() { Search = "smith john", FacilityCcnFilter = [MockEnrichment.DecaturLtacCcn] }));
    }

    // ---- validation ----

    [Theory]
    [InlineData(1899, null)]
    [InlineData(null, 2101)]
    [InlineData(2010, 2000)]
    public async Task Search_BadGraduationYears_Throw422(int? from, int? to)
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Get(new ProviderListQueryModel { GraduationYearFrom = from, GraduationYearTo = to }));
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("ABC12!")]
    public async Task Search_BadCcn_Throws422(string ccn)
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Get(new ProviderListQueryModel { FacilityCcnFilter = [ccn] }));
    }

    [Fact]
    public async Task Search_TooManyCcns_Throws422()
    {
        var ccns = Enumerable.Range(0, ProviderListQueryModel.MaxFilterItems + 1).Select(x => $"{x:000000}").ToList();

        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Get(new ProviderListQueryModel { FacilityCcnFilter = ccns }));
    }

    [Fact]
    public async Task Search_GroupPacIdNotDigits_Throws422()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Get(new ProviderListQueryModel { GroupPacId = "ABC" }));
    }
}
