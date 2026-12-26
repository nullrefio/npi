namespace Nullref.NpiData.Import;

/// <summary>
/// Change events for the whole-snapshot sources that matter to a watcher (plan W3.2): OIG exclusions, Medicare revocations and
/// Medicare opt-outs. Each statement diffs the staged set (<c>stage.*</c> joined to <c>npi_map</c>) against the table the snapshot is
/// about to replace, so it runs <b>before</b> the snapshot's DELETE and inside the same transaction: a rollback leaves no events.
/// Summaries carry codes and dates only.
/// </summary>
internal static class SnapshotChangeDetection
{
    private const string Cols = ChangeDetection.InsertColumns;
    private const string Audit = "@by, @now, @by, @now";

    private static string Insert(ProviderChangeTypeConstants type, string summary, string from, string where) => $"""
        INSERT INTO public.provider_change {Cols}
        SELECT gen_random_uuid(), x.provider_id, x.npi, {(int)type}, @run_id, @now, left({summary}, 300), NULL, NULL, {Audit}
        FROM {from} x
        WHERE {where}
        """;

    private const string LeieNew = "(SELECT DISTINCT m.provider_id, m.npi, s.exclusion_type_code, s.exclusion_date, s.reinstatement_date FROM stage.leie_row s JOIN npi_map m ON m.npi = s.npi)";
    private const string LeieOld = "(SELECT e.provider_id, p.npi, e.exclusion_type_code, e.exclusion_date, e.reinstatement_date FROM public.provider_exclusion e JOIN public.provider p ON p.id = e.provider_id)";
    private const string LeieMatch = "o.provider_id = x.provider_id AND o.exclusion_type_code COLLATE \"C\" IS NOT DISTINCT FROM x.exclusion_type_code COLLATE \"C\" AND o.exclusion_date IS NOT DISTINCT FROM x.exclusion_date";

    private const string SamNew = "(SELECT DISTINCT m.provider_id, m.npi, s.sam_number, s.excluding_agency, s.active_date FROM stage.sam_row s JOIN npi_map m ON m.npi = s.npi)";
    private const string SamOld = "(SELECT e.provider_id, p.npi, e.sam_number, e.excluding_agency, e.active_date FROM public.provider_sam_exclusion e JOIN public.provider p ON p.id = e.provider_id)";
    private const string SamMatch = "o.provider_id = x.provider_id AND o.sam_number COLLATE \"C\" = x.sam_number COLLATE \"C\"";

    private const string RevokedNew = "(SELECT DISTINCT m.provider_id, m.npi, s.revocation_date, s.reason_code FROM stage.revocation_row s JOIN npi_map m ON m.npi = s.npi)";
    private const string RevokedOld = "(SELECT r.provider_id, r.revocation_date, r.reason_code FROM public.provider_revocation r)";

    private const string OptOutNew = "(SELECT DISTINCT m.provider_id, m.npi, s.effective_date, s.end_date FROM stage.opt_out_row s JOIN npi_map m ON m.npi = s.npi)";
    private const string OptOutOld = "(SELECT o.provider_id, o.opt_out_effective_date AS effective_date, o.opt_out_end_date AS end_date FROM public.provider_opt_out o)";

    private static readonly IReadOnlyList<string> Leie =
    [
        Insert(ProviderChangeTypeConstants.ExclusionAdded,
            "'Exclusion listed (' || coalesce(x.exclusion_type_code, 'unknown') || ') dated ' || coalesce(to_char(x.exclusion_date, 'YYYY-MM-DD'), 'unknown')",
            LeieNew, $"NOT EXISTS (SELECT 1 FROM {LeieOld} o WHERE {LeieMatch})"),
        // A listing that is gone from the file, or now carries a reinstatement date it did not have.
        Insert(ProviderChangeTypeConstants.ExclusionRemoved,
            "'Exclusion removed from the list (' || coalesce(x.exclusion_type_code, 'unknown') || ') dated ' || coalesce(to_char(x.exclusion_date, 'YYYY-MM-DD'), 'unknown')",
            LeieOld, $"NOT EXISTS (SELECT 1 FROM {LeieNew} o WHERE {LeieMatch})"),
        Insert(ProviderChangeTypeConstants.ExclusionRemoved,
            "'Exclusion reinstated ' || to_char(x.reinstatement_date, 'YYYY-MM-DD') || ' (' || coalesce(x.exclusion_type_code, 'unknown') || ')'",
            LeieNew, $"x.reinstatement_date IS NOT NULL AND EXISTS (SELECT 1 FROM {LeieOld} o WHERE {LeieMatch} AND o.reinstatement_date IS NULL)"),
    ];

    // SAM entries are keyed by provider and SAM number; the extract lists active entries only, so an entry that is gone was removed or ended.
    private static readonly IReadOnlyList<string> Sam =
    [
        Insert(ProviderChangeTypeConstants.ExclusionAdded,
            "'SAM exclusion listed' || coalesce(' by ' || x.excluding_agency, '') || coalesce(' dated ' || to_char(x.active_date, 'YYYY-MM-DD'), '')",
            SamNew, $"NOT EXISTS (SELECT 1 FROM {SamOld} o WHERE {SamMatch})"),
        Insert(ProviderChangeTypeConstants.ExclusionRemoved,
            "'SAM exclusion no longer listed' || coalesce(' (' || x.excluding_agency || ')', '') || coalesce(' dated ' || to_char(x.active_date, 'YYYY-MM-DD'), '')",
            SamOld, $"NOT EXISTS (SELECT 1 FROM {SamNew} o WHERE {SamMatch})"),
    ];

    private static readonly IReadOnlyList<string> Revoked =
    [
        Insert(ProviderChangeTypeConstants.MedicareRevoked,
            "'Medicare enrollment revoked' || coalesce(' on ' || to_char(x.revocation_date, 'YYYY-MM-DD'), '') || coalesce(' (reason ' || x.reason_code || ')', '')",
            RevokedNew,
            "NOT EXISTS (SELECT 1 FROM " + RevokedOld + " o WHERE o.provider_id = x.provider_id AND o.revocation_date IS NOT DISTINCT FROM x.revocation_date AND o.reason_code COLLATE \"C\" IS NOT DISTINCT FROM x.reason_code COLLATE \"C\")"),
    ];

    private static readonly IReadOnlyList<string> OptOut =
    [
        Insert(ProviderChangeTypeConstants.MedicareOptOutStarted,
            "'Medicare opt-out effective ' || coalesce(to_char(x.effective_date, 'YYYY-MM-DD'), 'unknown')",
            OptOutNew,
            "NOT EXISTS (SELECT 1 FROM " + OptOutOld + " o WHERE o.provider_id = x.provider_id AND o.effective_date IS NOT DISTINCT FROM x.effective_date)"),
        Insert(ProviderChangeTypeConstants.MedicareOptOutEnded,
            "'Medicare opt-out ends ' || to_char(x.end_date, 'YYYY-MM-DD')",
            OptOutNew,
            "x.end_date IS NOT NULL AND EXISTS (SELECT 1 FROM " + OptOutOld + " o WHERE o.provider_id = x.provider_id AND o.effective_date IS NOT DISTINCT FROM x.effective_date AND o.end_date IS DISTINCT FROM x.end_date)"),
    ];

    // Pending enrollment: each file is one category, so the diff only looks at the categories in the staged file (the other file's rows stay out of it).
    private const string PendingNew = "(SELECT DISTINCT m.provider_id, m.npi, s.category FROM stage.pending_row s JOIN npi_map m ON m.npi = s.npi)";
    private const string PendingOld = "(SELECT p.provider_id, v.npi, p.category FROM public.provider_medicare_pending p JOIN public.provider v ON v.id = p.provider_id WHERE p.category IN (SELECT DISTINCT category FROM stage.pending_row))";

    private static readonly IReadOnlyList<string> Pending =
    [
        Insert(ProviderChangeTypeConstants.PendingEnrollmentAdded,
            "'Medicare enrollment pending (' || CASE x.category WHEN 1 THEN 'physician' ELSE 'non-physician' END || ' file)'",
            PendingNew,
            "NOT EXISTS (SELECT 1 FROM " + PendingOld + " o WHERE o.provider_id = x.provider_id AND o.category = x.category)"),
        Insert(ProviderChangeTypeConstants.PendingEnrollmentCleared,
            "'Medicare enrollment no longer pending (' || CASE x.category WHEN 1 THEN 'physician' ELSE 'non-physician' END || ' file)'",
            PendingOld,
            "NOT EXISTS (SELECT 1 FROM " + PendingNew + " o WHERE o.provider_id = x.provider_id AND o.category = x.category)"),
    ];

    /// <summary>The event statements for a source, or none when the source writes no events.</summary>
    internal static IReadOnlyList<string> For(ImportFileKindConstants kind) => kind switch
    {
        ImportFileKindConstants.OigLeie => Leie,
        ImportFileKindConstants.GsaSamExclusions => Sam,
        ImportFileKindConstants.CmsRevoked => Revoked,
        ImportFileKindConstants.CmsOptOut => OptOut,
        ImportFileKindConstants.CmsPendingPhysician or ImportFileKindConstants.CmsPendingNonPhysician => Pending,
        _ => [],
    };
}
