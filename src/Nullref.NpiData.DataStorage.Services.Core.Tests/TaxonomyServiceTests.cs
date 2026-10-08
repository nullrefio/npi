namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

public class TaxonomyServiceTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private TaxonomyService Service() => GetService<TaxonomyService>();

    [Fact]
    public async Task Get_NoSearch_ReturnsEveryCodeOrderedByDisplayName()
    {
        var page = await Service().Get(new TaxonomyListQueryModel());

        Assert.Equal(14, page.TotalItems);
        Assert.Equal(page.Items.Select(x => x.DisplayName).Order(StringComparer.Ordinal).ToList(), page.Items.Select(x => x.DisplayName).ToList());
    }

    [Fact]
    public async Task Get_SearchWord_MatchesSpecializationCaseInsensitively()
    {
        var page = await Service().Get(new TaxonomyListQueryModel { Search = "CARDIO" });

        Assert.Equal("207RC0000X", Assert.Single(page.Items).Code);
    }

    [Fact]
    public async Task Get_SearchByCodePrefix_FindsTheCode()
    {
        var page = await Service().Get(new TaxonomyListQueryModel { Search = "207Q" });

        Assert.Equal("207Q00000X", Assert.Single(page.Items).Code);
    }

    [Fact]
    public async Task Get_SearchTwoWords_BothMustMatch()
    {
        var page = await Service().Get(new TaxonomyListQueryModel { Search = "nurse family" });

        Assert.Equal("363LF0000X", Assert.Single(page.Items).Code);
    }

    [Fact]
    public async Task Get_SectionNonIndividual_ReturnsOnlyOrganizationCodes()
    {
        var page = await Service().Get(new TaxonomyListQueryModel { Section = "non-individual" });

        Assert.Equal(3, page.TotalItems);
        Assert.All(page.Items, x => Assert.Equal("Non-Individual", x.Section));
    }

    [Fact]
    public async Task Get_Paged_ReportsTotalsAndPages()
    {
        var page = await Service().Get(new TaxonomyListQueryModel { PageSize = 5, PageNumber = 3 });

        Assert.Equal(14, page.TotalItems);
        Assert.Equal(3, page.TotalPages);
        Assert.Equal(4, page.Items.Count);
        Assert.True(page.IsLastPage);
    }

    [Fact]
    public async Task Get_EverySortableField_SortsAscendingAndDescending()
    {
        foreach (var field in SortableFields.Of<TaxonomyListModel>())
        {
            var asc = await Service().Get(new TaxonomyListQueryModel { PageSize = 100, Order = $"{field},Asc" });
            var desc = await Service().Get(new TaxonomyListQueryModel { PageSize = 100, Order = $"{field},Desc" });

            SortableFields.AssertOrdered(asc.Items, field, ascending: true);
            SortableFields.AssertOrdered(desc.Items, field, ascending: false);
            Assert.Equal(14, asc.Items.Count);
        }
    }

    [Fact]
    public async Task Get_PageSizeAboveMaximum_Throws422()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(new TaxonomyListQueryModel { PageSize = TaxonomyListQueryModel.MaxPageSize + 1 }));
    }

    [Fact]
    public async Task Get_SearchTooLong_Throws422()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(new TaxonomyListQueryModel { Search = new string('a', ModelMaxLengthValues.SearchText + 1) }));
    }

    [Theory]
    [InlineData("207q00000x", "207Q00000X")]
    [InlineData(" 207Q00000X ", "207Q00000X")]
    public async Task Resolve_ACode_ReturnsItUpperCased(string text, string expected)
    {
        var codes = await Service().Resolve(text);

        Assert.Equal([expected], codes);
    }

    [Fact]
    public async Task Resolve_Text_ReturnsEveryMatchingCodeInOrder()
    {
        var codes = await Service().Resolve("nurse practitioner");

        Assert.Equal(["363L00000X", "363LF0000X"], codes);
    }

    [Fact]
    public async Task Resolve_Blank_ReturnsNothing()
    {
        Assert.Empty(await Service().Resolve("   "));
    }

    [Fact]
    public async Task Resolve_NoMatch_ReturnsNothing()
    {
        Assert.Empty(await Service().Resolve("zzzz"));
    }

    [Fact]
    public async Task Resolve_WordThatMatchesManyCodes_IsCappedAtMaxResolvedCodes()
    {
        for (var i = 0; i < TaxonomyService.MaxResolvedCodes + 20; i++)
        {
            context.Taxonomy.Add(new DbEntity.Taxonomy { Code = $"BULK{i:000000}", Classification = "Bulk", DisplayName = "Bulk code", Section = "Individual" });
        }
        await context.SaveChangesAsync();

        var codes = await Service().Resolve("bulk");

        Assert.Equal(TaxonomyService.MaxResolvedCodes, codes.Count);
    }

    [Fact]
    public async Task GetNames_ReturnsEveryCodeCaseInsensitively()
    {
        var names = await Service().GetNames();

        Assert.Equal(14, names.Count);
        Assert.Equal("Cardiovascular Disease", names["207rc0000x"].Specialization);
        Assert.Equal("Allopathic & Osteopathic Physicians - Pediatrics", (await Service().GetDisplayNames())["208000000X"]);
    }
}
