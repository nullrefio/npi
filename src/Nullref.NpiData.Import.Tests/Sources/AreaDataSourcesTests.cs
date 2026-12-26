using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>The Census ACS, CBSA delineation and BLS wage sources and the provider supply recompute (plan W7) against sample files and a real database.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class AreaDataSourcesTests
{
    private static string SamplePath(string name) => Path.Combine(AppContext.BaseDirectory, "Samples", name);

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static async Task ClearArea()
    {
        await Scalar("WITH a AS (DELETE FROM public.area_demographics RETURNING 1), b AS (DELETE FROM public.county_cbsa RETURNING 1), c AS (DELETE FROM public.occupation_wage RETURNING 1), d AS (DELETE FROM public.area_provider_supply RETURNING 1), e AS (DELETE FROM public.zip_county RETURNING 1), f AS (DELETE FROM public.taxonomy RETURNING 1) SELECT 0");
    }

    private static Task<SnapshotImportResult> Import(ISnapshotImportSource source, string sample, int? dataYear = null) =>
        new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System)
            .Run(source, new SnapshotImportOptions { File = SamplePath(sample), SourceDataYear = dataYear });

    [Fact]
    public void Registry_KnowsTheSourcesAndTheirKinds()
    {
        Assert.Same(CensusAcsSource.Instance, SourceRegistry.Find("CensusAcs"));
        Assert.Same(CensusCbsaDelineationSource.Instance, SourceRegistry.Find("censuscbsadelineation"));
        Assert.Same(BlsOewsSource.Instance, SourceRegistry.Find("BlsOews"));
        Assert.Equal(45, (int)ImportFileKindConstants.CensusAcs);
        Assert.Equal(46, (int)ImportFileKindConstants.CensusCbsaDelineation);
        Assert.Equal(47, (int)ImportFileKindConstants.BlsOews);
        Assert.Null(CensusAcsSource.Instance.MatchTable);
        Assert.Null(CensusCbsaDelineationSource.Instance.MatchTable);
        Assert.Null(BlsOewsSource.Instance.MatchTable);
        Assert.True(CensusAcsSource.Instance.RequiresDataYear);
        Assert.True(BlsOewsSource.Instance.RequiresDataYear);
        Assert.Contains("CensusAcs", RefreshPlanner.Order);
        Assert.Contains("CensusCbsaDelineation", RefreshPlanner.Order);
        Assert.Contains("BlsOews", RefreshPlanner.Order);
    }

    [Fact]
    public void Acs_ReadsTheSevenVariablesOnly_AndTheyAreInTheCensusProfile()
    {
        Assert.Equal(7, CensusAcsSource.Variables.Length);
        Assert.All(CensusAcsSource.Variables, v => Assert.Matches("^DP0[235]_[0-9]{4}P?E$", v));
    }

    [PostgresFact]
    public async Task Acs_StoresOneRowPerPlace_NegativeCodesBecomeNull()
    {
        await ClearArea();
        var result = await Import(CensusAcsSource.Instance, "census-acs-sample.csv", 2023);

        // 11 rows: a state row and a four digit ZCTA are rejected, a county with no figure at all is skipped, the repeated ZCTA collapses
        Assert.True(result.Finished);
        Assert.Equal(11, result.RowsRead);
        Assert.Equal(2, result.Rejected);
        Assert.Equal(1, result.Counters["no_figures"]);
        Assert.Equal(15, result.Counters["unavailable_values"]);
        Assert.Equal(7, await Scalar("SELECT count(*) FROM public.area_demographics"));
        Assert.Equal(7, await Scalar("SELECT count(*) FROM public.area_demographics WHERE survey_year = 2023"));
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.area_demographics WHERE geography_type = 2"));

        // sentinels are null, real numbers are kept with their decimals
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.area_demographics WHERE geography_code = '02105' AND median_household_income IS NULL AND percent_uninsured IS NULL AND population = 2312 AND percent_with_disability = 9.2"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.area_demographics WHERE geography_type = 2 AND geography_code = '13121' AND population = 1066710 AND median_age = 35.9 AND percent65plus = 12.4 AND median_household_income = 87000 AND percent_uninsured = 10.3 AND percent_non_english_at_home = 17.1"));
        // a population of zero is a figure; the county that is all sentinels is not stored
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.area_demographics WHERE geography_type = 1 AND geography_code = '12345' AND population = 0"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.area_demographics WHERE geography_code = '15005'"));
        // the same ZCTA twice: the larger population wins
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.area_demographics WHERE geography_type = 1 AND geography_code = '57401' AND population = 30112"));

        // a second load replaces, it never adds
        await Import(CensusAcsSource.Instance, "census-acs-sample.csv", 2023);
        Assert.Equal(7, await Scalar("SELECT count(*) FROM public.area_demographics"));
    }

    [PostgresFact]
    public async Task Acs_NeedsADataYear()
    {
        await ClearArea();
        await Assert.ThrowsAsync<SourceFormatException>(() => Import(CensusAcsSource.Instance, "census-acs-sample.csv"));
    }

    [PostgresFact]
    public async Task Cbsa_OneAreaPerCounty_CentralListingWins()
    {
        await ClearArea();
        var result = await Import(CensusCbsaDelineationSource.Instance, "census-cbsa-sample.csv");

        // 18 rows: one has no FIPS code (skipped), one has an unknown area type (rejected)
        Assert.True(result.Finished);
        Assert.Equal(18, result.RowsRead);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(1, result.Counters["no_county"]);
        Assert.Equal(15, await Scalar("SELECT count(*) FROM public.county_cbsa"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.county_cbsa WHERE county_fips = '13013' AND cbsa_code = '12060' AND metro_type = 1 AND cbsa_title = 'Atlanta-Sandy Springs-Roswell, GA'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.county_cbsa WHERE county_fips = '46045' AND cbsa_code = '10100' AND metro_type = 2"));
        // Brown County, SD is listed centrally under 10100 and as outlying under 10140: the central one is kept
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.county_cbsa WHERE county_fips = '46013' AND cbsa_code = '10100'"));
        // the metropolitan division and combined area columns are not read
        Assert.DoesNotContain("Metropolitan Division Title", CensusCbsaDelineationSource.Instance.Columns.Mapped);
        Assert.DoesNotContain("CSA Title", CensusCbsaDelineationSource.Instance.Columns.Mapped);
    }

    [PostgresFact]
    public async Task Oews_KeepsHealthOccupationsInMetroAndNonmetroAreas_SuppressedFiguresAreNull()
    {
        await ClearArea();
        var result = await Import(BlsOewsSource.Instance, "bls-oews-sample.csv", 2024);

        // 11 rows: the state row, the manufacturing row, the major group row and the non-health row are skipped; the row with employment 'x' is rejected
        Assert.True(result.Finished);
        Assert.Equal(11, result.RowsRead);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(1, result.Counters["not_metro_or_nonmetro_area"]);
        Assert.Equal(1, result.Counters["not_cross_industry"]);
        Assert.Equal(1, result.Counters["not_detailed_occupation"]);
        Assert.Equal(1, result.Counters["not_health_occupation"]);
        Assert.Equal(6, await Scalar("SELECT count(*) FROM public.occupation_wage"));
        Assert.Equal(6, await Scalar("SELECT count(*) FROM public.occupation_wage WHERE year = 2024"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.occupation_wage WHERE area_code = '12060' AND soc_code = '29-1171' AND employment = 9120 AND hourly_median = 58.74 AND annual_p10 = 98200 AND annual_median = 122180 AND annual_p90 = 163400"));
        // BLS caps the top of the scale with '#' and hides small cells with '*': both are null, never a number
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.occupation_wage WHERE soc_code = '29-1216' AND hourly_median IS NULL AND annual_p10 IS NULL AND annual_median IS NULL AND annual_p90 IS NULL AND employment = 1850"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.occupation_wage WHERE area_code = '0100001' AND soc_code = '29-1171' AND employment IS NULL AND annual_median IS NULL"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.occupation_wage WHERE substr(soc_code, 1, 3) NOT IN ('29-', '31-')"));
    }

    [PostgresFact]
    public async Task Supply_CountsActiveIndividualsByPrimaryTaxonomyGroupAndCountyZip_AndDividesByPopulation()
    {
        await ClearArea();
        await Scalar("WITH apc AS (DELETE FROM public.provider_change RETURNING 1), a0 AS (DELETE FROM public.provider_clinician_profile RETURNING 1), a1 AS (DELETE FROM public.provider_group_affiliation RETURNING 1), a2 AS (DELETE FROM public.provider_facility_affiliation RETURNING 1), a3 AS (DELETE FROM public.provider_exclusion RETURNING 1), a4 AS (DELETE FROM public.provider_medicare_enrollment RETURNING 1), a5 AS (DELETE FROM public.provider_order_referring RETURNING 1), a6 AS (DELETE FROM public.provider_opt_out RETURNING 1), a7 AS (DELETE FROM public.provider_revocation RETURNING 1), a8 AS (DELETE FROM public.provider_practice_summary RETURNING 1), a9 AS (DELETE FROM public.provider_part_d_summary RETURNING 1), a10 AS (DELETE FROM public.provider_top_service RETURNING 1), aip AS (DELETE FROM public.provider_industry_payment RETURNING 1), a AS (DELETE FROM public.provider_taxonomy RETURNING 1), bpn AS (DELETE FROM public.provider_medicare_pending RETURNING 1), brv AS (DELETE FROM public.provider_revalidation_due RETURNING 1), samx AS (DELETE FROM public.provider_sam_exclusion RETURNING 1), stmx AS (DELETE FROM public.provider_state_medicaid_exclusion RETURNING 1), plx AS (DELETE FROM public.provider_practice_location RETURNING 1), onx AS (DELETE FROM public.provider_other_name RETURNING 1), epx AS (DELETE FROM public.provider_endpoint RETURNING 1), otpx AS (DELETE FROM public.provider_otp_enrollment RETURNING 1), mipsx AS (DELETE FROM public.provider_mips_score RETURNING 1), b AS (DELETE FROM public.provider RETURNING 1), c AS (DELETE FROM public.import_run_error RETURNING 1), d AS (DELETE FROM public.import_run RETURNING 1) SELECT 0");
        await new NppesImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(new ImportOptions { File = Sample.Path });

        await Scalar("INSERT INTO public.taxonomy (id, code, \"grouping\", classification, specialization, display_name, section, created_by, created_timestamp, modified_by, modified_timestamp) VALUES (gen_random_uuid(), '207Q00000X', 'Allopathic & Osteopathic Physicians', 'Family Medicine', NULL, 'Family Medicine', 'Individual', 'test', now(), 'test', now()), (gen_random_uuid(), '207RC0000X', 'Allopathic & Osteopathic Physicians', 'Internal Medicine', 'Cardiovascular Disease', 'Cardiovascular Disease', 'Individual', 'test', now(), 'test', now()) RETURNING 1");
        await Scalar("INSERT INTO public.zip_county (id, zip5, county_fips, county_name, area_share, created_by, created_timestamp, modified_by, modified_timestamp) VALUES (gen_random_uuid(), '30342', '13121', 'Fulton County', 0.9, 'test', now(), 'test', now()) RETURNING 1");
        await Import(CensusAcsSource.Instance, "census-acs-sample.csv", 2023);

        // the same count worked out independently of the code under test
        var expected = await Scalar("SELECT count(*) FROM public.provider p JOIN public.provider_taxonomy t ON t.provider_id = p.id AND t.is_primary WHERE p.entity_type = 1 AND p.practice_postal_code5 = '30342' AND t.taxonomy_code = '207Q00000X' AND (p.deactivation_date IS NULL OR p.reactivation_date > p.deactivation_date)");
        Assert.True(expected > 0);

        // the ACS load already recomputed (it follows the county and population); do it again from the loaded data
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        var rows = await AreaSupply.Recompute(connection, null, DateTime.UtcNow, CancellationToken.None);

        Assert.Equal(1, rows);
        Assert.Equal(expected, await Scalar("SELECT provider_count FROM public.area_provider_supply WHERE county_fips = '13121' AND taxonomy_group = 'Primary care'"));
        var per100k = Math.Round(expected * 100000m / 1066710m, 2);
        Assert.Equal((long)(per100k * 100), await Scalar("SELECT (per100k * 100)::bigint FROM public.area_provider_supply WHERE county_fips = '13121'"));

        // a county without a population has the count and no rate
        await Scalar("WITH a AS (DELETE FROM public.area_demographics RETURNING 1) SELECT 0");
        await AreaSupply.Recompute(connection, null, DateTime.UtcNow, CancellationToken.None);
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.area_provider_supply WHERE county_fips = '13121' AND per100k IS NULL AND provider_count > 0"));

        // organizations and deactivated providers are never counted
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.area_provider_supply s WHERE s.county_fips <> '13121'"));
    }

    [PostgresFact]
    public async Task Supply_AFullAcsOrZipCountyLoadRecomputesIt()
    {
        await ClearArea();
        await Scalar("INSERT INTO public.area_provider_supply (id, county_fips, taxonomy_group, provider_count, per100k, computed_timestamp, created_by, created_timestamp, modified_by, modified_timestamp) VALUES (gen_random_uuid(), '99999', 'Primary care', 5, NULL, now(), 'test', now(), 'test', now()) RETURNING 1");
        await Import(CensusAcsSource.Instance, "census-acs-sample.csv", 2023);
        // the stale row is gone: the recompute replaced the whole table
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.area_provider_supply WHERE county_fips = '99999'"));
    }
}
