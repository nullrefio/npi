namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>Find, FindMany and Verify.</summary>
public class ProviderLookupTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    // ---- Find ----

    [Fact]
    public async Task Find_Individual_ReturnsEveryStoredField()
    {
        var model = await ProviderService().Get(MockNpis.SmithJane);

        Assert.Equal(MockNpis.SmithJane, model.Npi);
        Assert.Equal(NpiEntityTypeConstants.Individual, model.EntityType);
        Assert.Equal("SMITH", model.LastName);
        Assert.Equal("JANE", model.FirstName);
        Assert.Equal("A", model.MiddleName);
        Assert.Equal("MD", model.Credential);
        Assert.Equal(ProviderSexConstants.Female, model.Sex);
        Assert.Equal("ATLANTA", model.PracticeCity);
        Assert.Equal("GA", model.PracticeState);
        Assert.Equal("303420001", model.PracticePostalCode);
        Assert.Equal("US", model.PracticeCountryCode);
        Assert.Equal("4045550101", model.PracticePhone);
        Assert.True(model.IsActive);
        Assert.NotNull(model.EnumerationDate);
        Assert.NotNull(model.LastUpdateDate);
    }

    [Fact]
    public async Task Find_NpiWithSpaces_IsTrimmed()
    {
        var model = await ProviderService().Get($" {MockNpis.SmithJane} ");

        Assert.Equal(MockNpis.SmithJane, model.Npi);
    }

    [Fact]
    public async Task Find_UnknownButValidNpi_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(() => ProviderService().Get("1234567893"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("123")]
    [InlineData("abcdefghij")]
    [InlineData("1234567890")]
    public async Task Find_InvalidNpi_Throws422(string npi)
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Get(npi));
    }

    [Fact]
    public async Task Find_ThreeTaxonomies_ReturnsAllWithTheirNamesAndThePrimary()
    {
        var model = await ProviderService().Get(MockNpis.GarciaLuisThreeTaxonomies);

        Assert.Equal([2, 1, 3], model.Taxonomies.Select(x => x.Slot).ToList()); // primary first, then slot order
        var primary = Assert.Single(model.Taxonomies, x => x.IsPrimary);
        Assert.Equal(2, primary.Slot);
        Assert.Equal("208000000X", primary.TaxonomyCode);
        Assert.Equal("208000000X", model.PrimaryTaxonomyCode);
        Assert.Equal("Allopathic & Osteopathic Physicians - Pediatrics", model.PrimaryTaxonomy);
        Assert.Equal("Pediatrics", primary.Classification);
        Assert.Equal("Allopathic & Osteopathic Physicians", primary.Grouping);
    }

    [Fact]
    public async Task Find_TaxonomyWithLicense_ReturnsStateAndNumber()
    {
        var model = await ProviderService().Get(MockNpis.SmithJohn);

        var fl = Assert.Single(model.Taxonomies, x => x.LicenseStateCode == "FL");
        Assert.Equal("33333", fl.LicenseNumber);
        Assert.False(fl.IsPrimary);
        Assert.Equal("Cardiovascular Disease", Assert.Single(model.Taxonomies, x => x.IsPrimary).Specialization);
    }

    [Fact]
    public async Task Find_NoTaxonomySlots_ReturnsEmptyListAndNoPrimary()
    {
        var model = await ProviderService().Get(MockNpis.WrightEveNoTaxonomy);

        Assert.Empty(model.Taxonomies);
        Assert.Null(model.PrimaryTaxonomyCode);
        Assert.Null(model.PrimaryTaxonomy);
    }

    [Fact]
    public async Task Find_Deactivated_IsNotActiveAndHasTheDate()
    {
        var model = await ProviderService().Get(MockNpis.AdamsCarlDeactivated);

        Assert.False(model.IsActive);
        Assert.Equal(new LocalDate(2020, 6, 30), model.DeactivationDate);
        Assert.Null(model.ReactivationDate);
    }

    [Fact]
    public async Task Find_Reactivated_IsActiveAndKeepsBothDates()
    {
        var model = await ProviderService().Get(MockNpis.BakerDanaReactivated);

        Assert.True(model.IsActive);
        Assert.Equal(new LocalDate(2019, 1, 1), model.DeactivationDate);
        Assert.Equal(new LocalDate(2020, 2, 2), model.ReactivationDate);
    }

    [Fact]
    public async Task Find_DeactivatedNpiOnlyRow_HasNoNameAndNoEntityType()
    {
        var model = await ProviderService().Get(MockNpis.DeactivatedNpiOnly);

        Assert.False(model.IsActive);
        Assert.Equal(NpiEntityTypeConstants.Unknown, model.EntityType);
        Assert.Null(model.LastName);
        Assert.Empty(model.Taxonomies);
        Assert.False(string.IsNullOrWhiteSpace(model.DisplayName));
    }

    [Fact]
    public async Task Find_Organization_ReturnsTheAuthorizedOfficial()
    {
        var model = await ProviderService().Get(MockNpis.AcmePrimaryCare);

        Assert.Equal(NpiEntityTypeConstants.Organization, model.EntityType);
        Assert.Equal("ACME PRIMARY CARE LLC", model.OrganizationName);
        Assert.Equal("JONES", model.AuthorizedOfficialLastName);
        Assert.Equal("BOB", model.AuthorizedOfficialFirstName);
        Assert.Equal("MANAGER", model.AuthorizedOfficialTitle);
        Assert.Equal("5125550199", model.AuthorizedOfficialPhone);
    }

    [Fact]
    public async Task Find_MailingAddress_IsReturnedSeparately()
    {
        var model = await ProviderService().Get(MockNpis.GeneralHospital);

        Assert.Equal("ATLANTA", model.PracticeCity);
        Assert.Equal("MARIETTA", model.MailingCity);
        Assert.Equal("GA", model.MailingState);
        Assert.Equal("300600001", model.MailingPostalCode);
    }

    [Fact]
    public async Task Find_FormerName_IsReturnedWithItsType()
    {
        var model = await ProviderService().Get(MockNpis.WilliamsBrownAnn);

        Assert.Equal("WILLIS", model.OtherLastName);
        Assert.Equal(ProviderOtherNameTypeConstants.FormerName, model.OtherNameType);
    }

    [Fact]
    public async Task Find_NameSuffixAndMiddleName_AreReturned()
    {
        var model = await ProviderService().Get(MockNpis.OConnorSmithPatrick);

        Assert.Equal("O'CONNOR-SMITH", model.LastName);
        Assert.Equal("MICHAEL", model.MiddleName);
        Assert.Equal("III", model.NameSuffix);
    }

    [Fact]
    public async Task Find_ForeignProvider_HasTheCountryCode()
    {
        var model = await ProviderService().Get(MockNpis.MullerHansForeign);

        Assert.Equal("CA", model.PracticeCountryCode);
        Assert.Equal("ON", model.PracticeState);
    }

    [Fact]
    public async Task Find_SexNotSpecified_MapsToX()
    {
        var model = await ProviderService().Get(MockNpis.TaylorAlex);

        Assert.Equal(ProviderSexConstants.NotSpecified, model.Sex);
    }

    // ---- FindMany ----

    [Fact]
    public async Task FindMany_SeveralNpis_ReturnsThemOrderedByNpi()
    {
        var result = await ProviderService().Get(new ProviderBatchQueryModel { NpiFilter = [MockNpis.LeeSam, MockNpis.SmithJane, MockNpis.AdamsCarlDeactivated] });

        Assert.Equal(new[] { MockNpis.SmithJane, MockNpis.LeeSam, MockNpis.AdamsCarlDeactivated }.OrderBy(x => x).ToList(), result.Items.Select(x => x.Npi).ToList());
    }

    [Fact]
    public async Task FindMany_IncludesDeactivatedProviders()
    {
        var result = await ProviderService().Get(new ProviderBatchQueryModel { NpiFilter = [MockNpis.AdamsCarlDeactivated] });

        Assert.False(Assert.Single(result.Items).IsActive);
    }

    [Fact]
    public async Task FindMany_DuplicateAndUnknownNpis_AreSkippedQuietly()
    {
        var result = await ProviderService().Get(new ProviderBatchQueryModel { NpiFilter = [MockNpis.SmithJane, MockNpis.SmithJane, "1234567893"] });

        Assert.Equal(MockNpis.SmithJane, Assert.Single(result.Items).Npi);
    }

    [Fact]
    public async Task FindMany_ReturnsTheTaxonomiesOfEachProvider()
    {
        var result = await ProviderService().Get(new ProviderBatchQueryModel { NpiFilter = [MockNpis.GarciaLuisThreeTaxonomies, MockNpis.SmithJohn] });

        Assert.Equal(3, result.Items.Single(x => x.Npi == MockNpis.GarciaLuisThreeTaxonomies).Taxonomies.Count);
        Assert.Equal(2, result.Items.Single(x => x.Npi == MockNpis.SmithJohn).Taxonomies.Count);
    }

    [Fact]
    public async Task FindMany_AtTheCap_Works()
    {
        var npis = Enumerable.Range(1, ProviderBatchQueryModel.BatchMaxItems).Select(i => NpiValidator.Complete($"300{i:000000}")).ToList();

        var result = await ProviderService().Get(new ProviderBatchQueryModel { NpiFilter = npis });

        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task FindMany_OverTheCap_Throws422()
    {
        var npis = Enumerable.Range(1, ProviderBatchQueryModel.BatchMaxItems + 1).Select(i => NpiValidator.Complete($"300{i:000000}")).ToList();

        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Get(new ProviderBatchQueryModel { NpiFilter = npis }));
    }

    [Fact]
    public async Task FindMany_EmptyList_Throws422()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Get(new ProviderBatchQueryModel()));
    }

    [Fact]
    public async Task FindMany_OneBadCheckDigit_Throws422()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Get(new ProviderBatchQueryModel { NpiFilter = [MockNpis.SmithJane, "1234567890"] }));
    }

    // ---- Verify ----

    [Fact]
    public async Task Verify_RightNpiAndLastName_Matches()
    {
        var result = await ProviderService().Verify(new ProviderVerifyModel { Npi = MockNpis.SmithJane, LastName = "Smith" });

        Assert.True(result.IsMatch);
    }

    [Fact]
    public async Task Verify_LastNameInAnyCase_Matches()
    {
        var result = await ProviderService().Verify(new ProviderVerifyModel { Npi = MockNpis.SmithJane, LastName = "  sMiTh " });

        Assert.True(result.IsMatch);
    }

    [Fact]
    public async Task Verify_WrongLastName_DoesNotMatch()
    {
        var result = await ProviderService().Verify(new ProviderVerifyModel { Npi = MockNpis.SmithJane, LastName = "Jones" });

        Assert.False(result.IsMatch);
    }

    [Fact]
    public async Task Verify_LastNamePrefix_DoesNotMatch()
    {
        var result = await ProviderService().Verify(new ProviderVerifyModel { Npi = MockNpis.SmithersAlan, LastName = "Smith" });

        Assert.False(result.IsMatch);
    }

    [Fact]
    public async Task Verify_DeactivatedProvider_DoesNotMatch()
    {
        var result = await ProviderService().Verify(new ProviderVerifyModel { Npi = MockNpis.AdamsCarlDeactivated, LastName = "Adams" });

        Assert.False(result.IsMatch);
    }

    [Fact]
    public async Task Verify_ReactivatedProvider_Matches()
    {
        var result = await ProviderService().Verify(new ProviderVerifyModel { Npi = MockNpis.BakerDanaReactivated, LastName = "Baker" });

        Assert.True(result.IsMatch);
    }

    [Fact]
    public async Task Verify_UnknownNpi_DoesNotMatch()
    {
        var result = await ProviderService().Verify(new ProviderVerifyModel { Npi = "1234567893", LastName = "Smith" });

        Assert.False(result.IsMatch);
    }

    [Fact]
    public async Task Verify_Organization_HasNoLastNameSoNeverMatches()
    {
        var result = await ProviderService().Verify(new ProviderVerifyModel { Npi = MockNpis.AcmePrimaryCare, LastName = "Acme" });

        Assert.False(result.IsMatch);
    }

    [Fact]
    public async Task Verify_BadCheckDigit_Throws422()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Verify(new ProviderVerifyModel { Npi = "1234567890", LastName = "Smith" }));
    }

    [Fact]
    public async Task Verify_BlankLastName_Throws422()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => ProviderService().Verify(new ProviderVerifyModel { Npi = MockNpis.SmithJane, LastName = "  " }));
    }
}
