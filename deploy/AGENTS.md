# AGENTS.md

## What this is

Deployment of npidata.cc to the shared Lightsail server, modeled on jacksontherapy's: the
projects are published locally by `../deploy.bat`, uploaded as one archive, and run as
PostgreSQL 17 (`postgres`, image `postgres:17-alpine`, matching the local database; a major-version change needs a fresh volume, see `reset-db.bat`), the migration runner (`migrate`) and the API (`np-api`).
**There is no web or certbot service here**: jackson-coker's nginx serves the website's static
files from `~/npi/dist` and proxies `/api/` (API and Swagger UI) to `np-api` over the external
`shared-web` network. The matching `npidata.cc` blocks live in `C:\code\jackson-coker\deploy\nginx.conf`.

Full runbook (DNS, certificate, importing the data): [`README-shared-server.md`](README-shared-server.md).
Master rules: [`../AGENTS.md`](../AGENTS.md).

## Files

- `docker-compose.yml`, `Dockerfile.api`, `Dockerfile.migrations`: copied to the server by `../deploy.bat`.
- `.env.example`: the server's `~/npi/.env` (`POSTGRES_PASSWORD`, and optionally `OPS_WEBHOOK_URL`; no JWT, the API is open).
- `backup.sh`, `restore-test.sh`, `check-disk.sh`: server cron jobs, see Operations below.
- `../deploy.bat`, `../reset-db.bat`, `../server-import.bat`: deploy, wipe the server database, run the importer against the server database from this machine.
- `../push-db-to-server.bat` + `restore-dump.sh`: dump the local `npi` database (`pg_dump -Fc`, no `stage` schema, no owners), upload it, and on the server restore it as the production user into `npidata_new`, compare counts, then swap it in as `npidata` (old one kept as `npidata_old_<stamp>`, never dropped by the script). Refuses while an import is running. Not run end to end yet.

## Operations (plan W1)

- `backup.sh`: nightly `pg_dump -Fc` of `npidata` **without the `stage` schema** (the importer rebuilds it), 7 daily and 4 weekly dumps kept in `BACKUP_DIR` (default `/var/backups/npidata`: **mount a disk other than the database volume there**), a `.counts` sidecar with key row counts, and an optional off-host copy through `OFFSITE_CMD` (any command that takes `$FILE`, for example an `aws s3 cp`). The raw source files in `D:\npi\sources` are not backed up: they can be downloaded again and their SHA-256 is on `import_run`.
- `backup.sh` prunes old dumps with `{ ls -1t ... || true; } | tail -n +N`; the `|| true` matters because the script runs with `pipefail` and an empty backup directory made `ls` fail and stop the run (found and fixed 2026-10).
- `restore-test.sh`: monthly. Restores the newest daily dump into a scratch database, runs the migration runner against it, compares row counts with the sidecar (1% tolerance), drops the scratch database, and writes the date to `$BACKUP_DIR/restore-test.last`.
- `check-disk.sh`: daily. Alerts under 15% free on the Docker volume path and the backup disk.
- All three read `~/npi/.env` (`POSTGRES_PASSWORD`, `OPS_WEBHOOK_URL`) and post to the webhook on failure. `deploy.bat` uploads them (run with `bash`, no executable bit needed). Crontab for the deploy user:

  ```
  30 2 * * *  bash ~/npi/backup.sh        >> ~/npi/logs/backup.log 2>&1
  15 6 * * *  bash ~/npi/check-disk.sh    >> ~/npi/logs/check-disk.log 2>&1
  0 4 1 * *   bash ~/npi/restore-test.sh  >> ~/npi/logs/restore-test.log 2>&1
  ```
- `OPS_WEBHOOK_URL` (in `~/npi/.env`) reaches the API as `Ops__WebhookUrl`: a Slack-style incoming webhook, or an email relay taking `{"text": ...}`. Empty means alerts are only logged. The API itself raises the stale-source alert (`StaleSourceAlertService`); the importer's `check-health` (see `../check-health.bat`) covers the local `D:\npi` disk.
- The API writes rolling logs to `~/npi/logs` (mounted at `/app/logs`, 30 days). Client IP is in the request and rate-limit logs only.
- Docker's own copy of the API console output carries warnings and errors only (`Serilog__WriteTo__0__Args__restrictedToMinimumLevel: Warning` in the compose file) and is capped at 3 x 10 MB, so the request logs with client IPs live only in the 30-day file sink. The Privacy page states that retention: change both together. Rate-limit rejection warnings (they carry the IP) still reach docker's log, size capped and not age limited.
- **Unreleased features (plan W-D8):** `FEATURE_BULK_VERIFY`, `FEATURE_EXCLUSION_BANNER` and `FEATURE_RECRUITER_SIGNALS` (executive release V6: the six recruiter signal filters; set it only after the legal review of the V6 section in `docs/legal-review-brief.md` is recorded) in `~/npi/.env` (compose maps them to `Features__*`; all default `false`). Set one to `true` only after the legal review outcome is recorded in `src/AGENTS.md`, then `docker compose up -d np-api`. The website reads them from `GET /api/v1/feature`, so no website rebuild is needed.
- **Website contact address:** the legal pages publish an email only if `VITE_CONTACT_EMAIL` is set when `deploy.bat` runs `npm run build` (for example in `src/Nullref.NpiData.Website/.env.local`, which git ignores). Not set yet.
- **Removal requests** (hide a street address): run on a machine that can reach the database, `Nullref.NpiData.Import suppress --Npi=<npi> --Practice=true --Mailing=true --Reason="<why>" --ReviewedBy="<who>"` (`--Remove=true` undoes it). See `src/Nullref.NpiData.Import/AGENTS.md`.
- **Last successful restore test: never run on the server.** Update this line with the date `restore-test.sh` prints. On 2026-10-19 the backup and restore-test logic was exercised once in a cloud container against a local PostgreSQL 16 with a stand-in for `docker compose exec`; that found the prune bug above. The real compose stack, cron and mount are still unverified.
- **External uptime check:** not registered yet. Point any uptime service at `https://npidata.cc/api/health` (503 when the database is down; 200 for Healthy and Degraded) and note the service here.

## Known gaps / verification status

- **Not run end to end.** The files were written by reading the jacksontherapy and jackson-coker
  setups; no Docker daemon or SSH access was available. Run `deploy.bat` once and check
  `docker compose ps` / `logs` on the server.
- The Postgres host port is **5440** (set by you).
- The shortage map loads `/geo/us-counties.geojson` (about 940 KB, 160 KB compressed) and `/geo/us-states.geojson` from the website's `dist`. In `C:\code\jackson-coker\deploy\nginx.conf` (not in this repo, not edited) the `npidata.cc` block should add `application/geo+json` to `gzip_types` (nginx may not know `.geojson` and would send it uncompressed as `application/octet-stream`, which still works) and give `/geo/` a long `expires`. `deploy/nginx.conf` and `Dockerfile.web` here are the older single-container variant and were left as they were.
- The importer is not a container: run it with `../server-import.bat`.
- **The ops scripts and the log mount were not run** (no Docker or PostgreSQL in the build VM; they pass `bash -n`). Run `backup.sh` and `restore-test.sh` once by hand on the server before trusting the cron entries, and create `~/npi/logs` (deploy.bat does) before the first `docker compose up` so Docker does not create it as root.
- The API trusts forwarded headers (`ForwardedHeaders__Enabled=true`) only because nginx sits in
  front of it; never publish the API port.
