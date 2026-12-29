# AGENTS.md

## What this is

The **local** Docker Desktop run of Nullref.NpiData: the API and an nginx container that serves the built
website and proxies `/api/` (API and Swagger) to it. **There is no database container**: the API connects to
the PostgreSQL already running on the developer's machine (`npi`, as `host.docker.internal`). Same shape as the
server deployment in `..\`, but built from source inside Docker.

Run it with `install.ps1` (or `install.bat`). Runbook: [`README.md`](README.md). Master rules: [`../../AGENTS.md`](../../AGENTS.md).

## Files

- `Dockerfile` (targets `api`, `web`, `migrate`), `Dockerfile.dockerignore`, `nuget.docker.config`, `docker-compose.yml`, `.env.example`.
- `install.ps1` / `install.bat`: check Docker and database reachability, build, start, wait, open the site.
- Reuses `..\nginx.conf` for the `web` image.

## Known gaps / verification status

- **Not run end to end.** Written without a Docker daemon; run `install.ps1` once and fix what it reports.
- Never add a Postgres service here; the database is the one on the host. `migrate` is opt-in (`-Migrate`, compose profile).
- The host Postgres must accept connections from Docker's network (`listen_addresses`, `pg_hba.conf`, firewall).
- Data is loaded with `..\..\import-all-local.bat`, not from Docker.
- `Dockerfile` keeps one instruction per `RUN` because `.gitattributes` checks files out as CRLF.
- `.env` is local only; make sure the root `.gitignore` covers `deploy/local/.env`.

- 2026-12-29 (asked by the user): the local stack builds Debug (`BUILD_CONFIGURATION=Debug` in `.env`), and a Debug build does not throttle requests (`RateLimiting:Enabled` defaults to false). Release, and so production, still throttles. Remove the `.env` line and re-run `install.ps1` to go back.
