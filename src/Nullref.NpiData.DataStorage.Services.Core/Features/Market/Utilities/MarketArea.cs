using Nullref.NpiData.DataStorage.Services.Core.Features.Market.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Market.Utilities;

/// <summary>The census facts of one county that the brief averages over an area.</summary>
internal sealed record CountyFacts(string Fips, int Population, int SurveyYear, decimal? Percent65Plus, decimal? PercentUninsured, int? MedianHouseholdIncome);

/// <summary>The source line each brief section carries (the website shows it next to the figure).</summary>
internal static class MarketSources
{
    public const string Supply = "NPPES (computed) and Census ACS";
    public const string Age = "CMS Doctors and Clinicians (Medicare billers only)";
    public const string Pipeline = "NPPES enumeration dates";
    public const string Demand = "Census ACS; HRSA shortage and underserved areas and health center sites";
    public const string Pay = "BLS OEWS (metro areas)";
    public const string Medicare = "CMS Provider Utilization";
    public const string Billing = "CMS PPEF reassignments";
    public const string Metric = "NPPES (computed), CMS Doctors and Clinicians and Census ACS";
    public const string Signals = "NPPES, state license files and CMS PPEF (recruiter signals)";
}

/// <summary>
/// An area of a brief: the country, a state (a county FIPS prefix), a metro area (its counties) or one county. <see cref="MetroCode"/> is the CBSA code to read BLS pay under:
/// only a metropolitan area has one.
/// </summary>
internal sealed record MarketArea(string Level, string? Code, string Name, string? State, IReadOnlyList<string>? Counties, string? StatePrefix, string? MetroCode)
{
    /// <summary>Whether a county belongs to the area.</summary>
    public bool Contains(string countyFips) =>
        Counties is not null ? Counties.Contains(countyFips, StringComparer.Ordinal) : StatePrefix is null || countyFips.StartsWith(StatePrefix, StringComparison.Ordinal);

    public bool Contains(CountyFacts county) => Contains(county.Fips);

    public MarketAreaModel ToModel(int countyCount) => new() { Level = Level, Code = Code, Name = Name, State = State, CountyCount = countyCount };
}
