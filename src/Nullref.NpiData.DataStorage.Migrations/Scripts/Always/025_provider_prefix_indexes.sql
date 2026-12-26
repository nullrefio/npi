-- Provider name searches are case-insensitive PREFIX matches: lower(col COLLATE "C") LIKE 'term%'. A btree with
-- text_pattern_ops over the same expression serves them. (The columns carry the non-deterministic ci_collation,
-- which PostgreSQL refuses for LIKE, hence the COLLATE "C".)
--
-- These five indexes are written at random positions for every inserted provider, so building them before the
-- first full NPPES load makes the load slow down as the table grows (about 80 s per 10k batch at 7.8M rows became
-- 400 s). They are therefore created only once a full NPPES load has finished; the importer's final step creates
-- them (ProviderIndexes in Nullref.NpiData.Import, same DDL) when that load ends. A database still being loaded
-- skips this script. Idempotent.
DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM import_run WHERE file_kind = 1 AND status = 2 AND message IS NULL) THEN
        CREATE INDEX IF NOT EXISTS ix_provider_last_name_prefix
            ON provider (lower(last_name COLLATE "C") text_pattern_ops);
        -- Last-name search in the default order: the filter lower(last_name COLLATE "C") LIKE 'x%' and the order
        -- lower(last_name COLLATE "C"), npi are both read from this one index (ProviderService.Get, OrderByLastNamePrefix),
        -- so the planner no longer walks the (last_name, first_name) index from "A" filtering rows. Default operator class on
        -- purpose: with COLLATE "C" it serves LIKE prefixes and ORDER BY, which text_pattern_ops cannot.
        CREATE INDEX IF NOT EXISTS ix_provider_last_name_lc_npi
            ON provider (lower(last_name COLLATE "C"), npi);
        CREATE INDEX IF NOT EXISTS ix_provider_first_name_prefix
            ON provider (lower(first_name COLLATE "C") text_pattern_ops);
        CREATE INDEX IF NOT EXISTS ix_provider_organization_name_prefix
            ON provider (lower(organization_name COLLATE "C") text_pattern_ops);
        CREATE INDEX IF NOT EXISTS ix_provider_other_last_name_prefix
            ON provider (lower(other_last_name COLLATE "C") text_pattern_ops);
        CREATE INDEX IF NOT EXISTS ix_provider_other_first_name_prefix
            ON provider (lower(other_first_name COLLATE "C") text_pattern_ops);
    ELSE
        RAISE NOTICE 'Skipped the provider prefix indexes: no finished full NPPES load yet (the importer creates them at the end of the load).';
    END IF;
END
$$;
