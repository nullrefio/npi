namespace Nullref.NpiData.Import.Tests;

/// <summary>The download page parser and the "what is new" planning of the weekly updater. No network, no database.</summary>
public class NppesUpdaterTests
{
    private static readonly Uri PageUrl = new("https://download.cms.gov/nppes/NPI_Files.html");

    private static string RealPage() => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "npi-files-page.html"));

    private static WeeklyFileLink Week(string start, string end) => new(
        new Uri($"https://example.test/{start}_{end}.zip"),
        $"w{start}_{end}.zip",
        DateOnly.ParseExact(start, "yyyyMMdd"),
        DateOnly.ParseExact(end, "yyyyMMdd"),
        2);

    [Fact]
    public void Parse_RealPage_FindsWeeklyDeactivationAndFullFiles()
    {
        var found = NppesDownloadPage.Parse(RealPage(), PageUrl);

        Assert.Equal(3, found.Weekly.Count);
        Assert.Equal(new DateOnly(2026, 9, 7), found.Weekly[0].Start);
        Assert.Equal(new DateOnly(2026, 9, 13), found.Weekly[0].End);
        Assert.Equal(new DateOnly(2026, 9, 21), found.Weekly[2].Start);
        Assert.Equal(new DateOnly(2026, 9, 27), found.Weekly[2].End);
        Assert.Equal("https://download.cms.gov/nppes/NPPES_Data_Dissemination_092126_092726_Weekly_V2.zip", found.Weekly[2].Url.ToString());

        Assert.NotNull(found.Deactivation);
        Assert.Equal(new DateOnly(2026, 9, 14), found.Deactivation!.AsOf);
        Assert.Equal("https://download.cms.gov/nppes/NPPES_Deactivated_NPI_Report_091426_V2.zip", found.Deactivation.Url.ToString());

        Assert.NotNull(found.Full);
        Assert.Equal("NPPES_Data_Dissemination_September_2026_V2.zip", found.Full!.ZipName);
    }

    [Fact]
    public void Parse_NewerVersionSection_WinsOverOlderOne()
    {
        const string html = """
            <h2>Weekly Incremental NPI Files Version 2 (V.2)</h2>
            <li><a href='./NPPES_Data_Dissemination_090726_091326_Weekly_V2.zip'>old</a></li>
            <h2>Weekly Incremental NPI Files Version 3 (V.3)</h2>
            <li><a href="NPPES_Data_Dissemination_091426_092026_Weekly_V3.zip">new</a></li>
            """;

        var found = NppesDownloadPage.Parse(html, PageUrl);

        var only = Assert.Single(found.Weekly);
        Assert.Equal(3, only.Version);
        Assert.Null(found.Deactivation);
        Assert.Null(found.Full);
    }

    [Fact]
    public void Parse_NoWeeklySection_Throws()
    {
        var ex = Assert.Throws<NppesPageException>(() => NppesDownloadPage.Parse("<h2>Something else</h2>", PageUrl));
        Assert.Contains("Weekly Incremental", ex.Message);
    }

    [Fact]
    public void Parse_UnexpectedWeeklyFileName_Throws()
    {
        const string html = "<h2>Weekly Incremental NPI Files Version 2</h2><a href='./surprise.zip'>x</a>";
        Assert.Throws<NppesPageException>(() => NppesDownloadPage.Parse(html, PageUrl));
    }

    [Fact]
    public void PlanWeekly_NextWeekIsOffered_ReturnsOnlyNewerFilesOldestFirst()
    {
        var weekly = new[] { Week("20260921", "20260927"), Week("20260907", "20260913"), Week("20260914", "20260920") };

        var (pending, gap) = NppesUpdater.PlanWeekly(weekly, new DateOnly(2026, 9, 13));

        Assert.Null(gap);
        Assert.Equal(["w20260914_20260920.zip", "w20260921_20260927.zip"], pending.Select(x => x.ZipName));
    }

    [Fact]
    public void PlanWeekly_UpToDate_ReturnsNothing()
    {
        var (pending, gap) = NppesUpdater.PlanWeekly([Week("20260914", "20260920")], new DateOnly(2026, 9, 20));

        Assert.Null(gap);
        Assert.Empty(pending);
    }

    [Fact]
    public void PlanWeekly_DatabaseDateInsideAWeek_ReappliesThatWeek()
    {
        // Re-applying a week is harmless (unchanged rows are skipped by hash) and never misses a change.
        var (pending, gap) = NppesUpdater.PlanWeekly([Week("20260914", "20260920")], new DateOnly(2026, 9, 16));

        Assert.Null(gap);
        Assert.Single(pending);
    }

    [Fact]
    public void PlanWeekly_FirstOfferedWeekStartsLate_IsAGap()
    {
        // The database is at May; CMS only lists September weeks.
        var (pending, gap) = NppesUpdater.PlanWeekly([Week("20260907", "20260913")], new DateOnly(2026, 5, 10));

        Assert.Empty(pending);
        Assert.NotNull(gap);
        Assert.Contains("2026-05-11", gap);
        Assert.Contains("2026-09-06", gap);
    }

    [Fact]
    public void PlanWeekly_HoleBetweenTwoOfferedWeeks_IsAGap()
    {
        var (_, gap) = NppesUpdater.PlanWeekly([Week("20260907", "20260913"), Week("20260921", "20260927")], new DateOnly(2026, 9, 6));

        Assert.NotNull(gap);
        Assert.Contains("2026-09-14", gap);
    }

    [Fact]
    public void PlanWeekly_NoHistory_PlansNothing()
    {
        var (pending, gap) = NppesUpdater.PlanWeekly([Week("20260907", "20260913")], null);

        Assert.Empty(pending);
        Assert.Null(gap);
    }

    [Fact]
    public void ComputeHistory_UsesLatestCompleteDataRunAndLatestDeactivationReport()
    {
        var history = NppesUpdater.ComputeHistory(
        [
            ("npidata_pfile_20050523-20260510.csv", null),
            ("npidata_pfile_20260907-20260913.csv", null),
            ("npidata_pfile_20260914-20260920.csv", "Stopped early at byte offset 5 (row 1)."), // partial: does not count
            ("NPPES Deactivated NPI Report 20260814.xlsx", null),
            ("NPPES Deactivated NPI Report 20260914.xlsx", null),
            ("nucc_taxonomy_250.csv", null),
        ]);

        Assert.Equal(new DateOnly(2026, 9, 13), history.AppliedThrough);
        Assert.Equal(new DateOnly(2026, 9, 14), history.DeactivationAsOf);
    }

    [Fact]
    public void ComputeHistory_NoRuns_IsEmpty()
    {
        var history = NppesUpdater.ComputeHistory([]);

        Assert.Null(history.AppliedThrough);
        Assert.Null(history.DeactivationAsOf);
    }
}
