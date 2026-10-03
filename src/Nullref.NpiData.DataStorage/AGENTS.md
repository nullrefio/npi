# AGENTS.md

## What this is

The EF Core data layer of Nullref.NpiData: five entities, their configurations, `DataContext`,
`DataContextOptionsExtensions` (`UseNpiDataNpgsql`, `SlowQueryInterceptor`) and `SCHEMA.md`, the living
per-table reference. Master rules: [`../AGENTS.md`](../AGENTS.md). Standard: `C:\code\standards.md`
sections 3 to 5.

## Layout

```
Entity/          Provider, ProviderTaxonomy, Taxonomy, ImportRun, ImportRunError (one per file)
Configuration/   ProviderConfiguration, ProviderTaxonomyConfiguration, ImportRunErrorConfiguration (relationships only)
DataContext.cs   ContextBase subclass, snake-case, ci_collation, Debug-only Guid/date validation
DataContextOptionsExtensions.cs   UseNpiDataNpgsql + SlowQueryInterceptor (logs commands over 1 s)
SCHEMA.md        every table, column, index and delete behaviour
```

## Conventions

- Entities follow the standard: `AuditableEntityBase`, `[PrimaryKeyExtended(clustered: false)] Guid Id { get; internal set; }`, nested `MaxLengthValues` (observed maxima from the real file, see `docs/npi-profile.md`), `[Required]` on every value type, `[Indexed]` for indexes (named composites for `ProviderName`, `PracticeLocation`, `MailingLocation`, `License`).
- `ContextBase` forces `Restrict` on every foreign key. The two owned children (`ProviderTaxonomy`, `ImportRunError`) are configured `Cascade` to state the intent, but the generated migration says `Restrict`; the importer deletes a provider's taxonomy rows itself.
- The four derived search columns are a documented denormalised cache, written by the importer in the same statement as their source (see `SCHEMA.md`). **Do not fix this back** into computed properties.
- Trigram indexes and the `stage.*` tables are SQL, not EF: see `Scripts/Always/` in the Migrations project.
- Lazy loading is off in both places; every navigation a mapper reads needs an explicit `Include`.
- A `ProviderTaxonomy` has no FK to `Taxonomy` on purpose (see `SCHEMA.md`).

## Per-feature rules

None yet; the service layer owns behaviour.

## Tests

`Services.Core.Tests/DataContextSmokeTests` builds the context (so a missing `MaxLength`/`[Required]` fails fast), round-trips a provider with its taxonomy and import run, and pins `Provider.IsActive`.

## Known gaps / verification status

- Verified against the InMemory provider only so far; the PostgreSQL schema is generated and checked in step 4.
- Trigram index usage (`EXPLAIN`) is recorded here once step 4 and step 11 have run it.
