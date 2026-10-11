# AGENTS.md

## What this is

Tests for the importer: header contract, normalizer, row mapping, hash stability, the weekly updater (page parser, planning, history), the deactivation report reader and applier.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Enrichment framework tests (`Sources/`)

`StubSource` is a made-up source (NPI, label, a DOB column that must never be read, phone, optional ZIP, date). `SourceFrameworkTests` covers the header
contract (missing / unknown / duplicate / aliased / reordered / BOM / optional), the whitelist, the SSN guard (hyphenated and bare nine digits rejected, ZIP+4 and
EINs accepted, the value never echoed), value parsing, the comma and pipe readers and the profiler. `SnapshotImporterTests` runs the stub against a real
database: replace, unmatched, rejected rows on the run, idempotent re-run, rollback when the merge fails, dry run, `--Limit`, wrong header. Every enrichment
source added later brings `Samples/<source>-sample.csv` (real header, about 20 synthetic rows) and its own mapper and merge tests here.

## Layout

`Samples/nppes-sample.csv` carries the real NPPES header and about 20 synthetic rows. `Samples/npi-files-page.html` is a copy of the real CMS download page (September 2026) that the page parser test reads; refresh it if CMS changes the page.

## Conventions

- No Testcontainers (outside the standard test stack; ask first).

## Tests

The PostgreSQL tests (`[PostgresFact]`) run only when `NPI_TEST_CONNECTION` points at a migrated scratch database; they empty the provider and import tables.

## Known gaps / verification status

- Empty until step 5a.

## Running the PostgreSQL tests

Set `NPI_TEST_CONNECTION` to a migrated scratch database. **Run the test projects that use it one at a time** (`dotnet test <project>`, not the whole solution in one command): the `Postgres` collection serializes tests inside one assembly only, and two assemblies emptying the same tables in parallel fail each other (foreign key and missing-row errors that are not real failures). Apply the migrations first with the migration runner (`ConnectionStrings__Default=... dotnet run --project Nullref.NpiData.DataStorage.Migrations`).
