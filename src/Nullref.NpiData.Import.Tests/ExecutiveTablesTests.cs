using Npgsql;
using Nullref.NpiData.Import;

namespace Nullref.NpiData.Import.Tests;

/// <summary>
/// The computed tables of the executive release (plan executive phase 1, G1) on a real database: billing organizations (resolved and dropped reassignments), the
/// market table (age bands across a year boundary with a fixed clock, the 90 and 365 day windows, deactivated providers left out) and the registrations per month
/// (deactivated providers counted, the 120 month window, foreign addresses only in the national rows). Each recompute replaces the table rather than adding to it.
/// </summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class ExecutiveTablesTests
{
    private const string Cardiology = "207RC0000X";
    private const string FamilyMedicine = "207Q00000X";
    private const string Fulton = "13121";

    private static readonly DateTime Now = new(2026, 10, 15, 12, 0, 0, DateTimeKind.Utc);

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static async Task<NpgsqlConnection> Open()
    {
        var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    /// <summary>Empties every table the scenario touches, children first.</summary>
    private static async Task Clear()
    {
        await Scalar("WITH x1 AS (DELETE FROM public.provider_billing_organization RETURNING 1), x2 AS (DELETE FROM public.market_supply RETURNING 1), x3 AS (DELETE FROM public.registration_month RETURNING 1), x4 AS (DELETE FROM public.medicare_reassignment RETURNING 1), x5 AS (DELETE FROM public.provider_medicare_enrollment RETURNING 1), x6 AS (DELETE FROM public.provider_clinician_profile RETURNING 1), x7 AS (DELETE FROM public.provider_taxonomy RETURNING 1), x8 AS (DELETE FROM public.zip_county RETURNING 1) SELECT 0");
        await Scalar("WITH apc AS (DELETE FROM public.provider_change RETURNING 1), a1 AS (DELETE FROM public.provider_group_affiliation RETURNING 1), a2 AS (DELETE FROM public.provider_facility_affiliation RETURNING 1), a3 AS (DELETE FROM public.provider_exclusion RETURNING 1), a5 AS (DELETE FROM public.provider_order_referring RETURNING 1), a6 AS (DELETE FROM public.provider_opt_out RETURNING 1), a7 AS (DELETE FROM public.provider_revocation RETURNING 1), a8 AS (DELETE FROM public.provider_practice_summary RETURNING 1), a9 AS (DELETE FROM public.provider_part_d_summary RETURNING 1), a10 AS (DELETE FROM public.provider_top_service RETURNING 1), aip AS (DELETE FROM public.provider_industry_payment RETURNING 1), bpn AS (DELETE FROM public.provider_medicare_pending RETURNING 1), brv AS (DELETE FROM public.provider_revalidation_due RETURNING 1), samx AS (DELETE FROM public.provider_sam_exclusion RETURNING 1), stmx AS (DELETE FROM public.provider_state_medicaid_exclusion RETURNING 1), plx AS (DELETE FROM public.provider_practice_location RETURNING 1), onx AS (DELETE FROM public.provider_other_name RETURNING 1), epx AS (DELETE FROM public.provider_endpoint RETURNING 1), otpx AS (DELETE FROM public.provider_otp_enrollment RETURNING 1), mipsx AS (DELETE FROM public.provider_mips_score RETURNING 1), b AS (DELETE FROM public.provider RETURNING 1) SELECT 0");
    }

    private sealed record Seed(string Npi, int EntityType, string? Taxonomy, string Enumerated, int? Graduation, string State = "GA", string Zip = "30342", string? Deactivated = null, string? Enrollment = null);

    private static async Task Load(IEnumerable<Seed> seeds)
    {
        var run = Guid.NewGuid();
        await Scalar($"INSERT INTO public.import_run (id, file_name, file_kind, file_size_bytes, started_timestamp, status, rows_read, inserted, updated, unchanged, rejected, created_timestamp, modified_timestamp, total_providers, individual_count, organization_count, unmatched) VALUES ('{run}', 'test', 1, 0, now(), 1, 0, 0, 0, 0, 0, now(), now(), 0, 0, 0, 0) RETURNING 1");
        await Scalar("INSERT INTO public.zip_county (id, zip5, county_fips, county_name, area_share, created_by, created_timestamp, modified_by, modified_timestamp) VALUES (gen_random_uuid(), '30342', '13121', 'Fulton County', 1, 't', now(), 't', now()) RETURNING 1");
        foreach (var s in seeds)
        {
            var id = Guid.NewGuid();
            var deactivated = s.Deactivated is null ? "NULL" : $"'{s.Deactivated}'";
            await Scalar($"INSERT INTO public.provider (id, npi, entity_type, sex, source_hash, last_import_run_id, created_timestamp, modified_timestamp, practice_state, practice_postal_code5, enumeration_date, deactivation_date) VALUES ('{id}', '{s.Npi}', {s.EntityType}, 0, 'h', '{run}', now(), now(), '{s.State}', '{s.Zip}', '{s.Enumerated}', {deactivated}) RETURNING 1");
            if (s.Taxonomy is not null)
            {
                await Scalar($"INSERT INTO public.provider_taxonomy (id, provider_id, slot, taxonomy_code, is_primary, created_timestamp, modified_timestamp) VALUES (gen_random_uuid(), '{id}', 1, '{s.Taxonomy}', true, now(), now()) RETURNING 1");
            }

            if (s.Graduation is not null)
            {
                await Scalar($"INSERT INTO public.provider_clinician_profile (id, provider_id, pac_id, graduation_year, accepts_medicare_assignment, created_timestamp, modified_timestamp) VALUES (gen_random_uuid(), '{id}', '{s.Npi}', {s.Graduation}, 0, now(), now()) RETURNING 1");
            }

            if (s.Enrollment is not null)
            {
                await Scalar($"INSERT INTO public.provider_medicare_enrollment (id, provider_id, enrollment_id, enrollment_state, created_timestamp, modified_timestamp) VALUES (gen_random_uuid(), '{id}', '{s.Enrollment}', 'GA', now(), now()) RETURNING 1");
            }
        }
    }

    private static Task Reassign(string giving, string receiving) =>
        Scalar($"INSERT INTO public.medicare_reassignment (id, individual_enrollment_id, receiving_enrollment_id, created_timestamp, modified_timestamp) VALUES (gen_random_uuid(), '{giving}', '{receiving}', now(), now()) RETURNING 1");

    private static readonly Seed[] Scenario =
    [
        new("1000000001", 1, FamilyMedicine, "2026-09-01", 2020, Enrollment: "I2020000001"),   // 6 years: 0-9; new in 90 days
        new("1000000002", 1, FamilyMedicine, "2026-01-10", 1996, Enrollment: "I2020000002"),   // 30 years: 30-39; new in 365 days only
        new("1000000003", 1, FamilyMedicine, "2010-03-05", 1986, Enrollment: "I2020000003"),   // 40 years; outside the registration window
        new("1000000004", 1, FamilyMedicine, "2026-10-10", null, Deactivated: "2026-10-11"),   // deactivated: not in the market, counted in registrations
        new("1000000005", 1, Cardiology, "2025-05-05", 2030, Enrollment: "I2020000005"),       // a future year is unknown
        new("1000000006", 1, FamilyMedicine, "2025-12-31", 2017),                              // 9 years on 2026-12-31, 10 on 2027-01-01
        new("1000000007", 1, null, "2026-08-01", 2000, Enrollment: "I2020000007"),             // no primary taxonomy: not in the market
        new("1000000008", 1, FamilyMedicine, "2026-07-01", 2000, State: "ZZ", Zip: "99999"),   // a foreign address: no county
        new("1000000101", 2, null, "2026-09-20", null, Enrollment: "O2020000001"),             // an organization
    ];

    private static async Task LoadScenario()
    {
        await Clear();
        await Load(Scenario);
        await Reassign("I2020000001", "O2020000001");   // kept
        await Reassign("I2020000002", "O2020000001");   // kept
        await Reassign("I2020000001", "O2020000001");   // the same pair again: dropped as a repeat
        await Reassign("I2020000003", "I2020000005");   // individual to individual: dropped
        await Reassign("I2020000007", "X9999999999");   // an unknown receiving enrollment
        await Reassign("X8888888888", "O2020000001");   // an unknown individual enrollment
        await Reassign("O2020000001", "O2020000001");   // given by an organization
    }

    [PostgresFact]
    public async Task BillingOrganizations_KeepsIndividualToOrganizationPairs_AndCountsEveryDroppedReason()
    {
        await LoadScenario();
        await using var connection = await Open();

        var result = await BillingOrganizations.Recompute(connection, null, Now, CancellationToken.None);

        Assert.Equal(new BillingOrganizations.Result(Reassignments: 7, Rows: 2, UnresolvedIndividual: 1, UnresolvedReceiving: 1, GivingIsOrganization: 1, ReceivingIsIndividual: 1, SamePair: 1), result);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_billing_organization b JOIN public.provider i ON i.id = b.provider_id AND i.entity_type = 1 JOIN public.provider o ON o.id = b.organization_provider_id AND o.entity_type = 2 WHERE o.npi = '1000000101'"));
        Assert.Equal("GA", await StringScalar("SELECT enrollment_state FROM public.provider_billing_organization LIMIT 1"));

        // a second run replaces the rows rather than adding to them
        await BillingOrganizations.Recompute(connection, null, Now, CancellationToken.None);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_billing_organization"));
    }

    private static async Task<string?> StringScalar(string sql)
    {
        await using var connection = await Open();
        await using var command = new NpgsqlCommand(sql, connection);
        return (string?)await command.ExecuteScalarAsync();
    }

    [PostgresFact]
    public async Task MarketSupply_CountsActiveIndividualsByPrimaryTaxonomy_WithBandsWindowsAndBilling()
    {
        await LoadScenario();
        await using var connection = await Open();
        await BillingOrganizations.Recompute(connection, null, Now, CancellationToken.None);

        var rows = await MarketSupplyCompute.Recompute(connection, null, Now, CancellationToken.None);

        // family medicine in Fulton: 1, 2, 3 and 6 (4 is deactivated, 7 has no taxonomy, 8 has no county); cardiology: 5
        Assert.Equal(2, rows);
        Assert.Equal(4, await Scalar($"SELECT provider_count FROM public.market_supply WHERE county_fips = '{Fulton}' AND taxonomy_code = '{FamilyMedicine}'"));
        Assert.Equal(4, await Scalar($"SELECT known_graduation_year_count FROM public.market_supply WHERE taxonomy_code = '{FamilyMedicine}'"));
        Assert.Equal(2, await Scalar($"SELECT years0to9 FROM public.market_supply WHERE taxonomy_code = '{FamilyMedicine}'"));       // 2020 and 2017 (9 years on 2026-10-15)
        Assert.Equal(0, await Scalar($"SELECT years10to19 FROM public.market_supply WHERE taxonomy_code = '{FamilyMedicine}'"));
        Assert.Equal(1, await Scalar($"SELECT years30to39 FROM public.market_supply WHERE taxonomy_code = '{FamilyMedicine}'"));     // 1996
        Assert.Equal(1, await Scalar($"SELECT years40plus FROM public.market_supply WHERE taxonomy_code = '{FamilyMedicine}'"));      // 1986
        Assert.Equal(1, await Scalar($"SELECT new_npi_last90days FROM public.market_supply WHERE taxonomy_code = '{FamilyMedicine}'"));   // only 2026-09-01
        Assert.Equal(3, await Scalar($"SELECT new_npi_last365days FROM public.market_supply WHERE taxonomy_code = '{FamilyMedicine}'")); // 2026-09-01, 2026-01-10 and 2025-12-31
        Assert.Equal(2, await Scalar($"SELECT billing_through_organization_count FROM public.market_supply WHERE taxonomy_code = '{FamilyMedicine}'"));
        // a graduation year after the current year is unknown, not a negative age
        Assert.Equal(1, await Scalar($"SELECT provider_count FROM public.market_supply WHERE taxonomy_code = '{Cardiology}'"));
        Assert.Equal(0, await Scalar($"SELECT known_graduation_year_count FROM public.market_supply WHERE taxonomy_code = '{Cardiology}'"));

        // a second run replaces the rows
        await MarketSupplyCompute.Recompute(connection, null, Now, CancellationToken.None);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.market_supply"));
    }

    [PostgresFact]
    public async Task MarketSupply_BandsMoveAtTheYearBoundary_WithAFixedClock()
    {
        await LoadScenario();
        await using var connection = await Open();

        // provider 6 graduated in 2017: 9 years on the last day of 2026, 10 on the first day of 2027
        await MarketSupplyCompute.Recompute(connection, null, new DateTime(2026, 12, 31, 12, 0, 0, DateTimeKind.Utc), CancellationToken.None);
        Assert.Equal(2, await Scalar($"SELECT years0to9 FROM public.market_supply WHERE taxonomy_code = '{FamilyMedicine}'"));
        Assert.Equal(0, await Scalar($"SELECT years10to19 FROM public.market_supply WHERE taxonomy_code = '{FamilyMedicine}'"));

        await MarketSupplyCompute.Recompute(connection, null, new DateTime(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc), CancellationToken.None);
        Assert.Equal(1, await Scalar($"SELECT years0to9 FROM public.market_supply WHERE taxonomy_code = '{FamilyMedicine}'"));
        Assert.Equal(1, await Scalar($"SELECT years10to19 FROM public.market_supply WHERE taxonomy_code = '{FamilyMedicine}'"));
    }

    [PostgresFact]
    public async Task RegistrationMonths_CountsDeactivatedProviders_ForTheLast120Months_ByTaxonomyAndState()
    {
        await LoadScenario();
        await using var connection = await Open();

        var rows = await RegistrationMonths.Recompute(connection, null, Now, CancellationToken.None);

        Assert.True(rows > 0);
        // the window starts 119 months before the compute month and provider 3 (2010) is outside it
        Assert.Equal(new DateTime(2016, 11, 1, 0, 0, 0, DateTimeKind.Utc), RegistrationMonths.FirstMonth(Now));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.registration_month WHERE month < '2016-11-01'"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.registration_month WHERE month > '2026-10-01'"));

        // individuals, whole country, all specialties: 8 providers minus the one outside the window (the foreign address counts here)
        Assert.Equal(7, await Scalar("SELECT sum(count) FROM public.registration_month WHERE taxonomy_code = '' AND state = '' AND entity_type = 1"));
        // the deactivated provider is counted in its month
        Assert.Equal(1, await Scalar("SELECT count FROM public.registration_month WHERE taxonomy_code = '' AND state = 'GA' AND entity_type = 1 AND month = '2026-10-01'"));
        // the foreign address is in no state row; the provider without a taxonomy is in no taxonomy row
        Assert.Equal(6, await Scalar("SELECT sum(count) FROM public.registration_month WHERE taxonomy_code = '' AND state = 'GA' AND entity_type = 1"));
        Assert.Equal(5, await Scalar($"SELECT sum(count) FROM public.registration_month WHERE taxonomy_code = '{FamilyMedicine}' AND state = '' AND entity_type = 1"));
        Assert.Equal(4, await Scalar($"SELECT sum(count) FROM public.registration_month WHERE taxonomy_code = '{FamilyMedicine}' AND state = 'GA' AND entity_type = 1"));
        // organizations are their own series
        Assert.Equal(1, await Scalar("SELECT sum(count) FROM public.registration_month WHERE taxonomy_code = '' AND state = '' AND entity_type = 2"));

        // a second run replaces the rows
        await RegistrationMonths.Recompute(connection, null, Now, CancellationToken.None);
        Assert.Equal(rows, await Scalar("SELECT count(*) FROM public.registration_month"));
    }
}
