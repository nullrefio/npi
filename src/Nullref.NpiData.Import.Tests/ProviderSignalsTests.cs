using Npgsql;
using Nullref.NpiData.Import;
using Nullref.NpiData.Infrastructure;

namespace Nullref.NpiData.Import.Tests;

/// <summary>
/// <c>provider_signal</c> (plan executive release, V1.4) on a real database: the states on the license fields, the latest out-of-state board license (WA and DE
/// fixtures, matched on the normalized number), billing organizations, the largest group and the volume percentile within primary taxonomy and state. A provider with no
/// signal has no row, and a second run replaces the rows.
/// </summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class ProviderSignalsTests
{
    private const string FamilyMedicine = "207Q00000X";
    private const string Cardiology = "207RC0000X";

    private static readonly DateTime Now = new(2026, 10, 15, 12, 0, 0, DateTimeKind.Utc);

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static async Task Clear()
    {
        await Scalar("WITH x0 AS (DELETE FROM public.provider_signal RETURNING 1), x1 AS (DELETE FROM public.provider_billing_organization RETURNING 1), x2 AS (DELETE FROM public.state_license RETURNING 1), x4 AS (DELETE FROM public.medicare_reassignment RETURNING 1), x5 AS (DELETE FROM public.provider_medicare_enrollment RETURNING 1), x6 AS (DELETE FROM public.provider_clinician_profile RETURNING 1), x7 AS (DELETE FROM public.provider_taxonomy RETURNING 1), x9 AS (DELETE FROM public.provider_group_affiliation RETURNING 1), x10 AS (DELETE FROM public.provider_practice_summary RETURNING 1) SELECT 0");
        await Scalar("WITH apc AS (DELETE FROM public.provider_change RETURNING 1), a2 AS (DELETE FROM public.provider_facility_affiliation RETURNING 1), a3 AS (DELETE FROM public.provider_exclusion RETURNING 1), a5 AS (DELETE FROM public.provider_order_referring RETURNING 1), a6 AS (DELETE FROM public.provider_opt_out RETURNING 1), a7 AS (DELETE FROM public.provider_revocation RETURNING 1), a9 AS (DELETE FROM public.provider_part_d_summary RETURNING 1), a10 AS (DELETE FROM public.provider_top_service RETURNING 1), aip AS (DELETE FROM public.provider_industry_payment RETURNING 1), bpn AS (DELETE FROM public.provider_medicare_pending RETURNING 1), brv AS (DELETE FROM public.provider_revalidation_due RETURNING 1), samx AS (DELETE FROM public.provider_sam_exclusion RETURNING 1), stmx AS (DELETE FROM public.provider_state_medicaid_exclusion RETURNING 1), plx AS (DELETE FROM public.provider_practice_location RETURNING 1), onx AS (DELETE FROM public.provider_other_name RETURNING 1), epx AS (DELETE FROM public.provider_endpoint RETURNING 1), otpx AS (DELETE FROM public.provider_otp_enrollment RETURNING 1), mipsx AS (DELETE FROM public.provider_mips_score RETURNING 1), b AS (DELETE FROM public.provider RETURNING 1) SELECT 0");
    }

    private static Guid _run;

    private static async Task<Guid> AddProvider(string npi, int entityType, string state, string? taxonomy, string? deactivated = null)
    {
        var id = Guid.NewGuid();
        var deactivation = deactivated is null ? "NULL" : $"'{deactivated}'";
        await Scalar($"INSERT INTO public.provider (id, npi, entity_type, sex, source_hash, last_import_run_id, created_timestamp, modified_timestamp, practice_state, enumeration_date, deactivation_date) VALUES ('{id}', '{npi}', {entityType}, 0, 'h', '{_run}', now(), now(), '{state}', '2020-01-01', {deactivation}) RETURNING 1");
        if (taxonomy is not null)
        {
            await Taxonomy(id, taxonomy, 1, true, null, null);
        }

        return id;
    }

    private static Task Taxonomy(Guid provider, string code, int slot, bool primary, string? licenseState, string? license) =>
        Scalar($"INSERT INTO public.provider_taxonomy (id, provider_id, slot, taxonomy_code, license_state_code, license_number, is_primary, created_timestamp, modified_timestamp) VALUES (gen_random_uuid(), '{provider}', {slot}, '{code}', {(licenseState is null ? "NULL" : $"'{licenseState}'")}, {(license is null ? "NULL" : $"'{license}'")}, {(primary ? "true" : "false")}, now(), now()) RETURNING 1");

    private static Task Board(string state, string license, string issued) =>
        Scalar($"INSERT INTO public.state_license (id, state_code, license_number, license_number_normalized, board, issue_date, created_timestamp, modified_timestamp) VALUES (gen_random_uuid(), '{state}', '{license}', '{NpiNormalization.LicenseNumberNormalized(state, license)}', 'Board', '{issued}', now(), now()) RETURNING 1");

    private static Task Summary(Guid provider, long services) =>
        Scalar($"INSERT INTO public.provider_practice_summary (id, provider_id, data_year, medicare_services, created_timestamp, modified_timestamp) VALUES (gen_random_uuid(), '{provider}', 2023, {services}, now(), now()) RETURNING 1");

    private static Task Group(Guid provider, int? members) =>
        Scalar($"INSERT INTO public.provider_group_affiliation (id, provider_id, group_member_count, accepts_medicare_assignment, created_timestamp, modified_timestamp) VALUES (gen_random_uuid(), '{provider}', {(members is null ? "NULL" : members.ToString())}, 0, now(), now()) RETURNING 1");

    private static async Task<string?> Text(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        var value = await command.ExecuteScalarAsync();
        return value is null or DBNull ? null : Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string Row(string npi, string column) =>
        $"SELECT s.{column} FROM public.provider_signal s JOIN public.provider p ON p.id = s.provider_id WHERE p.npi = '{npi}'";

    private static async Task Load()
    {
        await Clear();
        _run = Guid.NewGuid();
        await Scalar($"INSERT INTO public.import_run (id, file_name, file_kind, file_size_bytes, started_timestamp, status, rows_read, inserted, updated, unchanged, rejected, created_timestamp, modified_timestamp, total_providers, individual_count, organization_count, unmatched) VALUES ('{_run}', 'test', 1, 0, now(), 1, 0, 0, 0, 0, 0, now(), now(), 0, 0, 0, 0) RETURNING 1");

        // boards: WA and DE are loaded, GA is not
        await Board("WA", "WA-777", "2026-08-14");
        await Board("WA", "W9", "2025-05-05");
        await Board("WA", "W1", "2019-01-01");
        await Board("DE", "D55", "2024-02-01");

        // A: practices in GA, licensed on the NPPES fields in GA and WA; the WA license is on the WA board
        var a = await AddProvider("1000000001", 1, "GA", FamilyMedicine);
        await Taxonomy(a, FamilyMedicine, 2, false, "GA", "G-100");
        await Taxonomy(a, FamilyMedicine, 3, false, "WA", "WA-777");
        // B: practices in GA, two out-of-state licenses; the latest issue date wins
        var b = await AddProvider("1000000002", 1, "GA", FamilyMedicine);
        await Taxonomy(b, FamilyMedicine, 2, false, "DE", "D55");
        await Taxonomy(b, FamilyMedicine, 3, false, "WA", "W9");
        // C: practices in WA with a WA license: a license in the practice state is not out of state
        var c = await AddProvider("1000000003", 1, "WA", FamilyMedicine);
        await Taxonomy(c, FamilyMedicine, 2, false, "WA", "W1");
        // D: nothing at all, so no row
        await AddProvider("1000000004", 1, "GA", FamilyMedicine);
        // E: a license number the board does not hold: counts the state, no out-of-state date
        var e = await AddProvider("1000000005", 1, "GA", FamilyMedicine);
        await Taxonomy(e, FamilyMedicine, 2, false, "WA", "NOT-ON-BOARD");
        // F: groups of 3 and 40 members; G: a solo group; H: a group with no count
        var f = await AddProvider("1000000006", 1, "GA", FamilyMedicine);
        await Group(f, 3);
        await Group(f, 40);
        var g = await AddProvider("1000000007", 1, "GA", FamilyMedicine);
        await Group(g, 1);
        var h = await AddProvider("1000000008", 1, "GA", FamilyMedicine);
        await Group(h, null);
        // an organization and a deactivated provider never get a row
        var org = await AddProvider("1000000101", 2, "GA", null);
        await Group(org, 5);
        var gone = await AddProvider("1000000009", 1, "GA", FamilyMedicine, deactivated: "2026-01-01");
        await Group(gone, 5);

        // billing: F bills through the organization (the billing table is written directly; its own test covers the resolution)
        await Scalar($"INSERT INTO public.provider_billing_organization (id, provider_id, organization_provider_id, individual_enrollment_id, organization_enrollment_id, computed_timestamp, created_timestamp, modified_timestamp) VALUES (gen_random_uuid(), '{f}', '{org}', 'I1', 'O1', now(), now(), now()) RETURNING 1");

        // volume: six family medicine providers in GA with counts, and a lone cardiologist (a group of one has no percentile)
        var counts = new Dictionary<string, long> { ["1000000001"] = 10, ["1000000002"] = 20, ["1000000005"] = 30, ["1000000006"] = 40, ["1000000007"] = 50, ["1000000008"] = 60 };
        foreach (var (npi, services) in counts)
        {
            await Summary(await IdOf(npi), services);
        }

        var lone = await AddProvider("1000000010", 1, "GA", Cardiology);
        await Summary(lone, 99);
    }

    private static async Task<Guid> IdOf(string npi) => Guid.Parse((await Text($"SELECT id FROM public.provider WHERE npi = '{npi}'"))!);

    [PostgresFact]
    public async Task Recompute_StoresDatedFacts_ForActiveIndividualsWithASignal()
    {
        await Load();
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();

        var rows = await ProviderSignals.Recompute(connection, null, Now, CancellationToken.None);

        // A, B, C, E (licenses), F, G (groups), H (a volume percentile only), and the lone cardiologist has none: 1 to 8 except D, plus no organization, no deactivated
        Assert.Equal(7, rows);
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.provider_signal s JOIN public.provider p ON p.id = s.provider_id WHERE p.npi IN ('1000000004', '1000000101', '1000000009', '1000000010')"));

        // license states and the latest out-of-state license
        Assert.Equal("2", await Text(Row("1000000001", "license_state_count")));
        Assert.Equal("WA", await Text(Row("1000000001", "latest_out_of_state_license_state")));
        Assert.Equal("2026-08-14", Convert.ToDateTime(await Text(Row("1000000001", "latest_out_of_state_license_issue_date")), System.Globalization.CultureInfo.InvariantCulture).ToString("yyyy-MM-dd"));
        Assert.Equal("2", await Text(Row("1000000002", "license_state_count")));
        Assert.Equal("WA", await Text(Row("1000000002", "latest_out_of_state_license_state")));   // WA 2025-05-05 is later than DE 2024-02-01
        Assert.Equal("1", await Text(Row("1000000003", "license_state_count")));
        Assert.Null(await Text(Row("1000000003", "latest_out_of_state_license_state")));            // the WA license is in the practice state
        Assert.Equal("1", await Text(Row("1000000005", "license_state_count")));
        Assert.Null(await Text(Row("1000000005", "latest_out_of_state_license_issue_date")));       // not on the board file

        // billing and groups
        Assert.Equal("1", await Text(Row("1000000006", "billing_organization_count")));
        Assert.Equal("0", await Text(Row("1000000001", "billing_organization_count")));
        Assert.Equal("40", await Text(Row("1000000006", "largest_group_size")));
        Assert.Equal("1", await Text(Row("1000000007", "largest_group_size")));
        Assert.Null(await Text(Row("1000000008", "largest_group_size")));

        // volume percentile: six providers, ranks 0..5 of 5 -> 0, 20, 40, 60, 80, 100 capped at 99
        Assert.Equal("0", await Text(Row("1000000001", "medicare_volume_percentile")));
        Assert.Equal("40", await Text(Row("1000000005", "medicare_volume_percentile")));
        Assert.Equal("99", await Text(Row("1000000008", "medicare_volume_percentile")));
        // a group of one (the cardiologist) has no percentile, and so no row

        // a second run replaces the rows
        await ProviderSignals.Recompute(connection, null, Now, CancellationToken.None);
        Assert.Equal(7, await Scalar("SELECT count(*) FROM public.provider_signal"));
    }
}
