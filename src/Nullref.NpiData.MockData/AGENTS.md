# AGENTS.md

## What this is

Class library with a small deterministic provider fixture for tests. No `Main`, no appsettings.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

`MockDataSeeder` (step 9).

## Conventions

One seeded RNG, dates relative to today (UTC), idempotent by natural key. **Deliberate deviation:** there is no `MockData.TestHarness`; the importer with `--limit` and the checked-in sample CSV does that job.

## Tests

Used by the service and API tests.

## Known gaps / verification status

- Empty until step 9.
