using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Ops;
using Nullref.NpiData.DataStorage.Services.Core.Features.Source.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Source.Utilities;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The catalog itself: complete, unambiguous, within its column limits.</summary>
public class SourceCatalogTests
{
    private static readonly ImportFileKindConstants[] AllKinds = Enum.GetValues<ImportFileKindConstants>().Where(x => x != ImportFileKindConstants.Unknown).ToArray();

    [Fact]
    public void Entries_EverySourceKind_HasExactlyOneEntry()
    {
        var missing = AllKinds.Where(k => SourceCatalog.Entries.Count(e => e.Kind == k) != 1).ToList();

        Assert.Empty(missing);
        Assert.Equal(AllKinds.Length, SourceCatalog.Entries.Count);
    }

    [Fact]
    public void Entries_EveryEntry_BelongsToAGroupAndFitsItsLimits()
    {
        var groups = SourceCatalog.Groups.Select(g => g.Title).ToHashSet();

        foreach (var e in SourceCatalog.Entries)
        {
            Assert.Contains(e.Group, groups);
            Assert.NotEqual(SourceKeyConstants.Unknown, e.KeyedBy);
            Assert.InRange(e.Name.Length, 1, SourceCatalog.MaxLengthValues.Name);
            Assert.InRange(e.Publisher.Length, 1, SourceCatalog.MaxLengthValues.Publisher);
            Assert.InRange(e.UpdateSchedule.Length, 1, SourceCatalog.MaxLengthValues.UpdateSchedule);
            Assert.InRange(e.Coverage.Length, 1, SourceCatalog.MaxLengthValues.Coverage);
            Assert.True(e.OfficialUrl is null || (e.OfficialUrl.Length <= SourceCatalog.MaxLengthValues.OfficialUrl && Uri.TryCreate(e.OfficialUrl, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps), $"{e.Kind}: URL");
        }

        foreach (var g in SourceCatalog.Groups)
        {
            Assert.InRange(g.Title.Length, 1, SourceCatalog.MaxLengthValues.GroupTitle);
            Assert.InRange(g.Value.Length, 1, SourceCatalog.MaxLengthValues.GroupValue);
            Assert.Contains(SourceCatalog.Entries, e => e.Group == g.Title);
        }
    }

    [Fact]
    public void Entries_Names_AreUnique()
        => Assert.Equal(SourceCatalog.Entries.Count, SourceCatalog.Entries.Select(e => e.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());

    [Fact]
    public void Entries_Text_UsesPlainAmericanSpelling()
    {
        // The project writes US spelling in everything it controls; these are the British spellings most likely to slip into data-source wording.
        string[] british = ["organisation", "licence", "centre", "colour", "behaviour", "programme", "analyse", "recognised", "favour"];
        var text = string.Join(' ', SourceCatalog.Entries.Select(e => $"{e.Name} {e.Publisher} {e.UpdateSchedule} {e.Coverage}").Concat(SourceCatalog.Groups.Select(g => g.Value)));

        Assert.All(british, word => Assert.DoesNotContain(word, text, StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary><c>GET api/v1/source</c> at the service level.</summary>
public class SourceServiceTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private bool seedCleared;

    /// <summary>The mock data seeds a few import runs; these tests count loads, so they start from none.</summary>
    private void ClearSeededRuns()
    {
        if (seedCleared)
        {
            return;
        }

        seedCleared = true;
        context.ImportRun.RemoveRange(context.ImportRun.ToList());
        context.SaveChanges();
    }

    private SourceService Service(params (string, string)[] cadences)
    {
        ClearSeededRuns();
        return GetService<SourceService>(SourceCadenceSettings.Parse(cadences.ToDictionary(x => x.Item1, x => x.Item2)));
    }

    private DateTime Now => dateService.CurrentDate;

    private void AddRun(ImportFileKindConstants kind, DateTime finished, int rowsRead = 100, int rejected = 0, int unmatched = 0, ImportRunStatusConstants status = ImportRunStatusConstants.Succeeded, DateTime? asOf = null, int? dataYear = null)
    {
        ClearSeededRuns();
        context.ImportRun.Add(new DbEntity.ImportRun
        {
            FileName = $"{kind}-{finished:yyyyMMddHHmm}.csv",
            FileKind = kind,
            FileSizeBytes = 1,
            StartedTimestamp = finished.AddMinutes(-5),
            FinishedTimestamp = finished,
            Status = status,
            RowsRead = rowsRead,
            Rejected = rejected,
            Unmatched = unmatched,
            SourceAsOfDate = asOf,
            SourceDataYear = dataYear,
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Get_NothingLoaded_ListsEverySourceUnloadedAndUnmonitored()
    {
        var catalog = await Service().Get();

        Assert.Equal(SourceCatalog.Entries.Count, catalog.SourceCount);
        Assert.Equal(0, catalog.LoadedCount);
        Assert.Equal(SourceCatalog.Entries.Count, catalog.Groups.Sum(g => g.Sources.Count));
        Assert.All(catalog.Groups.SelectMany(g => g.Sources), s =>
        {
            Assert.Equal(SourceFreshnessConstants.Unknown, s.State);
            Assert.Null(s.CadenceHours);
            Assert.Null(s.LastLoadedTimestamp);
            Assert.Null(s.MatchedShare);
        });
    }

    [Fact]
    public async Task Get_SeveralSucceededRunsOfOneKindWithoutAFinishTime_DoesNotFail()
    {
        // Production 500: two succeeded runs of one kind that never recorded a finish time are both "the newest" to a NULL comparison, and a dictionary over them threw.
        AddRunUnfinished(ImportFileKindConstants.OigLeie);
        AddRunUnfinished(ImportFileKindConstants.OigLeie);
        AddRun(ImportFileKindConstants.OigLeie, Now.AddDays(-3), rowsRead: 7);

        var catalog = await Service(("OigLeie", "35d")).Get();
        var oig = await Service(("OigLeie", "35d")).Get(ImportFileKindConstants.OigLeie);

        Assert.Equal(1, catalog.LoadedCount);
        Assert.Equal(7, oig.RowsRead); // the run with a finish time wins over those without
    }

    [Fact]
    public async Task Get_TwoRunsFinishedAtTheSameInstant_PicksOneDeterministically()
    {
        var at = Now.AddDays(-1);
        AddRun(ImportFileKindConstants.HrsaHpsa, at, rowsRead: 1);
        AddRun(ImportFileKindConstants.HrsaHpsa, at, rowsRead: 2);

        var first = await Service().Get(ImportFileKindConstants.HrsaHpsa);
        var second = await Service().Get(ImportFileKindConstants.HrsaHpsa);

        Assert.Equal(first.RowsRead, second.RowsRead);
    }

    private void AddRunUnfinished(ImportFileKindConstants kind)
    {
        ClearSeededRuns();
        context.ImportRun.Add(new DbEntity.ImportRun
        {
            FileName = $"{kind}-{Guid.NewGuid():N}.csv", FileKind = kind, FileSizeBytes = 1, StartedTimestamp = Now.AddDays(-9), FinishedTimestamp = null,
            Status = ImportRunStatusConstants.Succeeded, RowsRead = 1,
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Get_MonitoredSources_AreFreshStaleOrMissing()
    {
        AddRun(ImportFileKindConstants.OigLeie, Now.AddDays(-2));
        AddRun(ImportFileKindConstants.HrsaHpsa, Now.AddDays(-30));

        var catalog = await Service(("OigLeie", "35d"), ("HrsaHpsa", "8d"), ("CmsRevoked", "35d")).Get();
        var all = catalog.Groups.SelectMany(g => g.Sources).ToDictionary(s => s.Kind);

        Assert.Equal(SourceFreshnessConstants.Fresh, all[ImportFileKindConstants.OigLeie].State);
        Assert.Equal(35 * 24, all[ImportFileKindConstants.OigLeie].CadenceHours);
        Assert.Equal(SourceFreshnessConstants.Stale, all[ImportFileKindConstants.HrsaHpsa].State);
        Assert.Equal(SourceFreshnessConstants.Missing, all[ImportFileKindConstants.CmsRevoked].State);
        Assert.Null(all[ImportFileKindConstants.CmsRevoked].LastLoadedTimestamp);
        Assert.Equal(1, catalog.FreshCount);
        Assert.Equal(1, catalog.StaleCount);
        Assert.Equal(2, catalog.LoadedCount);
    }

    [Fact]
    public async Task Get_FailedAndRunningRuns_AreNotLoads()
    {
        AddRun(ImportFileKindConstants.OigLeie, Now.AddDays(-1), status: ImportRunStatusConstants.Failed);
        AddRun(ImportFileKindConstants.CmsRevoked, Now.AddDays(-1), status: ImportRunStatusConstants.Running);

        var catalog = await Service().Get();

        Assert.Equal(0, catalog.LoadedCount);
    }

    [Fact]
    public async Task Get_OnlyTheNewestSuccessfulRunOfASource_Counts()
    {
        AddRun(ImportFileKindConstants.OigLeie, Now.AddDays(-20), rowsRead: 10, unmatched: 10);
        AddRun(ImportFileKindConstants.OigLeie, Now.AddDays(-2), rowsRead: 200, unmatched: 20, asOf: new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc));

        var oig = await Service().Get(ImportFileKindConstants.OigLeie);

        Assert.Equal(200, oig.RowsRead);
        Assert.Equal(20, oig.Unmatched);
        Assert.Equal(0.9, oig.MatchedShare);
        Assert.Equal(new NodaTime.LocalDate(2026, 9, 1), oig.SourceAsOfDate);
    }

    [Fact]
    public async Task Get_MatchedShare_UsesReadableRowsAndOnlyForSourcesMatchedByNpi()
    {
        AddRun(ImportFileKindConstants.CmsOptOut, Now.AddDays(-1), rowsRead: 120, rejected: 20, unmatched: 25);   // 25 of 100 readable rows unmatched
        AddRun(ImportFileKindConstants.StateBoardTx, Now.AddDays(-1), rowsRead: 100, unmatched: 40);              // matched by license number: no NPI share
        AddRun(ImportFileKindConstants.HrsaHpsa, Now.AddDays(-1), rowsRead: 100, unmatched: 40);                  // geography: no share
        AddRun(ImportFileKindConstants.CmsRevoked, Now.AddDays(-1), rowsRead: 0);                                 // nothing readable: no share

        var all = (await Service().Get()).Groups.SelectMany(g => g.Sources).ToDictionary(s => s.Kind);

        Assert.Equal(0.75, all[ImportFileKindConstants.CmsOptOut].MatchedShare);
        Assert.Equal(25, all[ImportFileKindConstants.CmsOptOut].Unmatched);
        Assert.Null(all[ImportFileKindConstants.StateBoardTx].MatchedShare);
        Assert.Null(all[ImportFileKindConstants.StateBoardTx].Unmatched);
        Assert.Null(all[ImportFileKindConstants.HrsaHpsa].MatchedShare);
        Assert.Null(all[ImportFileKindConstants.CmsRevoked].MatchedShare);
    }

    [Fact]
    public async Task Get_Nppes_TheRegistryFollowsItsNewerLoadAndHasNoMatchShare()
    {
        AddRun(ImportFileKindConstants.NppesFull, Now.AddDays(-20), rowsRead: 5000);
        AddRun(ImportFileKindConstants.NppesWeekly, Now.AddDays(-3), rowsRead: 70);

        var catalog = await Service(("NppesFull", "35d")).Get();
        var all = catalog.Groups.SelectMany(g => g.Sources).ToDictionary(s => s.Kind);

        Assert.Equal(70, all[ImportFileKindConstants.NppesFull].RowsRead);          // the newer of the two loads, like "data current as of"
        Assert.Equal(SourceFreshnessConstants.Fresh, all[ImportFileKindConstants.NppesFull].State);
        Assert.Equal(70, all[ImportFileKindConstants.NppesWeekly].RowsRead);
        Assert.Null(all[ImportFileKindConstants.NppesFull].MatchedShare);
        Assert.Null(all[ImportFileKindConstants.NppesWeekly].MatchedShare);
    }

    [Fact]
    public async Task Get_YearlySource_CarriesItsDataYear()
    {
        AddRun(ImportFileKindConstants.CmsMipsClinician, Now.AddDays(-5), dataYear: 2024);

        var mips = await Service().Get(ImportFileKindConstants.CmsMipsClinician);

        Assert.Equal(2024, mips.SourceDataYear);
        Assert.NotNull(mips.LastLoadedTimestamp);
    }

    [Fact]
    public async Task Get_Groups_FollowTheCatalogOrderAndOmitEmptyOnes()
    {
        var catalog = await Service().Get();

        Assert.Equal(SourceCatalog.Groups.Select(g => g.Title), catalog.Groups.Select(g => g.Title));
        Assert.All(catalog.Groups, g => Assert.NotEmpty(g.Sources));
    }

    [Theory]
    [InlineData(ImportFileKindConstants.Unknown)]
    [InlineData((ImportFileKindConstants)9999)]
    public async Task Find_NotASource_Throws(ImportFileKindConstants kind)
        => await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get(kind));

    [Fact]
    public async Task Find_Source_ReturnsItsDescription()
    {
        var oig = await Service().Get(ImportFileKindConstants.OigLeie);

        Assert.Equal("List of Excluded Individuals and Entities", oig.Name);
        Assert.Equal(SourceKeyConstants.Npi, oig.KeyedBy);
        Assert.StartsWith("https://", oig.OfficialUrl, StringComparison.Ordinal);
        Assert.Null(oig.LastLoadedTimestamp);
    }
}
