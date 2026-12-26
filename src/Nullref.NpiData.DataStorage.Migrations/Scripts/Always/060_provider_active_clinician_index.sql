-- The market brief and the organization leaderboard start from "the active individual providers of one primary taxonomy, optionally in one
-- practice state": WHERE entity_type = 1 AND (deactivation_date IS NULL OR reactivation_date > deactivation_date) AND primary_taxonomy_code = x
-- [AND practice_state = y]. With only the single-column taxonomy index, the largest specialties (family medicine is about 1 in 30 clinicians) scatter
-- over nearly every page of the wide provider table, so each run reads most of the table from disk, and a brief runs the filter three times
-- (Medicare totals, leaderboard page, leaderboard count). This partial, covering index answers the filter from the index alone (an index-only scan
-- with no heap fetches), so the table is not read. The predicate must stay identical to the one in MarketService.Medicare and
-- OrganizationService.Get (leaderboard), or the planner cannot use it. Keep INCLUDE to id: more columns make it larger without helping those queries.
--
-- Like the prefix indexes (025), it is built only once a full NPPES load has finished, because maintaining it while the first load writes
-- millions of rows slows every batch down; the importer's final step creates it (ProviderIndexes in Nullref.NpiData.Import, same DDL).
-- Idempotent.
DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM import_run WHERE file_kind = 1 AND status = 2 AND message IS NULL) THEN
        CREATE INDEX IF NOT EXISTS ix_provider_active_clinician_taxonomy_state
            ON provider (primary_taxonomy_code, practice_state) INCLUDE (id)
            WHERE entity_type = 1 AND (deactivation_date IS NULL OR reactivation_date > deactivation_date);
    ELSE
        RAISE NOTICE 'Skipped the active clinician index: no finished full NPPES load yet (the importer creates it at the end of the load).';
    END IF;
END
$$;
