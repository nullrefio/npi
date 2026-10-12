-- GIN trigram indexes the model cannot express. They are over (column COLLATE "C") because the columns
-- carry the non-deterministic ci_collation, which PostgreSQL refuses for LIKE/ILIKE; the service layer's
-- WhereContainsCi / WhereStartsWithCi therefore compare Collate(column, 'C') ILIKE pattern, and only an
-- index over the same expression can serve that. Verify with EXPLAIN (ANALYZE) and record the result in
-- DataStorage/AGENTS.md. Idempotent.
CREATE INDEX IF NOT EXISTS ix_provider_last_name_trgm
    ON provider USING gin ((last_name COLLATE "C") gin_trgm_ops);
CREATE INDEX IF NOT EXISTS ix_provider_first_name_trgm
    ON provider USING gin ((first_name COLLATE "C") gin_trgm_ops);
CREATE INDEX IF NOT EXISTS ix_provider_organization_name_trgm
    ON provider USING gin ((organization_name COLLATE "C") gin_trgm_ops);
CREATE INDEX IF NOT EXISTS ix_provider_other_last_name_trgm
    ON provider USING gin ((other_last_name COLLATE "C") gin_trgm_ops);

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
