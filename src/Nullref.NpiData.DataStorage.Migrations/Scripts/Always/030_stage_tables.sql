-- Staging tables the importer COPYs into before it merges (Import/AGENTS.md). Unlogged, no constraints
-- or indexes beyond what LIKE copies (NOT NULL), and not part of the EF model. They are dropped and
-- recreated on every run of the script so a column added to provider by a later migration can never
-- leave a stale staging shape behind. Never run the migration runner while an import is running.
CREATE SCHEMA IF NOT EXISTS stage;

DROP TABLE IF EXISTS stage.provider;
CREATE UNLOGGED TABLE stage.provider (LIKE public.provider INCLUDING DEFAULTS);

DROP TABLE IF EXISTS stage.provider_taxonomy;
CREATE UNLOGGED TABLE stage.provider_taxonomy (
    npi                  varchar(10) NOT NULL COLLATE ci_collation,
    slot                 integer     NOT NULL,
    taxonomy_code        varchar(10) NOT NULL COLLATE ci_collation,
    license_number       varchar(20) COLLATE ci_collation,
    license_state_code   varchar(2)  COLLATE ci_collation,
    is_primary           boolean     NOT NULL
);
