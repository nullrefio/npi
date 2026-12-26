using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import;

namespace Nullref.NpiData.Import.Tests;

/// <summary>The landing page places (plan W9): the pure slug and split rules, and the recompute against a real database.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class LandingPlacesTests
{
    private static LandingPlaces.CityCounty Row(string state, string city, string? county, int count) => new(state, city, county, count);

    private static readonly Dictionary<string, string> Counties = new()
    {
        ["13121"] = "Fulton County", ["13089"] = "DeKalb County", ["29077"] = "Greene County", ["29047"] = "Clay County", ["47037"] = "Davidson County",
    };

    [Theory]
    [InlineData("Family Medicine", "family-medicine")]
    [InlineData("ST. LOUIS", "st-louis")]
    [InlineData("St. Mary's & Co", "st-marys-and-co")]
    [InlineData("  Winston--Salem ", "winston-salem")]
    [InlineData("O'FALLON", "ofallon")]
    [InlineData("", "")]
    [InlineData("***", "")]
    public void Slugs_AreLowercaseHyphenated(string text, string slug) => Assert.Equal(slug, Slugs.Make(text));

    [Fact]
    public void Slugs_ATaxonomyIsItsClassificationThenItsSpecialization()
    {
        Assert.Equal("internal-medicine-cardiovascular-disease", Slugs.ForTaxonomy("Internal Medicine", "Cardiovascular Disease"));
        Assert.Equal("family-medicine", Slugs.ForTaxonomy("Family Medicine", null));
        Assert.Equal("psychiatry-and-neurology-psychiatry", Slugs.ForTaxonomy("Psychiatry & Neurology", "Psychiatry"));
        Assert.True(Slugs.Make(new string('a', 300)).Length <= Slugs.MaxLength);
    }

    [Fact]
    public void States_CoverTheStatesAndTerritories_AndFindIgnoresCase()
    {
        Assert.Equal(56, UsStates.All.Count);
        Assert.Equal(UsStates.All.Count, UsStates.All.Select(x => x.Code).Distinct().Count());
        Assert.Equal(UsStates.All.Count, UsStates.All.Select(x => x.Fips).Distinct().Count());
        Assert.Equal("13", UsStates.Find("ga")!.Fips);
        Assert.Null(UsStates.Find("ZZ"));
        Assert.Null(UsStates.Find(null));
    }

    [Fact]
    public void Pages_OneCityThatSpansCountiesIsOnePage_WhenOneCountyHoldsMostOfIt()
    {
        // Atlanta: Fulton 80%, DeKalb 20% -> not split; the county shown is Fulton
        var pages = LandingPlaces.BuildPages([Row("GA", "ATLANTA", "13121", 800), Row("GA", "ATLANTA", "13089", 200), Row("GA", "ATLANTA", null, 10)], Counties);

        var page = Assert.Single(pages);
        Assert.Equal("atlanta", page.Slug);
        Assert.Equal("13121", page.CountyFips);
        Assert.False(page.Split);
        Assert.Equal(1010, page.Count);
    }

    [Fact]
    public void Pages_TwoCountiesWithARealShareEachBecomeTheirOwnPage_WithTheCountyInTheSlug()
    {
        var pages = LandingPlaces.BuildPages([Row("MO", "SPRINGFIELD", "29077", 600), Row("MO", "SPRINGFIELD", "29047", 300), Row("MO", "SPRINGFIELD", null, 5)], Counties);

        Assert.Equal(["springfield-greene-county", "springfield-clay-county"], pages.Select(x => x.Slug).ToList());
        Assert.All(pages, x => Assert.True(x.Split));
        Assert.Equal([600, 300], pages.Select(x => x.Count).ToList());
    }

    [Fact]
    public void Pages_ASmallSecondCounty_DoesNotSplit()
    {
        // 30% of 80 is 24 and the minimum is 25 providers
        var pages = LandingPlaces.BuildPages([Row("TN", "FRANKLIN", "47037", 56), Row("TN", "FRANKLIN", "13121", 24)], Counties);
        Assert.False(Assert.Single(pages).Split);
    }

    [Fact]
    public void Pages_TwoNamesWithTheSameSlugGetANumber_TheBiggestKeepsTheSimpleOne()
    {
        var pages = LandingPlaces.BuildPages([Row("MO", "ST LOUIS", "29077", 50), Row("MO", "ST. LOUIS", "29077", 500)], Counties);

        Assert.Equal(["st-louis", "st-louis-2"], pages.OrderByDescending(x => x.Count).Select(x => x.Slug).ToList());
        Assert.Equal("ST. LOUIS", pages.Single(x => x.Slug == "st-louis").City);
    }

    [Fact]
    public void Pages_SameNameInTwoStatesIsTwoPages_AndAnUnsluggableNameIsDropped()
    {
        var pages = LandingPlaces.BuildPages([Row("GA", "COLUMBUS", "13121", 40), Row("OH", "COLUMBUS", "29077", 90), Row("GA", "***", null, 99)], Counties);

        Assert.Equal(["columbus", "columbus"], pages.Select(x => x.Slug).ToList());
        Assert.Equal(["GA", "OH"], pages.Select(x => x.State).OrderBy(x => x, StringComparer.Ordinal).ToList());
    }

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    [PostgresFact]
    public async Task Recompute_CountsActiveIndividualsByPrimaryTaxonomyAndCity_FromTheThreshold()
    {
        await Scalar("WITH apc AS (DELETE FROM public.provider_change RETURNING 1), a0 AS (DELETE FROM public.provider_clinician_profile RETURNING 1), a1 AS (DELETE FROM public.provider_group_affiliation RETURNING 1), a2 AS (DELETE FROM public.provider_facility_affiliation RETURNING 1), a3 AS (DELETE FROM public.provider_exclusion RETURNING 1), a4 AS (DELETE FROM public.provider_medicare_enrollment RETURNING 1), a5 AS (DELETE FROM public.provider_order_referring RETURNING 1), a6 AS (DELETE FROM public.provider_opt_out RETURNING 1), a7 AS (DELETE FROM public.provider_revocation RETURNING 1), a8 AS (DELETE FROM public.provider_practice_summary RETURNING 1), a9 AS (DELETE FROM public.provider_part_d_summary RETURNING 1), a10 AS (DELETE FROM public.provider_top_service RETURNING 1), aip AS (DELETE FROM public.provider_industry_payment RETURNING 1), a AS (DELETE FROM public.provider_taxonomy RETURNING 1), bpn AS (DELETE FROM public.provider_medicare_pending RETURNING 1), brv AS (DELETE FROM public.provider_revalidation_due RETURNING 1), samx AS (DELETE FROM public.provider_sam_exclusion RETURNING 1), stmx AS (DELETE FROM public.provider_state_medicaid_exclusion RETURNING 1), plx AS (DELETE FROM public.provider_practice_location RETURNING 1), onx AS (DELETE FROM public.provider_other_name RETURNING 1), epx AS (DELETE FROM public.provider_endpoint RETURNING 1), otpx AS (DELETE FROM public.provider_otp_enrollment RETURNING 1), mipsx AS (DELETE FROM public.provider_mips_score RETURNING 1), b AS (DELETE FROM public.provider RETURNING 1), c AS (DELETE FROM public.import_run_error RETURNING 1), d AS (DELETE FROM public.import_run RETURNING 1), e AS (DELETE FROM public.zip_county RETURNING 1), f AS (DELETE FROM public.landing_city RETURNING 1), g AS (DELETE FROM public.landing_specialty_area RETURNING 1) SELECT 0");
        await new NppesImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(new ImportOptions { File = Sample.Path });
        await Scalar("INSERT INTO public.zip_county (id, zip5, county_fips, county_name, area_share, created_by, created_timestamp, modified_by, modified_timestamp) VALUES (gen_random_uuid(), '30342', '13121', 'Fulton County', 0.9, 'test', now(), 'test', now()) RETURNING 1");

        // put every individual of the sample in one city so the counts are big enough to pass the threshold, and give one a different state
        await Scalar("WITH u AS (UPDATE public.provider SET practice_city = 'Atlanta', practice_state = 'GA', practice_postal_code5 = '30342' WHERE entity_type = 1 RETURNING 1) SELECT 0");
        var individuals = await Scalar("SELECT count(*) FROM public.provider p WHERE p.entity_type = 1 AND (p.deactivation_date IS NULL OR p.reactivation_date > p.deactivation_date)");
        Assert.True(individuals >= LandingPlaces.IndexingThreshold, "the sample needs at least five active individuals");

        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        var (cities, rows) = await LandingPlaces.Recompute(connection, null, DateTime.UtcNow, CancellationToken.None);

        // the city text was lower-cased in the update; the page holds it upper case, as the search compares without case
        Assert.Equal(1, cities);
        Assert.Equal(individuals, await Scalar("SELECT provider_count FROM public.landing_city WHERE state = 'GA' AND city_slug = 'atlanta' AND city_name = 'ATLANTA' AND county_fips = '13121' AND NOT split_by_county"));

        // independent count per taxonomy for the state rows
        var expected = await Scalar("SELECT count(*) FROM (SELECT DISTINCT p.id, t.taxonomy_code FROM public.provider p JOIN public.provider_taxonomy t ON t.provider_id = p.id AND t.is_primary WHERE p.entity_type = 1 AND (p.deactivation_date IS NULL OR p.reactivation_date > p.deactivation_date)) x");
        Assert.Equal(expected, await Scalar("SELECT coalesce(sum(provider_count), 0) FROM public.landing_specialty_area WHERE city_slug = '' AND taxonomy_code <> ''"));
        // a city row is kept only from the threshold, and never exceeds the state row of its taxonomy
        Assert.Equal(0, await Scalar($"SELECT count(*) FROM public.landing_specialty_area WHERE city_slug <> '' AND provider_count < {LandingPlaces.IndexingThreshold}"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.landing_specialty_area c JOIN public.landing_specialty_area s ON s.taxonomy_code = c.taxonomy_code AND s.state = c.state AND s.city_slug = '' WHERE c.city_slug <> '' AND c.provider_count > s.provider_count"));
        Assert.True(rows > 0);

        // organizations and deactivated providers are not counted, and a second run replaces rather than adds
        var before = await Scalar("SELECT count(*) FROM public.landing_specialty_area");
        await LandingPlaces.Recompute(connection, null, DateTime.UtcNow, CancellationToken.None);
        Assert.Equal(before, await Scalar("SELECT count(*) FROM public.landing_specialty_area"));
    }
}
