using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The NPPES side files (plan X1): secondary practice locations, additional organization names and endpoints.</summary>
public class ProviderSideFilesTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private static ProviderListQueryModel Query(Action<ProviderListQueryModel> set)
    {
        var query = new ProviderListQueryModel { Status = ProviderStatusFilterConstants.All, PageSize = 100 };
        set(query);
        return query;
    }

    [Fact]
    public async Task Find_ShowsSecondaryLocationsInFileOrder_OtherNamesAndEndpoints()
    {
        var jane = await ProviderService().Get(MockNpis.SmithJane);
        Assert.Equal(["AUSTIN", "SEATTLE"], jane.SecondaryLocations!.Select(x => x.City).ToList());
        Assert.Equal("200 CONGRESS AVE", jane.SecondaryLocations![0].AddressLine1);

        var hospital = await ProviderService().Get(MockNpis.GeneralHospital);
        Assert.Equal(2, hospital.OtherOrganizationNames!.Count);
        Assert.Equal(["DIRECT", "FHIR"], hospital.Endpoints!.Select(x => x.EndpointType).OrderBy(x => x).ToList());

        var none = await ProviderService().Get(MockNpis.JonesMaria);
        Assert.Null(none.SecondaryLocations);
        Assert.Null(none.OtherOrganizationNames);
        Assert.Null(none.Endpoints);
    }

    [Fact]
    public async Task Search_StateOfASecondaryLocation_FindsTheProviderAndNamesTheMatchedLocation()
    {
        var page = await ProviderService().Get(Query(q => { q.StateFilter = ["WA"]; q.LastName = "SMITH"; q.IncludeSecondaryLocations = true; }));

        var jane = Assert.Single(page.Items, x => x.Npi == MockNpis.SmithJane);
        Assert.Equal(2, jane.SecondaryLocationCount);
        Assert.Equal("SEATTLE", jane.MatchedLocation!.City);
        Assert.Equal("GA", jane.PracticeState);
    }

    [Fact]
    public async Task Search_MainAddressMatches_HasNoMatchedLocation()
    {
        var page = await ProviderService().Get(Query(q => q.StateFilter = ["GA"]));

        var jane = Assert.Single(page.Items, x => x.Npi == MockNpis.SmithJane);
        Assert.Null(jane.MatchedLocation);
        Assert.Equal(2, jane.SecondaryLocationCount);
    }

    [Fact]
    public async Task Search_StateAndCityMustHoldOnTheSameSecondaryLocation()
    {
        var wrong = await ProviderService().Get(Query(q => { q.StateFilter = ["WA"]; q.City = "AUSTIN"; q.LastName = "SMITH"; q.IncludeSecondaryLocations = true; }));
        Assert.DoesNotContain(wrong.Items, x => x.Npi == MockNpis.SmithJane);

        var right = await ProviderService().Get(Query(q => { q.StateFilter = ["TX"]; q.City = "austin"; q.LastName = "SMITH"; q.IncludeSecondaryLocations = true; }));
        Assert.Contains(right.Items, x => x.Npi == MockNpis.SmithJane);
    }

    [Fact]
    public async Task Search_PostalCodeOfASecondaryLocation_Matches()
    {
        var page = await ProviderService().Get(Query(q => { q.PostalCode = "98101"; q.IncludeSecondaryLocations = true; }));

        Assert.Contains(page.Items, x => x.Npi == MockNpis.SmithJane && x.MatchedLocation!.State == "WA");
    }

    [Fact]
    public async Task Search_SecondaryLocationsOff_OrMailingAddress_IgnoresThem()
    {
        var off = await ProviderService().Get(Query(q => { q.StateFilter = ["WA"]; }));
        Assert.DoesNotContain(off.Items, x => x.Npi == MockNpis.SmithJane);

        var mailing = await ProviderService().Get(Query(q => { q.StateFilter = ["WA"]; q.AddressType = ProviderSearchAddressConstants.Mailing; }));
        Assert.DoesNotContain(mailing.Items, x => x.Npi == MockNpis.SmithJane);
    }

    [Fact]
    public async Task Search_NoLocationFilter_LeavesMatchedLocationEmptyButCountsLocations()
    {
        var page = await ProviderService().Get(Query(q => q.LastName = "SMITH"));

        var jane = Assert.Single(page.Items, x => x.Npi == MockNpis.SmithJane);
        Assert.Null(jane.MatchedLocation);
        Assert.Equal(2, jane.SecondaryLocationCount);
    }

    [Fact]
    public async Task Search_OtherOrganizationName_NeedsIncludeOtherNames()
    {
        var without = await ProviderService().Get(Query(q => q.OrganizationName = "GRADY"));
        Assert.DoesNotContain(without.Items, x => x.Npi == MockNpis.GeneralHospital);

        var with = await ProviderService().Get(Query(q => { q.OrganizationName = "GRADY"; q.IncludeOtherNames = true; }));
        Assert.Contains(with.Items, x => x.Npi == MockNpis.GeneralHospital);

        var text = await ProviderService().Get(Query(q => { q.Search = "atlanta city"; q.IncludeOtherNames = true; }));
        Assert.Contains(text.Items, x => x.Npi == MockNpis.GeneralHospital);
    }

    [Fact]
    public async Task Search_EndpointType_FiltersToProvidersWithOne()
    {
        var fhir = await ProviderService().Get(Query(q => q.EndpointTypeFilter = ["fhir"]));
        Assert.Equal([MockNpis.GeneralHospital], fhir.Items.Select(x => x.Npi).ToList());

        var soap = await ProviderService().Get(Query(q => q.EndpointTypeFilter = ["SOAP"]));
        Assert.Empty(soap.Items);
    }

    [Fact]
    public void Validate_EndpointTypeFilter_RejectsNonLettersAndTooMany()
    {
        Assert.ThrowsAny<Exception>(() => Query(q => q.EndpointTypeFilter = ["DIRECT;"]).Validate());
        Assert.ThrowsAny<Exception>(() => Query(q => q.EndpointTypeFilter = [.. Enumerable.Repeat("DIRECT", 11)]).Validate());
    }

    [Fact]
    public async Task Near_UsesTheNearestLocation_AndShowsItsDistance()
    {
        // Seattle 98101 is Jane's second secondary location; searching there finds her though her main address is in Atlanta
        var service = ProviderService();
        var page = await service.Get(Query(q => { q.NearPostalCode = "98101"; q.RadiusMiles = 25; q.IncludeSecondaryLocations = true; }));

        var jane = Assert.Single(page.Items, x => x.Npi == MockNpis.SmithJane);
        Assert.Equal(0, jane.DistanceMiles);
        Assert.Equal("SEATTLE", jane.MatchedLocation!.City);

        var off = await service.Get(Query(q => { q.NearPostalCode = "98101"; q.RadiusMiles = 25; }));
        Assert.DoesNotContain(off.Items, x => x.Npi == MockNpis.SmithJane);
    }

    [Fact]
    public async Task Find_PracticeAddressSuppressed_HidesSecondaryStreetLinesAndZipPlus4()
    {
        var providerId = await context.Provider.Where(x => x.Npi == MockNpis.SmithJane).Select(x => x.Id).SingleAsync();
        context.ProviderDisplaySuppression.Add(new DbEntity.ProviderDisplaySuppression
        {
            ProviderId = providerId, SuppressPracticeAddress = true, SuppressMailingAddress = false, Reason = "test", RequestedDate = DateTime.UtcNow, ReviewedBy = "tester",
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var model = await ProviderService().Get(MockNpis.SmithJane);
        Assert.All(model.SecondaryLocations!, x =>
        {
            Assert.Null(x.AddressLine1);
            Assert.Null(x.AddressLine2);
            Assert.Equal(5, x.PostalCode!.Length);
        });

        var page = await ProviderService().Get(Query(q => { q.StateFilter = ["WA"]; q.IncludeSecondaryLocations = true; }));
        var jane = Assert.Single(page.Items, x => x.Npi == MockNpis.SmithJane);
        Assert.Null(jane.MatchedLocation!.AddressLine1);
        Assert.Equal("SEATTLE", jane.MatchedLocation.City);
    }
}
