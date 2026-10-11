using Nullref.NpiData.DataStorage.Services.Core.Features.ProviderChange.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.ProviderChange.Services;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The change feed, the watch-list call and a provider's history (plan W3.3).</summary>
public class ProviderChangeTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private ProviderChangeService Service() => GetService<ProviderChangeService>();

    // The in-memory provider does not generate the identity column PostgreSQL has (PostgresChangeFeedTests covers the real one), so the test hands out the sequence.
    private long _next;

    private long Add(string npi, ProviderChangeTypeConstants type, string summary, DateTime? at = null)
    {
        var provider = context.Provider.AsNoTracking().Single(x => x.Npi == npi);
        var run = context.ImportRun.AsNoTracking().First();
        var change = new DbEntity.ProviderChange
        {
            ProviderId = provider.Id,
            Npi = npi,
            ChangeType = type,
            ImportRunId = run.Id,
            DetectedTimestamp = at ?? new DateTime(2026, 9, 1, 12, 0, 0, DateTimeKind.Utc),
            Summary = summary,
        };
        context.ProviderChange.Add(change);
        context.Entry(change).Property(x => x.Sequence).CurrentValue = ++_next;
        context.SaveChanges();
        context.ChangeTracker.Clear();
        return change.Sequence;
    }

    [Fact]
    public async Task Feed_Empty_ReturnsTheCursorItWasGiven()
    {
        var feed = await Service().Get(new ProviderChangeFeedQueryModel { AfterSequence = 42 });

        Assert.Empty(feed.Items);
        Assert.Equal(42, feed.NextAfterSequence);
        Assert.False(feed.HasMore);
    }

    [Fact]
    public async Task Feed_PagesByCursor_WithoutSkippingOrRepeatingWhileRowsAreAdded()
    {
        for (var i = 0; i < 5; i++)
            Add(MockNpis.SmithJane, ProviderChangeTypeConstants.NameChanged, $"change {i}");

        var first = await Service().Get(new ProviderChangeFeedQueryModel { Limit = 2 });
        Assert.Equal(["change 0", "change 1"], first.Items.Select(x => x.Summary));
        Assert.True(first.HasMore);

        // Rows arrive between two reads of the feed: the next page still continues exactly where the cursor stopped.
        Add(MockNpis.SmithJohn, ProviderChangeTypeConstants.Deactivated, "late arrival");
        var second = await Service().Get(new ProviderChangeFeedQueryModel { Limit = 2, AfterSequence = first.NextAfterSequence });
        Assert.Equal(["change 2", "change 3"], second.Items.Select(x => x.Summary));

        var third = await Service().Get(new ProviderChangeFeedQueryModel { Limit = 2, AfterSequence = second.NextAfterSequence });
        Assert.Equal(["change 4", "late arrival"], third.Items.Select(x => x.Summary));
        Assert.False(third.HasMore);

        var after = await Service().Get(new ProviderChangeFeedQueryModel { AfterSequence = third.NextAfterSequence });
        Assert.Empty(after.Items);
        Assert.Equal(third.NextAfterSequence, after.NextAfterSequence);
    }

    [Fact]
    public async Task Feed_FiltersByTypeAndPracticeState()
    {
        Add(MockNpis.SmithJane, ProviderChangeTypeConstants.NameChanged, "name GA");
        Add(MockNpis.SmithJane, ProviderChangeTypeConstants.Deactivated, "deactivated GA");
        Add(MockNpis.JonesMaria, ProviderChangeTypeConstants.Deactivated, "deactivated TX");

        var byType = await Service().Get(new ProviderChangeFeedQueryModel { ChangeTypeFilter = [ProviderChangeTypeConstants.Deactivated] });
        Assert.Equal(["deactivated GA", "deactivated TX"], byType.Items.Select(x => x.Summary));

        var byState = await Service().Get(new ProviderChangeFeedQueryModel { StateFilter = ["ga"] });
        Assert.Equal(["name GA", "deactivated GA"], byState.Items.Select(x => x.Summary));

        var both = await Service().Get(new ProviderChangeFeedQueryModel { StateFilter = ["TX"], ChangeTypeFilter = [ProviderChangeTypeConstants.Deactivated] });
        Assert.Equal(["deactivated TX"], both.Items.Select(x => x.Summary));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1001)]
    public async Task Feed_LimitOutOfRange_IsRejected(int limit)
        => await Assert.ThrowsAnyAsync<Exception>(() => Service().Get(new ProviderChangeFeedQueryModel { Limit = limit }));

    [Fact]
    public async Task Feed_NegativeCursorOrBadState_IsRejected()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => Service().Get(new ProviderChangeFeedQueryModel { AfterSequence = -1 }));
        await Assert.ThrowsAnyAsync<Exception>(() => Service().Get(new ProviderChangeFeedQueryModel { StateFilter = ["Georgia"] }));
    }

    [Fact]
    public async Task Feed_NewestFirst_PagesBackwardsWithBeforeSequence()
    {
        for (var i = 0; i < 5; i++)
            Add(MockNpis.SmithJane, ProviderChangeTypeConstants.NameChanged, $"change {i}");

        var first = await Service().Get(new ProviderChangeFeedQueryModel { NewestFirst = true, Limit = 2 });
        Assert.Equal(["change 4", "change 3"], first.Items.Select(x => x.Summary));
        Assert.True(first.HasMore);
        Assert.NotNull(first.NextBeforeSequence);

        var second = await Service().Get(new ProviderChangeFeedQueryModel { NewestFirst = true, Limit = 2, BeforeSequence = first.NextBeforeSequence });
        Assert.Equal(["change 2", "change 1"], second.Items.Select(x => x.Summary));

        var third = await Service().Get(new ProviderChangeFeedQueryModel { NewestFirst = true, Limit = 2, BeforeSequence = second.NextBeforeSequence });
        Assert.Equal(["change 0"], third.Items.Select(x => x.Summary));
        Assert.False(third.HasMore);
        Assert.Null(third.NextBeforeSequence);
    }

    [Fact]
    public async Task Feed_NewestFirst_RejectsAnAfterCursorAndABeforeCursorWithoutIt()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => Service().Get(new ProviderChangeFeedQueryModel { NewestFirst = true, AfterSequence = 3 }));
        await Assert.ThrowsAnyAsync<Exception>(() => Service().Get(new ProviderChangeFeedQueryModel { BeforeSequence = 3 }));
        await Assert.ThrowsAnyAsync<Exception>(() => Service().Get(new ProviderChangeFeedQueryModel { NewestFirst = true, BeforeSequence = 0 }));
    }

    [Fact]
    public async Task Watch_ReturnsOnlyTheListedNpis_WithSameCursor()
    {
        Add(MockNpis.SmithJane, ProviderChangeTypeConstants.NameChanged, "jane");
        Add(MockNpis.SmithJohn, ProviderChangeTypeConstants.NameChanged, "john");
        Add(MockNpis.JonesMaria, ProviderChangeTypeConstants.ExclusionAdded, "maria");

        var feed = await Service().Get(new ProviderChangeWatchQueryModel { Npis = [MockNpis.SmithJane, MockNpis.JonesMaria, MockNpis.JonesMaria] });
        Assert.Equal(["jane", "maria"], feed.Items.Select(x => x.Summary));

        var next = await Service().Get(new ProviderChangeWatchQueryModel { Npis = [MockNpis.SmithJane, MockNpis.JonesMaria], AfterSequence = feed.Items[0].Sequence });
        Assert.Equal(["maria"], next.Items.Select(x => x.Summary));

        var typed = await Service().Get(new ProviderChangeWatchQueryModel { Npis = [MockNpis.SmithJane, MockNpis.JonesMaria], ChangeTypeFilter = [ProviderChangeTypeConstants.ExclusionAdded] });
        Assert.Equal(["maria"], typed.Items.Select(x => x.Summary));
    }

    [Fact]
    public async Task Watch_SinceDate_DropsOlderChanges()
    {
        Add(MockNpis.SmithJane, ProviderChangeTypeConstants.NameChanged, "old", new DateTime(2026, 1, 5, 0, 0, 0, DateTimeKind.Utc));
        Add(MockNpis.SmithJane, ProviderChangeTypeConstants.NameChanged, "new", new DateTime(2026, 8, 5, 0, 0, 0, DateTimeKind.Utc));

        var feed = await Service().Get(new ProviderChangeWatchQueryModel { Npis = [MockNpis.SmithJane], Since = new NodaTime.LocalDate(2026, 8, 1) });

        Assert.Equal(["new"], feed.Items.Select(x => x.Summary));
    }

    [Fact]
    public async Task Watch_LimitsOnTheNpiList()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => Service().Get(new ProviderChangeWatchQueryModel { Npis = [] }));
        await Assert.ThrowsAnyAsync<Exception>(() => Service().Get(new ProviderChangeWatchQueryModel { Npis = ["1234567890"] }));

        var many = Enumerable.Range(0, ProviderChangeWatchQueryModel.MaxNpis + 1).Select(_ => MockNpis.SmithJane).ToList();
        await Assert.ThrowsAnyAsync<Exception>(() => Service().Get(new ProviderChangeWatchQueryModel { Npis = many }));

        var exactly = Enumerable.Range(0, ProviderChangeWatchQueryModel.MaxNpis).Select(_ => MockNpis.SmithJane).ToList();
        var feed = await Service().Get(new ProviderChangeWatchQueryModel { Npis = exactly });
        Assert.Empty(feed.Items);
    }

    [Fact]
    public async Task History_NewestFirst_ForOneProviderOnly()
    {
        Add(MockNpis.SmithJane, ProviderChangeTypeConstants.NameChanged, "older", new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc));
        Add(MockNpis.SmithJane, ProviderChangeTypeConstants.CredentialChanged, "newer", new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc));
        Add(MockNpis.SmithJohn, ProviderChangeTypeConstants.NameChanged, "someone else");

        var page = await Service().Get(MockNpis.SmithJane, new ProviderChangeHistoryQueryModel());

        Assert.Equal(2, page.TotalItems);
        Assert.Equal(["newer", "older"], page.Items.Select(x => x.Summary));
    }

    [Fact]
    public async Task History_NoChanges_IsAnEmptyPage_AndABadNpiIsRejected()
    {
        var page = await Service().Get(MockNpis.SmithJane, new ProviderChangeHistoryQueryModel());
        Assert.Empty(page.Items);

        await Assert.ThrowsAnyAsync<Exception>(() => Service().Get("1234567890", new ProviderChangeHistoryQueryModel()));
    }

    [Fact]
    public async Task History_PageSizeAboveTheMaximum_IsRejected()
        => await Assert.ThrowsAnyAsync<Exception>(() => Service().Get(MockNpis.SmithJane, new ProviderChangeHistoryQueryModel { PageSize = 101 }));
}
