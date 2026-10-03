# AGENTS.md

## What this is

The feature-sliced service layer: `Features/<Noun>/{Models,Services,Utilities}`, `ServiceBase`/`IServiceConfiguration`, `DbExtensions`. `Nullref.Analyzers.CommandQueryGenerator` generates the MediatR requests and handlers.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

`Features/Provider`, `Features/Taxonomy`, `Features/ImportRun` (added in steps 7 and 8).

## Conventions

Standard sections 8 to 12 apply. There is no caller identity: the API is open and `UserContextService` is always anonymous (it only carries `TrackingId`).

## Tests

See `…Services.Core.Tests`.

## Known gaps / verification status

- Step 9 tests (174) run on the EF Core InMemory provider. The `ILIKE`/trigram path and `Collate(..., "C")` are not exercised there; they are checked against PostgreSQL 16 in step 11.
- A provider search with no criterion is valid: it lists every active provider (exact count via `ToPagedModel(cacher)`), so the website can show people on load.
- `PagingCriteriaModel` raises `PageNumber`/`PageSize` below 1 to 1 instead of rejecting them (so only a page size above 100 is a 422).
- `ProviderModel.Taxonomies` lists the primary slot first, then slot order.
