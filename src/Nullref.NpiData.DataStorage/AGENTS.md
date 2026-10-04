# AGENTS.md

## What this is

The EF Core data layer of Nullref.NpiData: five entities, their configurations, `DataContext`,
`DataContextOptionsExtensions` (`UseNpiDataNpgsql`, `SlowQueryInterceptor`) and `SCHEMA.md`, the living
per-table reference. Master rules: [`../AGENTS.md`](../AGENTS.md). Standard: `C:\code\standards.md`
sections 3 to 5.

## Layout

```
Entity/          Provider, ProviderTaxonomy, Taxonomy, ImportRun, ImportRunError (one per file), and the enrichment tables ProviderClinicianProfile, ProviderGroupAffiliation, ProviderFacilityAffiliation, Facility (E2), ProviderExclusion (E3), ProviderMedicareEnrollment, ProviderOrderReferring, ProviderOptOut, ProviderRevocation (E4), ProviderPracticeSummary, ProviderPartDSummary, ProviderTopService (E5), ZipGeo, ZipCounty (E6)
Configuration/   ProviderConfiguration, ProviderTaxonomyConfiguration, ImportRunErrorConfiguration (relationships only)
DataContext.cs   ContextBase subclass, snake-case, ci_collation, Debug-only Guid/date validation
DataContextOptionsExtensions.cs   UseNpiDataNpgsql + SlowQueryInterceptor (logs commands over 1 s)
SCHEMA.md        every table, column, index and delete behaviour
```

## Conventions

- Entities follow the standard: `AuditableEntityBase`, `[PrimaryKeyExtended(clustered: false)] Guid Id { get; internal set; }`, nested `MaxLengthValues` (observed maxima from the real file, see `docs/npi-profile.md`), `[Required]` on every value type, `[Indexed]` for indexes (named composites for `ProviderName`, `PracticeLocation`, `MailingLocation`, `License`).
- `ContextBase` forces `Restrict` on every foreign key. The two owned children (`ProviderTaxonomy`, `ImportRunError`) are configured `Cascade` to state the intent, but the generated migration says `Restrict`; the importer deletes a provider's taxonomy rows itself.
- The four derived search columns are a documented denormalised cache, written by the importer in the same statement as their source (see `SCHEMA.md`). **Do not fix this back** into computed properties.
- Trigram indexes and the `stage.*` tables are SQL, not EF: see `Scripts/Always/` in the Migrations project and "Indexes EF cannot express" in `SCHEMA.md`.
- Lazy loading is off in both places; every navigation a mapper reads needs an explicit `Include`.
- A `ProviderTaxonomy` has no FK to `Taxonomy` on purpose (see `SCHEMA.md`).

## Per-feature rules

None yet; the service layer owns behaviour.

## Tests

`Services.Core.Tests/DataContextSmokeTests` builds the context (so a missing `MaxLength`/`[Required]` fails fast), round-trips a provider with its taxonomy and import run, and pins `Provider.IsActive`.

## Known gaps / verification status

- The schema was generated and applied to an empty **PostgreSQL 16.15** database (step 4); the model differ reports no pending changes. Index usage under load (`EXPLAIN (ANALYZE)` on the trigram and composite indexes) is recorded here once the data is loaded (step 11).
- **`[EnumConstraint]` emits no check constraint** in `Nullref.EFCore.Extensions` 2026.922.700, so the database does not reject an out-of-range enum value. Same finding as jacksontherapy.
- **`[PrimaryKeyExtended]` adds a redundant `IX_*_Id` index** per table (see `SCHEMA.md`). Same as jacksontherapy.
