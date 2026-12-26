using Npgsql;
using NpgsqlTypes;

namespace Nullref.NpiData.Import;

/// <summary>
/// The SQL that writes <c>provider_change</c> rows (plan W3.2), run by the importers <b>inside the transaction that applies the
/// change</b>, so a rolled back import leaves no events and a committed one always has them.
/// </summary>
/// <remarks>
/// <para>
/// <b>NPPES.</b> <see cref="BatchMerger"/> already finds the providers whose <c>source_hash</c> changed (<c>batch_changed</c>). For those
/// only, <see cref="NppesDiffSql"/> compares the stored row with the staged row field group by field group, before the update, and
/// <see cref="NppesEventsSql"/> writes one event per group that differs. The cost scales with what changed, not with the file.
/// Strings compare under <c>"C"</c>: a case-only edit is a change.
/// </para>
/// <para>
/// <b>No street addresses anywhere in an event</b> (summary, old or new value): an address change carries city, state and five digit ZIP
/// only, so a street hidden by <c>ProviderDisplaySuppression</c> cannot leak through the feed.
/// </para>
/// <para>
/// <b>Baseline.</b> The first finished full NPPES load writes no events (see <see cref="ChangeBaseline"/>).
/// </para>
/// </remarks>
internal static class ChangeDetection
{
    /// <summary>Columns every event insert writes, in order. <c>sequence</c> is left out on purpose: it is an identity always column.</summary>
    internal const string InsertColumns =
        "(id, provider_id, npi, change_type, import_run_id, detected_timestamp, summary, old_value, new_value, created_by, created_timestamp, modified_by, modified_timestamp)";

    private const string Audit = "@by, @now, @by, @now";

    private const string ActiveOld = "(p.deactivation_date IS NULL OR COALESCE(p.reactivation_date > p.deactivation_date, false))";
    private const string ActiveNew = "(s.deactivation_date IS NULL OR COALESCE(s.reactivation_date > s.deactivation_date, false))";

    private static string C(string alias, string column) => $"{alias}.{column} COLLATE \"C\"";

    private static string Row(string alias, params string[] columns) => "(" + string.Join(", ", columns.Select(x => C(alias, x))) + ")";

    private static string Differs(string[] columns) => $"{Row("p", columns)} IS DISTINCT FROM {Row("s", columns)}";

    private static readonly string[] NameColumns = ["last_name", "first_name", "middle_name", "name_suffix", "organization_name"];
    private static readonly string[] PracticeColumns = ["practice_address_line1", "practice_address_line2", "practice_city", "practice_state", "practice_postal_code", "practice_country_code"];
    private static readonly string[] MailingColumns = ["mailing_address_line1", "mailing_address_line2", "mailing_city", "mailing_state", "mailing_postal_code"];

    private static string ChangedOnly(string side, string jsonKey, string column, string[] group)
        => $"'{jsonKey}', CASE WHEN {Differs(group)} THEN {side}.{column} END";

    private static string NameJson(string side) => "jsonb_strip_nulls(jsonb_build_object("
        + string.Join(", ", new[]
        {
            ChangedOnly(side, "lastName", "last_name", NameColumns),
            ChangedOnly(side, "firstName", "first_name", NameColumns),
            ChangedOnly(side, "middleName", "middle_name", NameColumns),
            ChangedOnly(side, "nameSuffix", "name_suffix", NameColumns),
            ChangedOnly(side, "organizationName", "organization_name", NameColumns),
        }) + "))::text";

    private static string PracticeJson(string side) => $"jsonb_strip_nulls(jsonb_build_object('city', {side}.practice_city, 'state', {side}.practice_state, 'postalCode', left({side}.practice_postal_code, 5)))::text";

    private static string MailingJson(string side) => $"jsonb_strip_nulls(jsonb_build_object('city', {side}.mailing_city, 'state', {side}.mailing_state, 'postalCode', left({side}.mailing_postal_code, 5)))::text";

    /// <summary>
    /// <c>batch_diff</c>: for each changed (not new) provider of the batch, which field groups differ and the text of each event.
    /// Needs <c>batch_changed</c>, <c>stage.provider</c> and <c>stage.provider_taxonomy</c>.
    /// </summary>
    internal static readonly string NppesDiffSql = $"""
        CREATE TEMP TABLE batch_diff ON COMMIT DROP AS
        SELECT p.id AS provider_id,
               p.npi AS npi,
               {ActiveOld} AS old_active,
               {ActiveNew} AS new_active,
               s.deactivation_date AS new_deactivation_date,
               s.reactivation_date AS new_reactivation_date,
               {Differs(NameColumns)} AS name_changed,
               left(coalesce(nullif(btrim(coalesce(s.organization_name, concat_ws(' ', s.first_name, s.middle_name, s.last_name, s.name_suffix))), ''), '(no name)'), 250) AS new_name,
               {NameJson("p")} AS name_old,
               {NameJson("s")} AS name_new,
               {Differs(PracticeColumns)} AS practice_changed,
               left(concat_ws(', ', s.practice_city, s.practice_state || ' ' || left(s.practice_postal_code, 5)), 200) AS new_practice,
               {PracticeJson("p")} AS practice_old,
               {PracticeJson("s")} AS practice_new,
               {Differs(MailingColumns)} AS mailing_changed,
               left(concat_ws(', ', s.mailing_city, s.mailing_state || ' ' || left(s.mailing_postal_code, 5)), 200) AS new_mailing,
               {MailingJson("p")} AS mailing_old,
               {MailingJson("s")} AS mailing_new,
               ({C("p", "credential")} IS DISTINCT FROM {C("s", "credential")}) AS credential_changed,
               s.credential AS new_credential,
               p.credential AS old_credential,
               (coalesce(ot.sig, '') <> coalesce(nt.sig, '')) AS taxonomy_changed,
               s.primary_taxonomy_code AS new_primary_taxonomy,
               p.primary_taxonomy_code AS old_primary_taxonomy,
               coalesce(nt.slots, 0) AS new_slots,
               coalesce(ot.slots, 0) AS old_slots
        FROM batch_changed c
        JOIN stage.provider s ON s.npi COLLATE "C" = c.npi COLLATE "C"
        JOIN public.provider p ON p.npi = c.npi
        LEFT JOIN LATERAL (
            SELECT string_agg(concat_ws('|', t.slot, t.taxonomy_code, t.license_state_code, t.license_number, t.is_primary), ';' ORDER BY t.slot) AS sig,
                   count(*)::int AS slots
            FROM public.provider_taxonomy t WHERE t.provider_id = p.id
        ) ot ON true
        LEFT JOIN (
            SELECT st.npi,
                   string_agg(concat_ws('|', st.slot, st.taxonomy_code, st.license_state_code, st.license_number, st.is_primary), ';' ORDER BY st.slot) AS sig,
                   count(*)::int AS slots
            FROM stage.provider_taxonomy st GROUP BY st.npi
        ) nt ON nt.npi COLLATE "C" = s.npi COLLATE "C"
        WHERE NOT c.is_new
        """;

    private static string Event(int type, string summary, string oldValue, string newValue, string where)
        => $"""
            INSERT INTO public.provider_change {InsertColumns}
            SELECT gen_random_uuid(), d.provider_id, d.npi, {type}, @run_id, @now, left({summary}, 300), {oldValue}, {newValue}, {Audit}
            FROM batch_diff d
            WHERE {where}
            """;

    /// <summary>One statement per change type, run after <see cref="NppesDiffSql"/> and before the provider update.</summary>
    internal static readonly IReadOnlyList<string> NppesEventsSql =
    [
        Event((int)ProviderChangeTypeConstants.Deactivated, "'NPI deactivated on ' || to_char(d.new_deactivation_date, 'YYYY-MM-DD')", "NULL", "NULL", "d.old_active AND NOT d.new_active"),
        Event((int)ProviderChangeTypeConstants.Reactivated, "'NPI reactivated on ' || to_char(d.new_reactivation_date, 'YYYY-MM-DD')", "NULL", "NULL", "NOT d.old_active AND d.new_active"),
        Event((int)ProviderChangeTypeConstants.NameChanged, "'Name changed to ' || d.new_name", "d.name_old", "d.name_new", "d.name_changed"),
        Event((int)ProviderChangeTypeConstants.PracticeAddressChanged, "'Practice address changed to ' || coalesce(nullif(d.new_practice, ''), '(none)')", "d.practice_old", "d.practice_new", "d.practice_changed"),
        Event((int)ProviderChangeTypeConstants.MailingAddressChanged, "'Mailing address changed to ' || coalesce(nullif(d.new_mailing, ''), '(none)')", "d.mailing_old", "d.mailing_new", "d.mailing_changed"),
        Event((int)ProviderChangeTypeConstants.TaxonomyChanged, "'Taxonomy or license listing changed' || coalesce(' (primary taxonomy ' || d.new_primary_taxonomy || ')', '')",
            "jsonb_strip_nulls(jsonb_build_object('primaryTaxonomyCode', d.old_primary_taxonomy, 'slots', d.old_slots))::text",
            "jsonb_strip_nulls(jsonb_build_object('primaryTaxonomyCode', d.new_primary_taxonomy, 'slots', d.new_slots))::text", "d.taxonomy_changed"),
        Event((int)ProviderChangeTypeConstants.CredentialChanged, "'Credential changed to ' || coalesce(d.new_credential, '(none)')",
            "jsonb_strip_nulls(jsonb_build_object('credential', d.old_credential))::text", "jsonb_strip_nulls(jsonb_build_object('credential', d.new_credential))::text", "d.credential_changed"),
    ];

    /// <summary>A brand new NPI, written after the insert so the foreign key holds. A deactivated-only row is reported as a deactivation: that is what a watcher needs.</summary>
    internal static readonly string NppesNewProviderSql = $"""
        INSERT INTO public.provider_change {InsertColumns}
        SELECT gen_random_uuid(), p.id, p.npi,
               CASE WHEN s.entity_type = 0 AND s.deactivation_date IS NOT NULL THEN {(int)ProviderChangeTypeConstants.Deactivated} ELSE {(int)ProviderChangeTypeConstants.NewProvider} END,
               @run_id, @now,
               left(CASE WHEN s.entity_type = 0 AND s.deactivation_date IS NOT NULL
                         THEN 'NPI deactivated on ' || to_char(s.deactivation_date, 'YYYY-MM-DD')
                         ELSE 'New NPI added to the registry'
                              || coalesce(': ' || nullif(btrim(coalesce(s.organization_name, concat_ws(' ', s.first_name, s.middle_name, s.last_name, s.name_suffix))), ''), '')
                              || coalesce(' (' || nullif(concat_ws(', ', s.practice_city, s.practice_state), '') || ')', '')
                    END, 300),
               NULL, NULL, {Audit}
        FROM batch_changed c
        JOIN stage.provider s ON s.npi COLLATE "C" = c.npi COLLATE "C"
        JOIN public.provider p ON p.npi = c.npi
        WHERE c.is_new
        """;

    /// <summary>The monthly deactivation report: a provider that is active now and is about to get a deactivation date. Same predicate as the update that follows it.</summary>
    internal static readonly string DeactivationReportSql = $"""
        INSERT INTO public.provider_change {InsertColumns}
        SELECT gen_random_uuid(), p.id, p.npi, {(int)ProviderChangeTypeConstants.Deactivated}, @run_id, @now,
               left('NPI deactivated on ' || to_char(d.deactivation_date, 'YYYY-MM-DD'), 300), NULL, NULL, {Audit}
        FROM deactivation_batch d
        JOIN public.provider p ON p.npi = d.npi
        WHERE (p.deactivation_date IS NULL OR p.deactivation_date < d.deactivation_date)
          AND (p.reactivation_date IS NULL OR p.reactivation_date < d.deactivation_date)
          AND (p.deactivation_date IS NULL OR COALESCE(p.reactivation_date > p.deactivation_date, false))
        """;

    /// <summary>Runs <paramref name="sql"/> in the open transaction with the run parameters. Returns the rows written.</summary>
    internal static async Task<int> Run(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, Guid runId, DateTime now, string by, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction) { CommandTimeout = ImportDb.CommandTimeoutSeconds };
        command.Parameters.AddWithValue("run_id", NpgsqlDbType.Uuid, runId);
        command.Parameters.AddWithValue("now", NpgsqlDbType.TimestampTz, now);
        command.Parameters.AddWithValue("by", NpgsqlDbType.Varchar, by);
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

/// <summary>When events are written at all (plan W3.1: the first full load writes none).</summary>
internal static class ChangeBaseline
{
    /// <summary>
    /// True when a <b>finished</b> full NPPES load exists besides <paramref name="exceptRunId"/>: a succeeded <c>NppesFull</c> run with no message
    /// (a run that stopped early with <c>--Limit</c> or <c>--MaxSeconds</c> carries a message). A first load done in time-boxed slices therefore
    /// writes no events in any of its slices; the first load after the last slice does.
    /// </summary>
    internal static async Task<bool> HasFinishedFullLoad(NpgsqlConnection connection, Guid exceptRunId, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("SELECT EXISTS (SELECT 1 FROM public.import_run WHERE file_kind = @kind AND status = @status AND message IS NULL AND id <> @id)", connection);
        command.Parameters.AddWithValue("kind", NpgsqlDbType.Integer, (int)ImportFileKindConstants.NppesFull);
        command.Parameters.AddWithValue("status", NpgsqlDbType.Integer, (int)ImportRunStatusConstants.Succeeded);
        command.Parameters.AddWithValue("id", NpgsqlDbType.Uuid, exceptRunId);
        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    /// <summary>True when a succeeded run of <paramref name="kind"/> that did not stop early exists besides <paramref name="exceptRunId"/>: this source has a baseline.</summary>
    internal static async Task<bool> HasPreviousLoad(NpgsqlConnection connection, ImportFileKindConstants kind, Guid exceptRunId, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("SELECT EXISTS (SELECT 1 FROM public.import_run WHERE file_kind = @kind AND status = @status AND id <> @id AND (message IS NULL OR message COLLATE \"C\" NOT LIKE 'Stopped early%'))", connection);
        command.Parameters.AddWithValue("kind", NpgsqlDbType.Integer, (int)kind);
        command.Parameters.AddWithValue("status", NpgsqlDbType.Integer, (int)ImportRunStatusConstants.Succeeded);
        command.Parameters.AddWithValue("id", NpgsqlDbType.Uuid, exceptRunId);
        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }
}

/// <summary>Retention of change events (plan W-D3).</summary>
internal static class ChangePruning
{
    internal const int RetentionMonths = 24;
    private const int BatchSize = 50_000;

    /// <summary>Deletes events detected more than <see cref="RetentionMonths"/> months before <paramref name="now"/>, in batches. Returns how many.</summary>
    internal static async Task<int> Prune(NpgsqlConnection connection, DateTime now, CancellationToken cancellationToken)
    {
        var total = 0;
        while (true)
        {
            await using var command = new NpgsqlCommand(
                "DELETE FROM public.provider_change WHERE sequence IN (SELECT sequence FROM public.provider_change WHERE detected_timestamp < @cutoff ORDER BY sequence LIMIT @batch)", connection) { CommandTimeout = ImportDb.CommandTimeoutSeconds };
            command.Parameters.AddWithValue("cutoff", NpgsqlDbType.TimestampTz, DateTime.SpecifyKind(now.AddMonths(-RetentionMonths), DateTimeKind.Utc));
            command.Parameters.AddWithValue("batch", NpgsqlDbType.Integer, BatchSize);
            var deleted = await command.ExecuteNonQueryAsync(cancellationToken);
            total += deleted;
            if (deleted < BatchSize)
            {
                return total;
            }
        }
    }
}
