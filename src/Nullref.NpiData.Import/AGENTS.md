# AGENTS.md

## What this is

Console importer for the NPPES monthly CSV and the NUCC taxonomy CSV: `profile`, `import`, `import-taxonomy`.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

| File | Role |
|---|---|
| `Program.cs` | Command line (`--Name=value` options, standard configuration), exit codes |
| `NppesColumns.cs`, `NppesHeader.cs` | The 330 column names; strict header check (missing, unknown, duplicate columns stop the run; order does not matter) |
| `NppesFileReader.cs` | Streams records with CsvHelper; reports the byte offset after every record so a run can resume |
| `Normalizer.cs`, `NppesRowMapper.cs`, `NppesProvider.cs` | Cleaning, derived columns, rejects. `<UNAVAIL>` and empty become null; dates are `MM/dd/yyyy` UTC; phones are digits only |
| `SourceHasher.cs` | `source_hash`. **Changing the field list rewrites every row on the next import**; a golden test pins it |
| `StageColumns.cs`, `BatchMerger.cs` | Binary `COPY` into `stage.*`, then set-based merge in one transaction per batch |
| `NppesImporter.cs`, `ImportOptions.cs` | Orchestration and the `import_run` / `import_run_error` bookkeeping |
| `ProfileCommand.cs` | `profile`: what an import would do, with no database |
| `NuccTaxonomyImporter.cs` | `import-taxonomy`: NUCC CSV into `taxonomy`, upsert by `Code` through EF |

## Commands

```
dotnet run -c Release --project Nullref.NpiData.Import -- profile --File=<csv> [--Limit=N]
dotnet run -c Release --project Nullref.NpiData.Import -- import  --File=<csv> [--Limit=N] [--DryRun=true]
                                                                [--BatchSize=50000]
                                                                [--StartOffset=N --StartRow=N --MaxSeconds=N]
```

`File` (the NPPES CSV) and `TaxonomyFile` (the NUCC CSV) are normal settings: `appsettings.json` leaves them empty,
the gitignored `appsettings.development.json` holds the local paths (Debug builds), and `--File=<csv>` /
`--TaxonomyFile=<csv>` on the command line (or `File` / `TaxonomyFile` environment variables) override them, so
`--File` is optional when the setting is filled in.

The connection string is `ConnectionStrings__Default`. The database must already be migrated (`rebuild-db.bat`
for a local one). `import` prints `ROWS=... INSERTED=... UPDATED=... UNCHANGED=... REJECTED=...` and then either `DONE`
or `NEXT_OFFSET=<n> NEXT_ROW=<n>`; pass those as `--StartOffset` and `--StartRow` to resume. Offsets are always at a
record boundary. `--MaxSeconds` ends the run after the batch in progress, for hosts that limit one command's run time.
Exit codes: 0 ok, 1 failure, 2 usage, 3 the file is not an NPPES file (header mismatch).

## Conventions

**Deliberate deviation, do not fix back:** the importer writes with Npgsql binary `COPY` and set-based SQL, not EF
`SaveChanges` or the service layer, because the file has about 9.5 million providers. EF is used only for
`import_run` and `import_run_error`. Column names for `COPY` are hand-written in `StageColumns` and a test compares them
with the EF model, so an entity change that is not mirrored fails a test.

- A row that cannot be imported (bad NPI, bad date, bad entity or sex code, wrong column count) is **rejected and
  counted**, never fatal. The first 1,000 per run are kept in `import_run_error`.
- A NPI that appears twice in one batch: the later row wins, the earlier is counted as rejected.
- Values longer than their column are cut and counted (`profile` shows the counts per column).
- Unchanged rows (same `source_hash`) are not written at all, so `provider.last_import_run_id` is the last run that
  *changed* the row, not the last run that saw it.
- Never run the migration runner while an import is running (it recreates `stage.*`).
- `provider.npi` uses the non-deterministic `ci_collation`, which PostgreSQL cannot hash-join. The merge SQL joins
  batch tables under `COLLATE "C"` and touches `public.provider` only through the unique `npi` index. See `BatchMerger`.

## Run counts

When a run succeeds, `NppesImporter` stores `TotalProviders`, `IndividualCount` and `OrganizationCount` on the `ImportRun` (one `count(*) FILTER` query in `BatchMerger.CountProviders`) before marking it Succeeded. The home page reads them.

## Tests

`Nullref.NpiData.Import.Tests`: unit tests need nothing. The PostgreSQL tests are skipped unless
`NPI_TEST_CONNECTION` points at a migrated **scratch** database (they empty the provider tables).

## Known gaps / verification status

- Verified on the first 300,000 rows of the real May 2026 file (`profile`: 0 rejects, 0 truncations; `import` into
  PostgreSQL 16.15: 300,000 inserted in 49 s, repeat run 300,000 unchanged in 24 s, Release build, `fsync=off` scratch
  database). **The full 9,551,447 row load has NOT been run yet**: the development sandbox had under 1 GB of disk,
  so it was not possible to load the complete file there. Run it on a real machine, record the time here, and check
  `SELECT count(*) FROM provider` equals the file's row count minus rejects (step 5 "done when").
- `import-taxonomy --TaxonomyFile=nucc_taxonomy_NNN.csv` (or the `TaxonomyFile` setting) (download from https://nucc.org, "Code Set" > CSV). Columns are found by name, so
  added NUCC columns do not matter; `Code` and `Classification` are required, `Display Name` falls back to
  `Classification - Specialization`. The version is read from the file name (`..._250.csv`) and stored in the run's `Message`.
  Codes missing from a newer file are kept. **Tested only on a hand-made sample**: the real NUCC file could not be
  downloaded in the development sandbox. Run it once on the real file and check `Rejected` is 0.
