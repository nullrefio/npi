namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>
/// The provider search, one test per dimension and the combinations. Runs on the in-memory provider, so the
/// case-insensitive matching is the in-memory path; the ILIKE / trigram path is checked against PostgreSQL in step 11.
/// </summary>
public class ProviderSearchTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private async Task<List<string>> Search(ProviderListQueryModel query)
    {
        var page = await ProviderService().Get(query);
        return page.Items.Select(x => x.Npi).OrderBy(x => x).ToList();
    }

    private static List<string> Expect(params string[] npis) => npis.OrderBy(x => x).ToList();

    // ---- free text ----

    [Fact]
    public async Task Get_SearchWord_MatchesTheStartOfTheNames()
    {
        var found = await Search(new() { Search = "smith" });

        Assert.Equal(Expect(MockNpis.SmithJane, MockNpis.SmithJohn, MockNpis.SmithRobertDallas, MockNpis.SmithersAlan), found);
        Assert.DoesNotContain(MockNpis.OConnorSmithPatrick, found);
    }

    [Fact]
    public async Task Get_SearchIsCaseInsensitive_SameResultAsUpperCase()
    {
        var lower = await Search(new() { Search = "smith" });
        var upper = await Search(new() { Search = "SMITH" });

        Assert.Equal(lower, upper);
    }

    [Fact]
    public async Task Get_SearchTwoWords_BothMustMatch()
    {
        var found = await Search(new() { Search = "smith jane" });

        Assert.Equal(Expect(MockNpis.SmithJane), found);
    }

    [Fact]
    public async Task Get_SearchWithCommaOrder_LastCommaFirstWorks()
    {
        var found = await Search(new() { Search = "Smith, Jane" });

        Assert.Equal(Expect(MockNpis.SmithJane), found);
    }

    [Fact]
    public async Task Get_SearchMatchesOrganizationName_ReturnsTheOrganization()
    {
        var found = await Search(new() { Search = "acme" });

        Assert.Equal(Expect(MockNpis.AcmePrimaryCare), found);
    }

    [Fact]
    public async Task Get_SearchWithPercentSign_IsTakenLiterally()
    {
        var found = await Search(new() { Search = "%" });

        Assert.Empty(found);
    }

    [Fact]
    public async Task Get_SearchTenDigits_IsAnExactNpiLookup()
    {
        var found = await Search(new() { Search = MockNpis.PatelAnilMd });

        Assert.Equal(Expect(MockNpis.PatelAnilMd), found);
    }

    [Fact]
    public async Task Get_SearchTenDigitsThatDoNotExist_ReturnsNothing()
    {
        var found = await Search(new() { Search = "1234567893" });

        Assert.Empty(found);
    }

    // ---- one test per dimension ----

    [Fact]
    public async Task Get_NpiFilter_ReturnsOnlyThoseNpis()
    {
        var found = await Search(new() { NpiFilter = [MockNpis.SmithJane, MockNpis.LeeSam, "1234567893"] });

        Assert.Equal(Expect(MockNpis.SmithJane, MockNpis.LeeSam), found);
    }

    [Fact]
    public async Task Get_LastName_IsAPrefixMatch()
    {
        var found = await Search(new() { LastName = "smith" });

        Assert.Equal(Expect(MockNpis.SmithJane, MockNpis.SmithJohn, MockNpis.SmithRobertDallas, MockNpis.SmithersAlan), found);
    }

    [Fact]
    public async Task Get_FirstName_RefinesALastNameSearchAsAPrefixMatch()
    {
        var found = await Search(new() { LastName = "jones", FirstName = "mar" });

        Assert.Equal(Expect(MockNpis.JonesMaria), found);
    }

    [Fact]
    public async Task Get_FirstNameWithoutLastName_Throws422()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Get(new ProviderListQueryModel { FirstName = "mar" }));
    }

    [Fact]
    public async Task Get_OrganizationName_IsAPrefixMatch()
    {
        var found = await Search(new() { OrganizationName = "main" });

        Assert.Equal(Expect(MockNpis.MainStreetPharmacy), found);
    }

    [Fact]
    public async Task Get_EntityTypeOrganization_ReturnsOnlyOrganizations()
    {
        var found = await Search(new() { EntityTypeFilter = [NpiEntityTypeConstants.Organization] });

        Assert.Equal(Expect(MockNpis.AcmePrimaryCare, MockNpis.GeneralHospital, MockNpis.MainStreetPharmacy), found);
    }

    [Fact]
    public async Task Get_CredentialFilter_MatchesAcrossPunctuation()
    {
        var found = await Search(new() { CredentialFilter = ["md"], StateFilter = ["GA", "TX"] });

        Assert.Contains(MockNpis.PatelAnilMd, found);
        Assert.Contains(MockNpis.NguyenLinhMdDots, found);
        Assert.DoesNotContain(MockNpis.SmithJohn, found);
    }

    [Fact]
    public async Task Get_CredentialWrittenWithDots_FindsTheDoctorOfOsteopathy()
    {
        var found = await Search(new() { CredentialFilter = ["D.O."] });

        Assert.Equal(Expect(MockNpis.SmithJohn), found);
    }

    [Fact]
    public async Task Get_SexFilterX_ReturnsTheNotSpecifiedProvider()
    {
        var found = await Search(new() { SexFilter = [ProviderSexConstants.NotSpecified] });

        Assert.Equal(Expect(MockNpis.TaylorAlex), found);
    }

    [Fact]
    public async Task Get_SexFilterTwoValues_AreOred()
    {
        var found = await Search(new() { SexFilter = [ProviderSexConstants.NotSpecified, ProviderSexConstants.Unknown], EntityTypeFilter = [NpiEntityTypeConstants.Individual] });

        Assert.Equal(Expect(MockNpis.TaylorAlex, MockNpis.LeeSam), found);
    }

    [Fact]
    public async Task Get_StateFilter_UsesThePracticeStateAndIsCaseInsensitive()
    {
        var found = await Search(new() { StateFilter = ["ga"] });

        Assert.Equal(Expect(MockNpis.SmithJane, MockNpis.SmithJohn, MockNpis.GeneralHospital, MockNpis.PatelAnilMd, MockNpis.WrightEveNoTaxonomy, MockNpis.SmithersAlan), found);
    }

    [Fact]
    public async Task Get_StateFilterTwoStates_AreOred()
    {
        var found = await Search(new() { StateFilter = ["WA", "OR"], IncludeSecondaryLocations = false });

        Assert.Equal(Expect(MockNpis.TaylorAlex, MockNpis.LeeSam, MockNpis.BakerDanaReactivated), found);
    }

    [Fact]
    public async Task Get_City_MatchesExactlyIgnoringCase()
    {
        var found = await Search(new() { City = "houston" });

        Assert.Equal(Expect(MockNpis.NguyenLinhMdDots, MockNpis.KimGraceCardio, MockNpis.KimDanielPeds, MockNpis.OkaforChidiRecent), found);
    }

    [Theory]
    [InlineData("30342")]
    [InlineData("30342-1234")]
    [InlineData("303421234")]
    public async Task Get_PostalCode_MatchesOnTheFirstFiveDigits(string zip)
    {
        var found = await Search(new() { PostalCode = zip });

        Assert.Equal(Expect(MockNpis.SmithJane, MockNpis.PatelAnilMd), found);
    }

    [Fact]
    public async Task Get_ForeignProvider_IsFoundByItsProvince()
    {
        var found = await Search(new() { StateFilter = ["ON"] });

        Assert.Equal(Expect(MockNpis.MullerHansForeign), found);
    }

    [Theory]
    [InlineData("4045550101")]
    [InlineData("(404) 555-0101")]
    [InlineData("404-555-0101")]
    public async Task Get_Phone_IgnoresFormatting(string phone)
    {
        var found = await Search(new() { Phone = phone });

        Assert.Equal(Expect(MockNpis.SmithJane), found);
    }

    [Fact]
    public async Task Get_PhoneOfAuthorizedOfficial_FindsTheOrganization()
    {
        var found = await Search(new() { Phone = "512-555-0199" });

        Assert.Equal(Expect(MockNpis.AcmePrimaryCare), found);
    }

    [Fact]
    public async Task Get_TaxonomyFilter_MatchesAnySlot()
    {
        var found = await Search(new() { TaxonomyFilter = ["207Q00000X"], StateFilter = ["FL"] });

        Assert.Equal(Expect(MockNpis.GarciaLuisThreeTaxonomies), found);
    }

    [Fact]
    public async Task Get_TaxonomyFilterPrimaryOnly_SkipsNonPrimarySlots()
    {
        var anySlot = await Search(new() { TaxonomyFilter = ["207Q00000X"], StateFilter = ["FL"], PrimaryTaxonomyOnly = false });
        var primaryOnly = await Search(new() { TaxonomyFilter = ["207Q00000X"], StateFilter = ["FL"], PrimaryTaxonomyOnly = true });

        Assert.Contains(MockNpis.GarciaLuisThreeTaxonomies, anySlot);
        Assert.Empty(primaryOnly);
    }

    [Fact]
    public async Task Get_TaxonomyFilterPrimaryOnly_FindsTheProviderWhosePrimaryIsSlotTwo()
    {
        var found = await Search(new() { TaxonomyFilter = ["208000000X"], PrimaryTaxonomyOnly = true });

        Assert.Equal(Expect(MockNpis.GarciaLuisThreeTaxonomies, MockNpis.KimDanielPeds), found);
    }

    [Fact]
    public async Task Get_TaxonomyFilterTwoCodes_AreOred()
    {
        var found = await Search(new() { TaxonomyFilter = ["207RC0000X", "2084N0400X"] });

        Assert.Equal(Expect(MockNpis.SmithJohn, MockNpis.KimGraceCardio, MockNpis.RossiMarcoNeurology), found);
    }

    [Fact]
    public async Task Get_SpecialtyText_ResolvesToTaxonomyCodes()
    {
        var found = await Search(new() { Specialty = "cardio" });

        Assert.Equal(Expect(MockNpis.SmithJohn, MockNpis.KimGraceCardio), found);
    }

    [Fact]
    public async Task Get_SpecialtyTextWithTwoWords_BothMustMatch()
    {
        var found = await Search(new() { Specialty = "family medicine", PrimaryTaxonomyOnly = true });

        Assert.Contains(MockNpis.SmithJane, found);
        Assert.DoesNotContain(MockNpis.JonesMaria, found);
    }

    [Fact]
    public async Task Get_SpecialtyThatMatchesNothing_ReturnsNothing()
    {
        var found = await Search(new() { Specialty = "astro-mechanics" });

        Assert.Empty(found);
    }

    [Fact]
    public async Task Get_LicenseState_MatchesAnyTaxonomySlot()
    {
        var found = await Search(new() { LicenseStateCode = "ga" });

        Assert.Equal(Expect(MockNpis.SmithJane, MockNpis.SmithJohn, MockNpis.PatelAnilMd, MockNpis.SmithersAlan, MockNpis.RossiMarcoNeurology), found);
    }

    [Fact]
    public async Task Get_LicenseStateAndNumber_MatchesThatLicense()
    {
        var found = await Search(new() { LicenseStateCode = "GA", LicenseNumber = "99001" });

        Assert.Equal(Expect(MockNpis.RossiMarcoNeurology), found);
    }

    [Fact]
    public async Task Get_LicenseNumberOnWrongState_ReturnsNothing()
    {
        var found = await Search(new() { LicenseStateCode = "TX", LicenseNumber = "99001" });

        Assert.Empty(found);
    }

    [Fact]
    public async Task Get_AuthorizedOfficialLastName_FindsTheOrganization()
    {
        var found = await Search(new() { AuthorizedOfficialLastName = "jon" });

        Assert.Equal(Expect(MockNpis.AcmePrimaryCare), found);
    }

    // ---- status ----

    [Fact]
    public async Task Get_StatusNotGiven_DefaultsToActiveOnly()
    {
        var found = await Search(new() { StateFilter = ["AZ", "OR"] });

        Assert.Equal(Expect(MockNpis.BakerDanaReactivated), found);
    }

    [Fact]
    public async Task Get_StatusDeactivated_ReturnsTheDeactivatedProvider()
    {
        var found = await Search(new() { StateFilter = ["AZ", "OR"], Status = ProviderStatusFilterConstants.Deactivated });

        Assert.Equal(Expect(MockNpis.AdamsCarlDeactivated), found);
    }

    [Fact]
    public async Task Get_StatusDeactivatedByNpi_ReturnsTheNpiOnlyRow()
    {
        var found = await Search(new() { NpiFilter = [MockNpis.DeactivatedNpiOnly], Status = ProviderStatusFilterConstants.Deactivated });

        Assert.Equal(Expect(MockNpis.DeactivatedNpiOnly), found);
    }

    [Fact]
    public async Task Get_StatusAll_ReturnsActiveAndDeactivated()
    {
        var found = await Search(new() { StateFilter = ["AZ", "OR"], Status = ProviderStatusFilterConstants.All });

        Assert.Equal(Expect(MockNpis.AdamsCarlDeactivated, MockNpis.BakerDanaReactivated), found);
    }

    [Fact]
    public async Task Get_ActiveStatusByNpi_HidesTheDeactivatedProvider()
    {
        var found = await Search(new() { Search = MockNpis.AdamsCarlDeactivated });

        Assert.Empty(found);
    }

    // ---- dates ----

    [Fact]
    public async Task Get_EnumerationDateFrom_ReturnsOnlyTheRecentlyEnumerated()
    {
        var found = await Search(new() { EnumerationDateFrom = new LocalDate(2024, 3, 15) });

        Assert.Equal(Expect(MockNpis.OkaforChidiRecent), found);
    }

    [Fact]
    public async Task Get_EnumerationDateTo_IncludesTheBoundaryDay()
    {
        var found = await Search(new() { EnumerationDateFrom = new LocalDate(2024, 3, 15), EnumerationDateTo = new LocalDate(2024, 3, 15) });

        Assert.Equal(Expect(MockNpis.OkaforChidiRecent), found);
    }

    [Fact]
    public async Task Get_LastUpdateDateRange_IncludesTheBoundaryDayAndExcludesOthers()
    {
        var found = await Search(new() { LastUpdateDateFrom = new LocalDate(2026, 4, 1), LastUpdateDateTo = new LocalDate(2026, 4, 1) });

        Assert.Equal(Expect(MockNpis.OkaforChidiRecent), found);
    }

    [Fact]
    public async Task Get_LastUpdateDateToBeforeTheUpdate_ExcludesIt()
    {
        var found = await Search(new() { LastUpdateDateTo = new LocalDate(2026, 3, 31), PageSize = 100 });

        Assert.DoesNotContain(MockNpis.OkaforChidiRecent, found);
        Assert.Equal(22, found.Count);
    }

    // ---- names and addresses ----

    [Fact]
    public async Task Get_FormerLastNameWithoutTheFlag_DoesNotMatch()
    {
        var found = await Search(new() { LastName = "willis" });

        Assert.Empty(found);
    }

    [Fact]
    public async Task Get_FormerLastNameWithIncludeOtherNames_Matches()
    {
        var found = await Search(new() { LastName = "willis", IncludeOtherNames = true });

        Assert.Equal(Expect(MockNpis.WilliamsBrownAnn), found);
    }

    [Fact]
    public async Task Get_SearchFormerNameWithIncludeOtherNames_Matches()
    {
        var withFlag = await Search(new() { Search = "willis", IncludeOtherNames = true });
        var without = await Search(new() { Search = "willis" });

        Assert.Equal(Expect(MockNpis.WilliamsBrownAnn), withFlag);
        Assert.Empty(without);
    }

    [Fact]
    public async Task Get_CityOnMailingAddress_NeedsAddressTypeMailing()
    {
        var practice = await Search(new() { City = "Marietta" });
        var mailing = await Search(new() { City = "Marietta", AddressType = ProviderSearchAddressConstants.Mailing });

        Assert.Empty(practice);
        Assert.Equal(Expect(MockNpis.GeneralHospital), mailing);
    }

    [Fact]
    public async Task Get_CityOnEitherAddress_AddressTypeAnyMatchesBoth()
    {
        var boulder = await Search(new() { City = "Boulder", AddressType = ProviderSearchAddressConstants.Any });
        var denver = await Search(new() { City = "Denver", AddressType = ProviderSearchAddressConstants.Any });

        Assert.Equal(Expect(MockNpis.DavisPriyaTwoAddresses), boulder);
        Assert.Equal(Expect(MockNpis.DavisPriyaTwoAddresses), denver);
    }

    [Fact]
    public async Task Get_MailingPostalCode_MatchesOnlyForMailingOrAny()
    {
        var practice = await Search(new() { PostalCode = "80301" });
        var mailing = await Search(new() { PostalCode = "80301", AddressType = ProviderSearchAddressConstants.Mailing });

        Assert.Empty(practice);
        Assert.Equal(Expect(MockNpis.DavisPriyaTwoAddresses), mailing);
    }

    [Fact]
    public async Task Get_MailingState_MatchesWhenAddressTypeMailing()
    {
        var found = await Search(new() { StateFilter = ["GA"], AddressType = ProviderSearchAddressConstants.Mailing });

        Assert.Equal(Expect(MockNpis.GeneralHospital), found);
    }

    // ---- combinations ----

    [Fact]
    public async Task Get_NameStateAndTaxonomy_AreAnded()
    {
        var found = await Search(new() { Search = "smith", StateFilter = ["GA"], TaxonomyFilter = ["207RC0000X"] });

        Assert.Equal(Expect(MockNpis.SmithJohn), found);
    }

    [Fact]
    public async Task Get_NameAndState_NarrowsTheNameMatches()
    {
        var found = await Search(new() { Search = "smith", StateFilter = ["GA"] });

        Assert.Equal(Expect(MockNpis.SmithJane, MockNpis.SmithJohn, MockNpis.SmithersAlan), found);
    }

    [Fact]
    public async Task Get_CredentialAndCity_AreAnded()
    {
        var found = await Search(new() { CredentialFilter = ["MD"], City = "Houston" });

        Assert.Equal(Expect(MockNpis.NguyenLinhMdDots, MockNpis.KimGraceCardio, MockNpis.KimDanielPeds, MockNpis.OkaforChidiRecent), found);
    }

    [Fact]
    public async Task Get_LicenseStateAndNumberWithSpecialty_AreAnded()
    {
        var found = await Search(new() { LicenseStateCode = "GA", LicenseNumber = "99001", Specialty = "neurology" });

        Assert.Equal(Expect(MockNpis.RossiMarcoNeurology), found);
    }

    [Fact]
    public async Task Get_SpecialtyCityAndSex_AreAnded()
    {
        var found = await Search(new() { Specialty = "cardio", City = "Houston", SexFilter = [ProviderSexConstants.Female] });

        Assert.Equal(Expect(MockNpis.KimGraceCardio), found);
    }

    // ---- validation (422) ----

    // ---- no criterion: everyone ----

    private int CountProviders(Func<IQueryable<DbEntity.Provider>, IQueryable<DbEntity.Provider>> where)
        => where(context.Provider.AsNoTracking()).Count();

    [Fact]
    public async Task Get_NoCriterion_ListsActiveProvidersWithAnExactTotal()
    {
        var page = await ProviderService().Get(new ProviderListQueryModel());

        var active = CountProviders(q => q.Where(x => x.DeactivationDate == null || x.ReactivationDate > x.DeactivationDate));
        Assert.True(active > ProviderListQueryModel.DefaultPageSize - 5);
        Assert.Equal(active, page.TotalItems);
        Assert.Equal(Math.Min(active, ProviderListQueryModel.DefaultPageSize), page.Items.Count);
        Assert.All(page.Items, x => Assert.True(x.IsActive));
    }

    [Fact]
    public async Task Get_NoCriterion_IsSortedByLastNameByDefault()
    {
        var page = await ProviderService().Get(new ProviderListQueryModel { PageSize = 100 });

        var expected = context.Provider.AsNoTracking()
            .Where(x => x.DeactivationDate == null || x.ReactivationDate > x.DeactivationDate)
            .Select(x => x.LastName)
            .ToList()
            .OrderBy(x => x)
            .ToList();
        Assert.Equal(expected, page.Items.Select(x => x.LastName).ToList());
    }

    [Theory]
    [InlineData(ProviderStatusFilterConstants.All)]
    [InlineData(ProviderStatusFilterConstants.Deactivated)]
    public async Task Get_OnlyStatusAndPaging_ListsThatStatusWithAnExactTotal(ProviderStatusFilterConstants status)
    {
        var page = await ProviderService().Get(new ProviderListQueryModel { Status = status, PageSize = 100 });

        var expected = status == ProviderStatusFilterConstants.All
            ? CountProviders(q => q)
            : CountProviders(q => q.Where(x => x.DeactivationDate != null && (x.ReactivationDate == null || x.ReactivationDate <= x.DeactivationDate)));
        Assert.True(expected > 0);
        Assert.Equal(expected, page.TotalItems);
        Assert.Equal(expected, page.Items.Count);
    }

    [Fact]
    public async Task Get_NoCriterion_SecondPageContinuesAfterTheFirst()
    {
        var first = await ProviderService().Get(new ProviderListQueryModel { PageSize = 10 });
        var second = await ProviderService().Get(new ProviderListQueryModel { PageSize = 10, PageNumber = 2 });

        Assert.Empty(first.Items.Select(x => x.Npi).Intersect(second.Items.Select(x => x.Npi)));
        Assert.Equal(first.TotalItems, second.TotalItems);
    }

    [Fact]
    public async Task Get_PastTheResultWindow_Throws422()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Get(new ProviderListQueryModel { Search = "a", PageNumber = 101, PageSize = 100 }));
    }

    [Fact]
    public async Task Get_AtTheEdgeOfTheResultWindow_IsAllowed()
    {
        var page = await ProviderService().Get(new ProviderListQueryModel { Search = "a", PageNumber = 100, PageSize = 100 });

        Assert.Empty(page.Items);
    }

    [Fact]
    public async Task Get_PageSizeAboveTheMaximum_Throws422()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Get(new ProviderListQueryModel { Search = "smith", PageSize = ProviderListQueryModel.MaxPageSize + 1 }));
    }

    [Fact]
    public async Task Get_PageSizeAndNumberBelowOne_AreRaisedToOneByTheModel()
    {
        var page = await ProviderService().Get(new ProviderListQueryModel { Search = "smith", PageSize = 0, PageNumber = 0 });

        Assert.Equal(1, page.PageNumber);
        Assert.Equal(1, page.PageSize);
        Assert.Single(page.Items);
        Assert.Equal(4, page.TotalItems);
    }

    [Fact]
    public async Task Get_SearchTooLong_Throws422()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Get(new ProviderListQueryModel { Search = new string('a', ModelMaxLengthValues.SearchText + 1) }));
    }

    [Theory]
    [InlineData("NpiFilter", "123")]
    [InlineData("StateFilter", "Georgia")]
    [InlineData("TaxonomyFilter", "207Q")]
    [InlineData("CredentialFilter", "...")]
    public async Task Get_BadListEntry_Throws422(string field, string value)
    {
        var query = new ProviderListQueryModel { Search = "smith" };
        typeof(ProviderListQueryModel).GetProperty(field)!.SetValue(query, new List<string> { value });

        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Get(query));
    }

    [Theory]
    [InlineData("1234")]
    [InlineData("abcde")]
    [InlineData("123456")]
    public async Task Get_BadPostalCode_Throws422(string zip)
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Get(new ProviderListQueryModel { PostalCode = zip }));
    }

    [Fact]
    public async Task Get_ShortPhone_Throws422()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Get(new ProviderListQueryModel { Phone = "555" }));
    }

    [Fact]
    public async Task Get_LicenseNumberWithoutState_Throws422()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Get(new ProviderListQueryModel { LicenseNumber = "12345" }));
    }

    [Fact]
    public async Task Get_DateRangeBackwards_Throws422()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Get(new ProviderListQueryModel { EnumerationDateFrom = new LocalDate(2024, 2, 1), EnumerationDateTo = new LocalDate(2024, 1, 1) }));
        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Get(new ProviderListQueryModel { LastUpdateDateFrom = new LocalDate(2024, 2, 1), LastUpdateDateTo = new LocalDate(2024, 1, 1) }));
    }

    [Fact]
    public async Task Get_TooManyFilterEntries_Throws422()
    {
        var states = Enumerable.Repeat("GA", ProviderListQueryModel.MaxFilterItems + 1).ToList();

        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Get(new ProviderListQueryModel { StateFilter = states }));
    }

    // ---- list model, paging and sorting ----

    [Fact]
    public async Task Get_ListItem_CarriesTheDisplayNameAndSpecialtyName()
    {
        var page = await ProviderService().Get(new ProviderListQueryModel { Search = MockNpis.SmithJane });

        var item = Assert.Single(page.Items);
        Assert.Equal("SMITH, JANE A", item.DisplayName);
        Assert.Equal("207Q00000X", item.PrimaryTaxonomyCode);
        Assert.Equal("Allopathic & Osteopathic Physicians - Family Medicine", item.PrimaryTaxonomy);
        Assert.True(item.IsActive);
        Assert.Equal(ProviderSexConstants.Female, item.Sex);
    }

    [Fact]
    public async Task Get_Organization_UsesTheOrganizationNameAsDisplayName()
    {
        var page = await ProviderService().Get(new ProviderListQueryModel { Search = MockNpis.GeneralHospital });

        Assert.Equal("GENERAL HOSPITAL OF ATLANTA", Assert.Single(page.Items).DisplayName);
    }

    [Fact]
    public async Task Get_PageMetadata_TotalPagesAndLastPage()
    {
        var first = await ProviderService().Get(new ProviderListQueryModel { EntityTypeFilter = [NpiEntityTypeConstants.Individual], PageSize = 8, PageNumber = 1 });
        var last = await ProviderService().Get(new ProviderListQueryModel { EntityTypeFilter = [NpiEntityTypeConstants.Individual], PageSize = 8, PageNumber = 3 });

        Assert.Equal(20, first.TotalItems);
        Assert.Equal(3, first.TotalPages);
        Assert.Equal(8, first.Items.Count);
        Assert.False(first.IsLastPage);
        Assert.Equal(4, last.Items.Count);
        Assert.True(last.IsLastPage);
    }

    [Fact]
    public async Task Get_PageSizeNotGiven_Defaults25()
    {
        var page = await ProviderService().Get(new ProviderListQueryModel { Search = "a" });

        Assert.Equal(ProviderListQueryModel.DefaultPageSize, page.PageSize);
    }

    [Fact]
    public async Task Get_DefaultOrder_IsLastNameThenNpi()
    {
        var page = await ProviderService().Get(new ProviderListQueryModel { Search = "smith" });

        Assert.Equal(["SMITH", "SMITH", "SMITH", "SMITHERS"], page.Items.Select(x => x.LastName).ToList());
        var smiths = page.Items.Where(x => x.LastName == "SMITH").Select(x => x.Npi).ToList();
        Assert.Equal(smiths.OrderBy(x => x).ToList(), smiths);
    }

    [Fact]
    public async Task Get_OrderByLastNameDescending_ReversesTheOrder()
    {
        var page = await ProviderService().Get(new ProviderListQueryModel { Search = "smith", Order = "LastName,Desc" });

        Assert.Equal("SMITHERS", page.Items.First().LastName);
        Assert.Equal("SMITH", page.Items.Last().LastName);
    }

    [Fact]
    public async Task Get_SecondPage_ContinuesWhereTheFirstStopped()
    {
        var one = await ProviderService().Get(new ProviderListQueryModel { Search = "smith", PageSize = 2, PageNumber = 1 });
        var two = await ProviderService().Get(new ProviderListQueryModel { Search = "smith", PageSize = 2, PageNumber = 2 });

        Assert.Empty(one.Items.Select(x => x.Npi).Intersect(two.Items.Select(x => x.Npi)));
        Assert.Equal(4, two.TotalItems);
    }

    [Fact]
    public async Task Get_EverySortableField_SortsAscendingAndDescending()
    {
        var sortable = SortableFields.Of<ProviderListModel>();
        Assert.NotEmpty(sortable);

        foreach (var field in sortable)
        {
            var asc = await ProviderService().Get(new ProviderListQueryModel { Search = "a", PageSize = 100, Order = $"{field},Asc" });
            var desc = await ProviderService().Get(new ProviderListQueryModel { Search = "a", PageSize = 100, Order = $"{field},Desc" });

            Assert.Equal(asc.Items.Select(x => x.Npi).Order().ToList(), desc.Items.Select(x => x.Npi).Order().ToList());
            SortableFields.AssertOrdered(asc.Items, field, ascending: true);
            SortableFields.AssertOrdered(desc.Items, field, ascending: false);
            Assert.Contains(asc.SortableFields, x => string.Equals(x, field, StringComparison.OrdinalIgnoreCase));
        }
    }
}
