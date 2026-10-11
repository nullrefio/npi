using Microsoft.Extensions.Configuration;
using Nullref.NpiData.DataStorage.Ops;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The <c>SourceCadence</c> setting and the freshness rules behind the health check and the daily alert (plan W1.2, W1.3).</summary>
public class SourceCadenceTests
{
    private static readonly DateTime Now = new(2026, 10, 11, 12, 0, 0, DateTimeKind.Utc);

    private static SourceCadenceSettings Settings(params (string, string)[] entries)
        => SourceCadenceSettings.Parse(entries.ToDictionary(x => x.Item1, x => x.Item2));

    private static Dictionary<ImportFileKindConstants, DateTime> Loaded(params (ImportFileKindConstants, DateTime)[] entries)
        => entries.ToDictionary(x => x.Item1, x => x.Item2);

    [Theory]
    [InlineData("35d", 35 * 24)]
    [InlineData("8D", 8 * 24)]
    [InlineData("36h", 36)]
    [InlineData(" 10 d ", 10 * 24)]
    public void TryParseCadence_ReadsDaysAndHours(string text, int hours)
    {
        Assert.True(SourceCadenceSettings.TryParseCadence(text, out var cadence));
        Assert.Equal(TimeSpan.FromHours(hours), cadence);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("35")]
    [InlineData("d")]
    [InlineData("0d")]
    [InlineData("-3d")]
    [InlineData("3w")]
    [InlineData("1.5d")]
    [InlineData("999999d")]
    public void TryParseCadence_RefusesAnythingElse(string? text)
    {
        Assert.False(SourceCadenceSettings.TryParseCadence(text, out _));
    }

    [Fact]
    public void Parse_UnknownSourceName_FailsNamingIt()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => Settings(("OigLiee", "35d")));

        Assert.Contains("SourceCadence:OigLiee", ex.Message);
    }

    [Fact]
    public void Parse_BadCadence_FailsNamingTheSourceAndTheValue()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => Settings(("OigLeie", "monthly")));

        Assert.Contains("SourceCadence:OigLeie", ex.Message);
        Assert.Contains("monthly", ex.Message);
    }

    [Theory]
    [InlineData("Unknown")]
    [InlineData("999")]
    public void Parse_NotARealSource_Fails(string name)
    {
        Assert.Throws<InvalidOperationException>(() => Settings((name, "35d")));
    }

    [Fact]
    public void Parse_Off_SwitchesMonitoringOff_AndNamesMatchWithoutCase()
    {
        var settings = Settings(("oigleie", "35d"), ("HrsaHpsa", "off"));

        Assert.Equal(TimeSpan.FromDays(35), Assert.Single(settings.Cadences).Value);
        Assert.True(settings.Cadences.ContainsKey(ImportFileKindConstants.OigLeie));
    }

    [Fact]
    public void Evaluate_WithinTheCadence_IsFresh_AndPastItIsStale()
    {
        var settings = Settings(("OigLeie", "35d"), ("HrsaHpsa", "8d"));
        var loaded = Loaded((ImportFileKindConstants.OigLeie, Now.AddDays(-34)), (ImportFileKindConstants.HrsaHpsa, Now.AddDays(-9)));

        var result = SourceFreshnessEvaluator.Evaluate(settings, loaded, Now);

        Assert.Equal(SourceFreshnessConstants.Stale, result.Single(x => x.Kind == ImportFileKindConstants.HrsaHpsa).State);
        var leie = result.Single(x => x.Kind == ImportFileKindConstants.OigLeie);
        Assert.Equal(SourceFreshnessConstants.Fresh, leie.State);
        Assert.Equal(Now.AddDays(1), leie.DueBy);
    }

    [Fact]
    public void Evaluate_ExactlyAtTheDueTime_IsStillFresh()
    {
        var result = SourceFreshnessEvaluator.Evaluate(Settings(("OigLeie", "35d")), Loaded((ImportFileKindConstants.OigLeie, Now.AddDays(-35))), Now);

        Assert.Equal(SourceFreshnessConstants.Fresh, Assert.Single(result).State);
    }

    [Fact]
    public void Evaluate_NeverLoaded_IsMissing()
    {
        var result = SourceFreshnessEvaluator.Evaluate(Settings(("OigLeie", "35d")), Loaded(), Now);

        var leie = Assert.Single(result);
        Assert.Equal(SourceFreshnessConstants.Missing, leie.State);
        Assert.Null(leie.LastSucceeded);
        Assert.Null(leie.DueBy);
    }

    [Fact]
    public void Evaluate_ASourceNobodyConfiguredIsNotReported()
    {
        var result = SourceFreshnessEvaluator.Evaluate(Settings(("OigLeie", "35d")), Loaded((ImportFileKindConstants.CmsClinicians, Now.AddDays(-400))), Now);

        Assert.Equal(ImportFileKindConstants.OigLeie, Assert.Single(result).Kind);
    }

    [Fact]
    public void Evaluate_AWeeklyNppesLoadKeepsTheFullFileFresh()
    {
        var settings = Settings(("NppesFull", "35d"), ("NppesWeekly", "10d"));
        var loaded = Loaded((ImportFileKindConstants.NppesFull, Now.AddDays(-200)), (ImportFileKindConstants.NppesWeekly, Now.AddDays(-3)));

        var result = SourceFreshnessEvaluator.Evaluate(settings, loaded, Now);

        Assert.All(result, x => Assert.Equal(SourceFreshnessConstants.Fresh, x.State));
        Assert.Equal(Now.AddDays(-3), result.Single(x => x.Kind == ImportFileKindConstants.NppesFull).LastSucceeded);
    }

    [Fact]
    public void Evaluate_AFullLoadDoesNotKeepTheWeeklyFresh()
    {
        var settings = Settings(("NppesWeekly", "10d"));
        var loaded = Loaded((ImportFileKindConstants.NppesFull, Now.AddDays(-1)));

        Assert.Equal(SourceFreshnessConstants.Missing, Assert.Single(SourceFreshnessEvaluator.Evaluate(settings, loaded, Now)).State);
    }

    [Fact]
    public void Overall_DatabaseDown_IsUnhealthy_EvenWithNoSources()
    {
        Assert.Equal(HealthStatusConstants.Unhealthy, SourceFreshnessEvaluator.Overall(false, []));
    }

    [Fact]
    public void Overall_AllFreshOrNoSources_IsHealthy()
    {
        Assert.Equal(HealthStatusConstants.Healthy, SourceFreshnessEvaluator.Overall(true, []));
        var fresh = SourceFreshnessEvaluator.Evaluate(Settings(("OigLeie", "35d")), Loaded((ImportFileKindConstants.OigLeie, Now.AddDays(-1))), Now);
        Assert.Equal(HealthStatusConstants.Healthy, SourceFreshnessEvaluator.Overall(true, fresh));
    }

    [Fact]
    public void Overall_AStaleOrMissingSource_IsDegraded()
    {
        var stale = SourceFreshnessEvaluator.Evaluate(Settings(("OigLeie", "35d")), Loaded((ImportFileKindConstants.OigLeie, Now.AddDays(-40))), Now);
        var missing = SourceFreshnessEvaluator.Evaluate(Settings(("OigLeie", "35d")), Loaded(), Now);

        Assert.Equal(HealthStatusConstants.Degraded, SourceFreshnessEvaluator.Overall(true, stale));
        Assert.Equal(HealthStatusConstants.Degraded, SourceFreshnessEvaluator.Overall(true, missing));
    }

    [Theory]
    [InlineData(0, true)]    // the day it became stale
    [InlineData(0.9, true)]
    [InlineData(1, false)]
    [InlineData(3, false)]
    [InlineData(7, true)]    // a weekly reminder while it stays stale
    [InlineData(8, false)]
    [InlineData(14, true)]
    public void ShouldAlert_OnTheDayItWentStale_ThenWeekly(double daysPastDue, bool expected)
    {
        var source = new SourceFreshness(ImportFileKindConstants.OigLeie, TimeSpan.FromDays(35), Now.AddDays(-35 - daysPastDue), Now.AddDays(-daysPastDue), SourceFreshnessConstants.Stale);

        Assert.Equal(expected, SourceFreshnessEvaluator.ShouldAlert(source, Now));
    }

    [Fact]
    public void ShouldAlert_NeverForAFreshOrMissingSource()
    {
        var fresh = new SourceFreshness(ImportFileKindConstants.OigLeie, TimeSpan.FromDays(35), Now, Now.AddDays(35), SourceFreshnessConstants.Fresh);
        var missing = new SourceFreshness(ImportFileKindConstants.OigLeie, TimeSpan.FromDays(35), null, null, SourceFreshnessConstants.Missing);

        Assert.False(SourceFreshnessEvaluator.ShouldAlert(fresh, Now));
        Assert.False(SourceFreshnessEvaluator.ShouldAlert(missing, Now));
    }

    [Fact]
    public void From_ReadsTheConfigurationSection()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["SourceCadence:OigLeie"] = "35d", ["SourceCadence:HrsaHpsa"] = "off" })
            .Build();

        var settings = SourceCadenceSettings.From(configuration);

        Assert.Equal(TimeSpan.FromDays(35), Assert.Single(settings.Cadences).Value);
    }

    [Fact]
    public void From_NoSection_MonitorsNothing()
    {
        var settings = SourceCadenceSettings.From(new ConfigurationBuilder().Build());

        Assert.Empty(settings.Cadences);
    }
}
