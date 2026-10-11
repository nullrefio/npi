using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests;

/// <summary>The checked-in taxonomy group and occupation maps, and the Census API file writer (plan W7).</summary>
public class AreaMapsTests
{
    [Theory]
    [InlineData("Family Medicine", null, TaxonomyGroups.PrimaryCare)]
    [InlineData("Family Medicine", "", TaxonomyGroups.PrimaryCare)]
    [InlineData("internal medicine", null, TaxonomyGroups.PrimaryCare)]
    [InlineData("Nurse Practitioner", "Psychiatric/Mental Health", TaxonomyGroups.NursePractitioners)]
    [InlineData("Psychiatry & Neurology", "Psychiatry", TaxonomyGroups.Psychiatry)]
    [InlineData("Social Worker", "Clinical", TaxonomyGroups.Psychiatry)]
    public void Group_IsFoundByClassificationAndSpecialization(string classification, string? specialization, string expected) =>
        Assert.Equal(expected, TaxonomyGroups.Find(classification, specialization));

    [Theory]
    [InlineData("Internal Medicine", "Cardiovascular Disease")]
    [InlineData("Psychiatry & Neurology", "Neurology")]
    [InlineData("Social Worker", "School")]
    [InlineData("Chiropractor", null)]
    [InlineData(null, null)]
    [InlineData("", "Psychiatry")]
    public void Group_IsNullWhenTheTaxonomyIsInNone(string? classification, string? specialization) =>
        Assert.Null(TaxonomyGroups.Find(classification, specialization));

    [Fact]
    public void Groups_EveryEntryBelongsToAListedGroup_AndEveryGroupHasAnEntry()
    {
        Assert.All(TaxonomyGroups.Entries, x => Assert.Contains(x.Group, TaxonomyGroups.All));
        Assert.All(TaxonomyGroups.All, g => Assert.Contains(TaxonomyGroups.Entries, x => x.Group == g));
        Assert.All(TaxonomyGroups.All, g => Assert.True(g.Length <= 50, "area_provider_supply.taxonomy_group is 50 characters"));
        Assert.Equal(TaxonomyGroups.All.Count, TaxonomyGroups.All.Distinct().Count());
    }

    [Theory]
    [InlineData("Nurse Practitioner", "Family", "29-1171")]
    [InlineData("Physical Therapist", "Orthopedic", "29-1123")]
    [InlineData("Family Medicine", null, "29-1215")]
    [InlineData("Psychiatry & Neurology", "Psychiatry", "29-1223")]
    [InlineData("Psychiatry & Neurology", "Neurology", "29-1217")]
    [InlineData("Internal Medicine", "Cardiovascular Disease", "29-1212")]
    [InlineData("Radiologic Technologist", null, "29-2034")]
    public void Occupation_IsFoundByClassificationAndSpecialization(string classification, string? specialization, string soc) =>
        Assert.Equal(soc, TaxonomyOccupations.Find(classification, specialization)?.SocCode);

    [Theory]
    [InlineData("Internal Medicine", "Nephrology")]
    [InlineData("Family Medicine", "Geriatric Medicine")]
    [InlineData("Chiropractic", null)]
    [InlineData(null, null)]
    public void Occupation_IsNullWhenThereIsNoWageLine(string? classification, string? specialization) =>
        Assert.Null(TaxonomyOccupations.Find(classification, specialization));

    [Fact]
    public void Occupations_AreInTheHealthSocGroups_WithUniqueClassificationAndSpecialization()
    {
        Assert.All(TaxonomyOccupations.All, x => Assert.Matches("^(29|31)-[0-9]{4}$", x.SocCode));
        Assert.Equal(TaxonomyOccupations.All.Count, TaxonomyOccupations.All.Select(x => (x.Classification, x.Specialization)).Distinct().Count());
    }

    [Fact]
    public async Task AcsFetcher_WritesCountyAndZctaRows_WithTheCodeBuiltFromTheApiColumns()
    {
        var variables = string.Join(',', CensusAcsSource.Variables.Select(x => $"\"{x}\""));
        var county = $"[[\"NAME\",{variables},\"state\",\"county\"],[\"Fulton County, Georgia\",\"1066710\",\"35.9\",\"12.4\",\"87000\",\"10.3\",\"9.4\",\"17.1\",\"13\",\"121\"],[\"Kalawao County, Hawaii\",\"82\",\"-666666666\",null,\"-666666666\",\"-666666666\",\"-666666666\",\"-666666666\",\"15\",\"005\"]]";
        var zcta = $"[[\"NAME\",{variables},\"zip code tabulation area\"],[\"ZCTA5 30303\",\"9817\",\"32.5\",\"8.1\",\"41200\",\"14.2\",\"12.3\",\"22.4\",\"30303\"]]";

        var writer = new StringWriter();
        Assert.Equal(2, await AcsFetcher.WriteCsv(county, "county", writer));
        Assert.Equal(1, await AcsFetcher.WriteCsv(zcta, "zcta", writer));

        var lines = writer.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("county,13121,\"Fulton County, Georgia\",1066710,35.9,12.4,87000,10.3,9.4,17.1", lines[0]);
        Assert.Equal("county,15005,\"Kalawao County, Hawaii\",82,-666666666,,-666666666,-666666666,-666666666,-666666666", lines[1]);
        Assert.Equal("zcta,30303,\"ZCTA5 30303\",9817,32.5,8.1,41200,14.2,12.3,22.4", lines[2]);
    }

    [Fact]
    public async Task AcsFetcher_RefusesAnAnswerWithoutRowsOrColumns()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => AcsFetcher.WriteCsv("[[\"NAME\"]]", "county", new StringWriter()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => AcsFetcher.WriteCsv("[[\"NAME\"],[\"x\"]]", "county", new StringWriter()));
    }

    [Fact]
    public void AcsFetcher_TheUrlCarriesTheKeyEscaped_AndTheHeaderOfTheFileMatchesTheSource()
    {
        var url = AcsFetcher.Url(2023, "county", "a b&c");
        Assert.StartsWith("https://api.census.gov/data/2023/acs/acs5/profile?get=NAME,DP05_0001E,", url, StringComparison.Ordinal);
        Assert.EndsWith("&for=county:*&key=a%20b%26c", url, StringComparison.Ordinal);
        Assert.Equal(new[] { "geo_type", "geo_code", "name" }.Concat(CensusAcsSource.Variables), CensusAcsSource.Instance.Columns.Expected);
    }
}
