# AGENTS.md

## What this is

A server template for NPI Data: `docker-compose.yml` runs PostgreSQL 17, the migration runner, the API
and the website (nginx). Master rules: [`../AGENTS.md`](../AGENTS.md).

## Set up

1. Copy `.env.example` to `.env` in this folder and fill it in.
2. `docker compose up -d --build`
3. Open `http://<server>:8080`. For HTTPS, put a TLS proxy in front, and configure forwarded headers
   so the per-IP rate limit still sees the visitor's address.
4. Load data with the importer (see `../src/Nullref.NpiData.Import/AGENTS.md`). Postgres listens on the
   server's loopback only (port 5433), so use an SSH tunnel from another machine.

The `Nullref.*` packages restore from https://nuget.nullref.io. For one machine with its own PostgreSQL, use [`local/`](local/README.md).

## Operations (plan W1)

- `backup.sh`: nightly `pg_dump -Fc` of `npidata` **without the `stage` schema** (the importer rebuilds it), 7 daily and 4 weekly dumps kept in `BACKUP_DIR` (default `/var/backups/npidata`: **mount a disk other than the database volume there**), a `.counts` sidecar with key row counts, and an optional off-host copy through `OFFSITE_CMD` (any command that takes `$FILE`, for example an `aws s3 cp`). Raw source files are not backed up: they can be downloaded again and their SHA-256 is on `import_run`.
- `backup.sh` prunes old dumps with `{ ls -1t ... || true; } | tail -n +N`; the `|| true` matters because the script runs with `pipefail` and an empty backup directory made `ls` fail and stop the run (found and fixed 2026-10).
- `restore-test.sh`: monthly. Restores the newest daily dump into a scratch database, runs the migration runner against it, compares row counts with the sidecar (1% tolerance), drops the scratch database, and writes the date to `$BACKUP_DIR/restore-test.last`.
- `check-disk.sh`: daily. Alerts under 15% free on the Docker volume path and the backup disk.
- All three read `~/npi/.env` (`POSTGRES_PASSWORD`, `OPS_WEBHOOK_URL`) and post to the webhook on failure. Run them with `bash`. Crontab for the deploy user:

  ```
  30 2 * * *  bash ~/npi/backup.sh        >> ~/npi/logs/backup.log 2>&1
  15 6 * * *  bash ~/npi/check-disk.sh    >> ~/npi/logs/check-disk.log 2>&1
  0 4 1 * *   bash ~/npi/restore-test.sh  >> ~/npi/logs/restore-test.log 2>&1
  ```
- `OPS_WEBHOOK_URL` (in `~/npi/.env`) reaches the API as `Ops__WebhookUrl`: a Slack-style incoming webhook, or an email relay taking `{"text": ...}`. Empty means alerts are only logged. The API itself raises the stale-source alert (`StaleSourceAlertService`); the importer's `check-health` (see `../check-health.bat`) covers the importing machine's disk.
- The API writes rolling logs to `~/npi/logs` (mounted at `/app/logs`, 30 days). Client IP is in the request and rate-limit logs only.
- Docker's own copy of the API console output carries warnings and errors only (`Serilog__WriteTo__0__Args__restrictedToMinimumLevel: Warning` in the compose file) and is capped at 3 x 10 MB, so the request logs with client IPs live only in the 30-day file sink. The Privacy page states that retention: change both together. Rate-limit rejection warnings (they carry the IP) still reach docker's log, size capped and not age limited.
- **Unreleased features (plan W-D8):** `FEATURE_BULK_VERIFY`, `FEATURE_EXCLUSION_BANNER` and `FEATURE_RECRUITER_SIGNALS` (executive release V6: the six recruiter signal filters; set it only after the legal review of the V6 section in `docs/legal-review-brief.md` is recorded) in `~/npi/.env` (compose maps them to `Features__*`; all default `false`). Set one to `true` only after the legal review outcome is recorded in `src/AGENTS.md`, then `docker compose up -d np-api`. The website reads them from `GET /api/v1/feature`, so no website rebuild is needed.
- **Website contact address:** the legal pages publish an email only if `VITE_CONTACT_EMAIL` is set when the website is built (for example in `src/Nullref.NpiData.Website/.env.local`, which git ignores). Not set yet.
- **Removal requests** (hide a street address): run on a machine that can reach the database, `Nullref.NpiData.Import suppress --Npi=<npi> --Practice=true --Mailing=true --Reason="<why>" --ReviewedBy="<who>"` (`--Remove=true` undoes it). See `src/Nullref.NpiData.Import/AGENTS.md`.
## Not verified

The template and the operations scripts have not been run end to end. The scripts assume an install
folder of `~/npi`; check the paths at the top of each before scheduling them.
