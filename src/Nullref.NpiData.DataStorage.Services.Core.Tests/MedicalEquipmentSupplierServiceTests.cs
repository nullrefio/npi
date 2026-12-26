using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.MedicalEquipmentSupplier.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.MedicalEquipmentSupplier.Services;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

public class MedicalEquipmentSupplierServiceTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private MedicalEquipmentSupplierService Service() => GetService<MedicalEquipmentSupplierService>();

    private async Task<List<string>> Ids(MedicalEquipmentSupplierListQueryModel query)
        => (await Service().Get(query)).Items.Select(x => x.SupplierId).OrderBy(x => x).ToList();

    [Fact]
    public async Task Get_NoSearch_ListsEverySupplierByName()
    {
        var page = await Service().Get(new MedicalEquipmentSupplierListQueryModel());

        Assert.Equal(3, page.TotalItems);
        Assert.Equal(["DECATUR ORTHOTICS", "HOUSTON HOME OXYGEN", "PEACHTREE MEDICAL SUPPLY"], page.Items.Select(x => x.BusinessName).ToList());
    }

    [Fact]
    public async Task Get_SearchByNameAndCity_EveryWordMustMatch()
    {
        Assert.Equal(["34300001"], await Ids(new MedicalEquipmentSupplierListQueryModel { Search = "peachtree" }));
        Assert.Equal(["34300003"], await Ids(new MedicalEquipmentSupplierListQueryModel { Search = "houston" }));
        Assert.Equal(["34300002"], await Ids(new MedicalEquipmentSupplierListQueryModel { Search = "decatur orthotics" }));
        Assert.Empty(await Ids(new MedicalEquipmentSupplierListQueryModel { Search = "decatur houston" }));
    }

    [Fact]
    public async Task Get_StateZipAndAssignmentFilters()
    {
        Assert.Equal(["34300001", "34300002"], await Ids(new MedicalEquipmentSupplierListQueryModel { StateFilter = ["ga"] }));
        Assert.Equal(["34300002"], await Ids(new MedicalEquipmentSupplierListQueryModel { Zip5Filter = "30030" }));
        // only the supplier the file says accepts assignment; "not stated" and "false" are both left out, but false is not a filter
        Assert.Equal(["34300001"], await Ids(new MedicalEquipmentSupplierListQueryModel { AcceptsAssignment = true }));
        Assert.Equal(3, (await Ids(new MedicalEquipmentSupplierListQueryModel { AcceptsAssignment = false })).Count);
    }

    [Fact]
    public async Task Get_CategoryFilter_RequiresEveryCategory()
    {
        Assert.Equal(["34300001", "34300003"], await Ids(new MedicalEquipmentSupplierListQueryModel { CategoryFilter = ["Oxygen Equipment and/or Supplies"] }));
        Assert.Equal(["34300001", "34300002"], await Ids(new MedicalEquipmentSupplierListQueryModel { CategoryFilter = ["Canes and/or Crutches"] }));
        Assert.Equal(["34300001"], await Ids(new MedicalEquipmentSupplierListQueryModel { CategoryFilter = ["Canes and/or Crutches", "Oxygen Equipment and/or Supplies"] }));
        Assert.Empty(await Ids(new MedicalEquipmentSupplierListQueryModel { CategoryFilter = ["No such category"] }));
    }

    [Fact]
    public async Task Get_Paging_ReturnsTheRequestedPage()
    {
        var page = await Service().Get(new MedicalEquipmentSupplierListQueryModel { PageSize = 2, PageNumber = 2 });

        Assert.Equal(3, page.TotalItems);
        Assert.Equal("PEACHTREE MEDICAL SUPPLY", Assert.Single(page.Items).BusinessName);
    }

    [Theory]
    [InlineData("BusinessName")]
    [InlineData("City")]
    [InlineData("State")]
    [InlineData("SupplierId")]
    public async Task Get_EverySortableField_Sorts(string field)
    {
        Assert.Contains(field, SortableFields.Of<MedicalEquipmentSupplierListModel>());

        var ascending = await Service().Get(new MedicalEquipmentSupplierListQueryModel { Order = $"{field},Asc" });
        SortableFields.AssertOrdered(ascending.Items, field, true);
        var descending = await Service().Get(new MedicalEquipmentSupplierListQueryModel { Order = $"{field},Desc" });
        SortableFields.AssertOrdered(descending.Items, field, false);
    }

    [Theory]
    [InlineData("Zip5Filter", "3030")]
    [InlineData("Zip5Filter", "30A30")]
    public async Task Get_BadZip_IsRejected(string _, string zip)
        => await Assert.ThrowsAnyAsync<Exception>(() => Service().Get(new MedicalEquipmentSupplierListQueryModel { Zip5Filter = zip }));

    [Fact]
    public async Task Get_TooManyCategories_IsRejected()
        => await Assert.ThrowsAnyAsync<Exception>(() => Service().Get(new MedicalEquipmentSupplierListQueryModel { CategoryFilter = Enumerable.Range(0, 11).Select(x => $"c{x}").ToList() }));

    [Fact]
    public async Task Find_ReturnsTheLocationWithItsCategoriesSorted()
    {
        var supplier = await Service().Get("34300001");

        Assert.Equal("PEACHTREE MEDICAL SUPPLY", supplier.BusinessName);
        Assert.Equal(new NodaTime.LocalDate(2024, 1, 15), supplier.ParticipationBeginDate);
        Assert.Equal(["Canes and/or Crutches", "Oxygen Equipment and/or Supplies"], supplier.Categories);
        Assert.Null((await Service().Get("34300003")).AcceptsAssignment);
    }

    [Theory]
    [InlineData("99999999")]
    public async Task Find_Unknown_IsNotFound(string id)
        => await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get(id));

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1234567890123")]
    public async Task Find_BadId_IsAValidationError(string id)
        => await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(id));

    [Fact]
    public async Task Categories_AreCountedPerLocationAndSorted()
    {
        var categories = (await Service().GetCategories()).Items;

        Assert.Equal(["Canes and/or Crutches", "Orthoses: Custom Fabricated", "Oxygen Equipment and/or Supplies"], categories.Select(x => x.Category).ToList());
        Assert.Equal([2, 1, 2], categories.Select(x => x.SupplierCount).ToList());
    }
}
