using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>Display suppression of a practice or mailing address (plan W-D9): the address is withheld on every path, the provider stays findable.</summary>
public class ProviderDisplaySuppressionTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private async Task Suppress(string npi, bool practice, bool mailing)
    {
        var providerId = await context.Provider.Where(x => x.Npi == npi).Select(x => x.Id).SingleAsync();
        context.ProviderDisplaySuppression.Add(new DbEntity.ProviderDisplaySuppression
        {
            ProviderId = providerId,
            SuppressPracticeAddress = practice,
            SuppressMailingAddress = mailing,
            Reason = "test",
            RequestedDate = DateTime.UtcNow,
            ReviewedBy = "tester",
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Find_NoSuppression_ShowsEverythingAndIsNotFlagged()
    {
        var model = await ProviderService().Get(MockNpis.DavisPriyaTwoAddresses);

        Assert.False(model.AddressSuppressed);
        Assert.NotNull(model.PracticeAddressLine1);
        Assert.NotNull(model.MailingAddressLine1);
        Assert.Equal(9, model.PracticePostalCode!.Length);
    }

    [Fact]
    public async Task Find_PracticeSuppressed_HidesPracticeStreetOnlyAndKeepsTheRest()
    {
        await Suppress(MockNpis.DavisPriyaTwoAddresses, practice: true, mailing: false);

        var model = await ProviderService().Get(MockNpis.DavisPriyaTwoAddresses);

        Assert.True(model.AddressSuppressed);
        Assert.Null(model.PracticeAddressLine1);
        Assert.Null(model.PracticeAddressLine2);
        Assert.Equal("80202", model.PracticePostalCode);
        Assert.Equal("DENVER", model.PracticeCity);
        Assert.NotNull(model.MailingAddressLine1);
        Assert.Equal(9, model.MailingPostalCode!.Length);
        Assert.Equal("DAVIS", model.LastName);
    }

    [Fact]
    public async Task Find_MailingSuppressed_HidesMailingStreetOnly()
    {
        await Suppress(MockNpis.DavisPriyaTwoAddresses, practice: false, mailing: true);

        var model = await ProviderService().Get(MockNpis.DavisPriyaTwoAddresses);

        Assert.True(model.AddressSuppressed);
        Assert.Null(model.MailingAddressLine1);
        Assert.Equal("80301", model.MailingPostalCode);
        Assert.NotNull(model.PracticeAddressLine1);
    }

    [Fact]
    public async Task FindMany_AppliesSuppressionToTheSuppressedProviderOnly()
    {
        await Suppress(MockNpis.SmithJane, practice: true, mailing: true);

        var result = await ProviderService().Get(new ProviderBatchQueryModel { NpiFilter = [MockNpis.SmithJane, MockNpis.SmithJohn] });

        var jane = result.Items.Single(x => x.Npi == MockNpis.SmithJane);
        var john = result.Items.Single(x => x.Npi == MockNpis.SmithJohn);
        Assert.True(jane.AddressSuppressed);
        Assert.Null(jane.PracticeAddressLine1);
        Assert.False(john.AddressSuppressed);
        Assert.NotNull(john.PracticeAddressLine1);
    }

    [Fact]
    public async Task Search_SuppressedProvider_IsStillFoundByZipAndFlaggedInTheList()
    {
        await Suppress(MockNpis.SmithJane, practice: true, mailing: false);

        var page = await ProviderService().Get(new ProviderListQueryModel { PostalCode = "30342" });

        var row = page.Items.Single(x => x.Npi == MockNpis.SmithJane);
        Assert.True(row.AddressSuppressed);
        Assert.Equal("30342", row.PracticePostalCode);
        Assert.Equal("ATLANTA", row.PracticeCity);
        Assert.All(page.Items.Where(x => x.Npi != MockNpis.SmithJane), x => Assert.False(x.AddressSuppressed));
    }

    [Fact]
    public async Task Search_SuppressedProvider_IsStillFoundByDistance()
    {
        Geolocation.Answers["30342"] = new Nullref.NpiData.Infrastructure.Geolocation.ZipLocation("30342", Nullref.NpiData.Infrastructure.Geolocation.ZipLookupOutcome.Resolved, 33.8800, -84.3800, "GA");
        await Suppress(MockNpis.SmithJane, practice: true, mailing: false);

        var page = await ProviderService().Get(new ProviderListQueryModel { NearPostalCode = "30342", RadiusMiles = 10 });

        var row = page.Items.Single(x => x.Npi == MockNpis.SmithJane);
        Assert.True(row.AddressSuppressed);
        Assert.NotNull(row.DistanceMiles);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("30342", "30342")]
    [InlineData("303420001", "30342")]
    [InlineData("30342-0001", "30342")]
    public void ZipFive_CutsToFiveDigits(string? input, string? expected)
        => Assert.Equal(expected, Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Utilities.Extensions.ZipFive(input));
}
