# Full-load runbook

The checklist for loading the real data on the production machine. The cloud container used for development has no room or network for it, so **a full NPPES load (about 9.5 million providers) has never been run end to end**. Everything below is the order to do it in and what to look at, not a record of a run. Fill in the "result" column as you go.

Read first: `src/Nullref.NpiData.Import/AGENTS.md` (commands, the mass-change guard, `refresh-all`), `deploy/AGENTS.md` (backup, restore test, disk checks).

## 0. Before you start

| Check | How | Result |
|---|---|---|
| Free disk for the database, the stage schema and the unpacked file (the full NPPES CSV is about 10 GB unpacked; plan 60 GB free) | `check-disk.sh` or `df -h` | |
| Database migrated | `rebuild-db.bat` (local) or the migrations container | |
| Connection string set | `ConnectionStrings__Default` | |
| Backup directory is on a different disk from the database | `deploy/AGENTS.md` | |

## 1. NPPES taxonomy, then the monthly full file

1. `dotnet run -c Release --project Nullref.NpiData.Import -- import-taxonomy --TaxonomyFile=<nucc csv>`
2. Download the monthly full file from `https://download.cms.gov/nppes/NPI_Files.html`. Keep the zip's SHA-256; it is recorded on the run.
3. Dry run: `... -- profile --File=<csv> --Limit=100000` (header check and row shape, no database).
4. Load: `... -- import --File=<csv>`. It commits 50,000-row batches. It prints `NEXT_OFFSET` and `NEXT_ROW` when stopped early; pass them as `--StartOffset` and `--StartRow` to resume. Use `--MaxSeconds=N` on a host with a run limit.
   - The first load has no baseline, so the mass-change guard checks nothing. Every later full file is checked before the first batch is written (size, a 20-place sample, see the Import AGENTS.md). A refusal says "Nothing was changed"; use `--AcceptMassChange=true` only when you know the change is real.
5. Then `update` to bring it to the current week: `update-npi.bat` (add `--DryRun=true` first). Schedule it weekly: `schedule-weekly-update.bat`.

| Check after the load | Expected | Result |
|---|---|---|
| `ROWS` and `INSERTED` | about 9.5 million, 0 `REJECTED` or a small, explainable number | |
| `import_run` row | status Succeeded, file size and hash filled | |
| `GET /api/health` | `databaseReachable` true | |
| Sex code `U` rows | stored as Unknown (a fix from the 50% sample run) | |

## 2. Enrichment sources

Put the files in one folder, named after their source (`OigLeie.csv`, `CmsPartDByProvider_2023.csv`, `StateBoardDe.csv`). Use `... -- sources` for the names and `refresh-all --Directory=<folder> --DryRun=true` to see the plan, then run it without `--DryRun`. It downloads nothing. The registered sources and where each file comes from are on the website's `/sources` page and in `docs/profile-*.md`. Delaware's file must be the `rows.csv?accessType=DOWNLOAD` export. To load one file only, add `--Only=<Source>` (several with commas, for example `--Only=StateBoardDe,OigLeie`); add `--Force=true` to reload a file that was already loaded.

After it: open `/sources` (or `GET /api/v1/source`). Every source should read Up to date. A source that is Missing or Stale is one that did not load or is older than its cadence in `appsettings.json`. `/api/health` reads Degraded until every monitored source has loaded once; that is expected on a fresh install.

## 3. Things not measured yet (do these on the real data)

- `EXPLAIN (ANALYZE)` for the common searches: name plus state, ZIP radius, specialty plus county, the secondary-location variants. The target is about 300 ms (`PLAN.md`). Add indexes or derived columns where it is not met and record them.
- The by-service reducer (9.8 million rows) and Open Payments aggregation: peak memory and run time.
- Match shares per source on the full registry (the 50% sample gave the figures in `STATUS-enrichment-2.md`). The `/sources` page shows the real ones after each load.
- Geolocation: the real gateway was not reachable during development.

## 4. Backup and restore, once, by hand

1. `bash ~/npi/backup.sh` and check the dump, the `.counts` sidecar and the pruning of old dumps.
2. `bash ~/npi/restore-test.sh`. It restores into a scratch database, migrates, compares counts within 1% and drops it. Write its date into `deploy/AGENTS.md` ("Last successful restore test").
3. Install the cron entries only after both pass. The scripts were exercised once in a cloud container against a local PostgreSQL 16 with a stand-in for `docker compose exec`; the real compose stack was not.

## 5. Browser check

With the API running and the website built, open `/`, `/search`, a provider page, `/shortage-areas` (the WebGL map; check it renders on the target browser), `/sources`, `/about` and `/documentation`. On 2026-10-19 these loaded without console errors against a 14-provider database in Chromium (software WebGL), including a phone-width `/sources`; the full-size data and real GPUs were not checked.
