-- GIN trigram indexes the model cannot express, on the facility, VA facility, medical school and additional-name tables.
-- They are over (column COLLATE "C") because the columns carry the non-deterministic ci_collation, which PostgreSQL
-- refuses for LIKE/ILIKE; the service layer's WhereContainsCi / WhereStartsWithCi therefore compare
-- Collate(column, 'C') ILIKE pattern, and only an index over the same expression can serve that. Verify with
-- EXPLAIN (ANALYZE) and record the result in DataStorage/AGENTS.md. Idempotent.
-- None of these is on provider: its name indexes are btrees in 025_provider_prefix_indexes.sql.
-- The former GIN trigram indexes on provider made the bulk import very slow and are dropped. The btree prefix indexes
-- that replaced them live in 025_provider_prefix_indexes.sql. Idempotent.
DROP INDEX IF EXISTS ix_provider_last_name_trgm;
DROP INDEX IF EXISTS ix_provider_first_name_trgm;
DROP INDEX IF EXISTS ix_provider_organization_name_trgm;
DROP INDEX IF EXISTS ix_provider_other_last_name_trgm;

-- Enrichment (PLAN-provider-enrichment.md E2): "contains" searches on the facility name and the medical school.
CREATE INDEX IF NOT EXISTS ix_facility_name_trgm
    ON facility USING gin ((name COLLATE "C") gin_trgm_ops);
CREATE INDEX IF NOT EXISTS ix_va_facility_name_trgm
    ON va_facility USING gin ((name COLLATE "C") gin_trgm_ops);
CREATE INDEX IF NOT EXISTS ix_provider_clinician_profile_medical_school_trgm
    ON provider_clinician_profile USING gin ((medical_school COLLATE "C") gin_trgm_ops);

-- NPPES side files (PLAN-provider-enrichment-2.md X1): the organization name search also matches the additional names.
CREATE INDEX IF NOT EXISTS ix_provider_other_name_name_trgm
    ON provider_other_name USING gin ((name COLLATE "C") gin_trgm_ops);
