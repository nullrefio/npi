using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The Open Payments enrichment (E7): totals on the provider detail only.</summary>
public class ProviderIndustryPaymentTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    [Fact]
    public async Task Find_WithPayments_ListsTotalsPerCategoryInOrder()
    {
        var payments = (await ProviderService().Get(MockNpis.SmithJane)).IndustryPayments!;

        Assert.Equal([IndustryPaymentCategoryConstants.General, IndustryPaymentCategoryConstants.Research], payments.Select(x => x.Category).ToList());
        Assert.Equal(2024, payments[0].ProgramYear);
        Assert.Equal(1121, payments[0].TotalDollars);
        Assert.Equal(3, payments[0].PaymentCount);
        Assert.Equal("Consulting Fee", payments[0].TopNatureOfPayment);
        Assert.Null(payments[1].TopNatureOfPayment);
    }

    [Fact]
    public async Task Find_OnlyOwnership_HasOnlyThatCategory()
    {
        var payments = (await ProviderService().Get(MockNpis.SmithJohn)).IndustryPayments!;

        Assert.Equal(IndustryPaymentCategoryConstants.Ownership, Assert.Single(payments).Category);
    }

    [Fact]
    public async Task Find_NpiInNoFile_HasNullNeverAnEmptyOrZeroStatement()
        => Assert.Null((await ProviderService().Get(MockNpis.JonesMaria)).IndustryPayments);

    [Fact]
    public async Task Batch_AttachesPerProvider()
    {
        var items = (await ProviderService().Get(new ProviderBatchQueryModel { NpiFilter = [MockNpis.SmithJane, MockNpis.JonesMaria] })).Items;

        Assert.Equal(2, items.Single(x => x.Npi == MockNpis.SmithJane).IndustryPayments!.Count);
        Assert.Null(items.Single(x => x.Npi == MockNpis.JonesMaria).IndustryPayments);
    }

    [Fact]
    public void QueryModel_HasNoPaymentFilterOrSort()
    {
        Assert.DoesNotContain(typeof(ProviderListQueryModel).GetProperties(), x => x.Name.Contains("Payment", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(typeof(ProviderListModel).GetProperties(), x => x.Name.Contains("Payment", StringComparison.OrdinalIgnoreCase));
    }
}
