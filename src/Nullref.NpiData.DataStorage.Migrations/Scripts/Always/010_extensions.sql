-- pg_trgm powers the case-insensitive "contains" and "starts with" name searches (ILIKE on
-- Collate(column, 'C')); see 020_trigram_indexes.sql. A trusted extension since PostgreSQL 13, so the
-- database owner can create it. Idempotent.
CREATE EXTENSION IF NOT EXISTS pg_trgm;
