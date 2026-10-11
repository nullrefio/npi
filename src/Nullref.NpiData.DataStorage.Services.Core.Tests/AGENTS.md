# AGENTS.md

## What this is

Service-layer unit tests over an in-memory `DataContext` seeded by `MockData`.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

`TestBase` (fresh in-memory DB + `MockDataSeeder` per test, `GetService<T>`), `SortableFields` (reflects `[Sortable]` fields for the sort-every-field tests), then `ProviderSearchTests`, `ProviderLookupTests` (Find/FindMany/Verify), `TaxonomyServiceTests`, `ImportRunServiceTests`, `DbExtensionsTests`, `DataContextSmokeTests`.

## Conventions

- `Method_Scenario_Expected` names; real collaborators over mocks.

## Tests

In-memory cannot run `ILIKE` or trigram indexes; those paths are checked by hand against PostgreSQL 16 and recorded in `src/AGENTS.md`.

## Known gaps / verification status

- 174 tests. No `SignInAs`: the API is open, there is no caller.
- Sort ordering is asserted on the in-memory provider (ordinal strings, nulls first); PostgreSQL's `ci_collation` ordering is not tested here.

## Running the PostgreSQL tests

Set `NPI_TEST_CONNECTION` to a migrated scratch database. **Run the test projects that use it one at a time** (`dotnet test <project>`, not the whole solution in one command): the `Postgres` collection serializes tests inside one assembly only, and two assemblies emptying the same tables in parallel fail each other (foreign key and missing-row errors that are not real failures). Apply the migrations first with the migration runner (`ConnectionStrings__Default=... dotnet run --project Nullref.NpiData.DataStorage.Migrations`).
