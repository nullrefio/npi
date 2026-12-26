namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

public class DbExtensionsTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private IQueryable<DbEntity.Provider> Providers => context.Provider.AsNoTracking();

    [Theory]
    [InlineData("50%", "50\\%")]
    [InlineData("a_b", "a\\_b")]
    [InlineData("a\\b", "a\\\\b")]
    [InlineData("plain", "plain")]
    public void EscapeLike_SpecialCharacters_AreEscaped(string term, string expected)
    {
        Assert.Equal(expected, DbExtensions.EscapeLike(term));
    }

    [Fact]
    public async Task WhereContainsCi_Term_MatchesAnywhereIgnoringCase()
    {
        var found = await Providers.WhereContainsCi(context.Database, "mith", x => x.LastName).Select(x => x.Npi).ToListAsync();

        Assert.Equal(5, found.Count);
    }

    [Fact]
    public async Task WhereContainsCi_SeveralSelectors_AreOred()
    {
        var found = await Providers.WhereContainsCi(context.Database, "acme", x => x.LastName, x => x.OrganizationName).Select(x => x.Npi).ToListAsync();

        Assert.Equal([MockNpis.AcmePrimaryCare], found);
    }

    [Fact]
    public async Task WhereContainsCi_NullSelectorValues_AreSkippedWithoutError()
    {
        var found = await Providers.WhereContainsCi(context.Database, "zzz", x => x.OrganizationName).ToListAsync();

        Assert.Empty(found);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task WhereContainsCi_NoTerm_ReturnsEverything(string? term)
    {
        var found = await Providers.WhereContainsCi(context.Database, term, x => x.LastName).CountAsync();

        Assert.Equal(MockNpis.FixedProviderCount, found);
    }

    [Fact]
    public async Task WhereStartsWithCi_Term_MatchesOnlyThePrefix()
    {
        var found = await Providers.WhereStartsWithCi(context.Database, "SMITH", x => x.LastName).Select(x => x.LastName).ToListAsync();

        Assert.Equal(4, found.Count);
        Assert.DoesNotContain("O'CONNOR-SMITH", found);
    }

    [Fact]
    public async Task WhereEqualsCi_Term_MatchesWholeValueIgnoringCase()
    {
        var found = await Providers.WhereEqualsCi(context.Database, "atlanta", x => x.PracticeCity).CountAsync();

        Assert.Equal(6, found);
    }

    [Fact]
    public async Task WhereEqualsCi_BlankTerm_IsIgnored()
    {
        Assert.Equal(MockNpis.FixedProviderCount, await Providers.WhereEqualsCi(context.Database, "  ", x => x.PracticeCity).CountAsync());
    }

    [Fact]
    public async Task WhereAnyEqualCi_SeveralTerms_AreOredAndBlanksIgnored()
    {
        var found = await Providers.WhereAnyEqualCi(context.Database, ["tx", " ", "TX", "or"], x => x.PracticeState).CountAsync();

        Assert.Equal(8, found);
    }

    [Fact]
    public async Task WhereAnyEqualCi_NullOrEmptyList_ReturnsEverything()
    {
        Assert.Equal(MockNpis.FixedProviderCount, await Providers.WhereAnyEqualCi(context.Database, null, x => x.PracticeState).CountAsync());
        Assert.Equal(MockNpis.FixedProviderCount, await Providers.WhereAnyEqualCi(context.Database, [], x => x.PracticeState).CountAsync());
    }

    [Fact]
    public void AndAlso_NullOnEitherSide_ReturnsTheOtherSide()
    {
        System.Linq.Expressions.Expression<Func<DbEntity.Provider, bool>> p = x => x.PracticeState == "GA";

        Assert.Same(p, p.AndAlso(null));
        Assert.Same(p, ((System.Linq.Expressions.Expression<Func<DbEntity.Provider, bool>>?)null).AndAlso(p));
        Assert.Null(((System.Linq.Expressions.Expression<Func<DbEntity.Provider, bool>>?)null).AndAlso(null));
    }

    [Fact]
    public async Task AndAlsoAndOrElse_Combine_FilterAsExpected()
    {
        System.Linq.Expressions.Expression<Func<DbEntity.Provider, bool>> ga = x => x.PracticeState == "GA";
        System.Linq.Expressions.Expression<Func<DbEntity.Provider, bool>> smith = x => x.LastName == "SMITH";

        var both = await Providers.Where(ga.AndAlso(smith)!).CountAsync();
        var either = await Providers.Where(ga.OrElse(smith)!).CountAsync();

        Assert.Equal(2, both);
        Assert.Equal(7, either);
    }

    [Fact]
    public async Task WhereOrSkip_NullPredicate_ReturnsTheSource()
    {
        Assert.Equal(MockNpis.FixedProviderCount, await Providers.WhereOrSkip(null).CountAsync());
    }

    [Fact]
    public async Task QueryCountCache_StoresAndInvalidates_WithTheNoCacheProviderNeverHits()
    {
        var cache = Providers.GetQueryCountCache(serviceConfiguration);

        cache.SetCount("k", 5);

        Assert.Null(cache.TryGetCount("k"));
        serviceConfiguration.InvalidateQueryCountCache();
        await Task.CompletedTask;
    }
}
