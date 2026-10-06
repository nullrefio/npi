# AGENTS.md

## What this is

Deployment of npidata.cc to the shared Lightsail server, modelled on jacksontherapy's: the
projects are published locally by `../deploy.bat`, uploaded as one archive, and run as
PostgreSQL 16 (`postgres`), the migration runner (`migrate`) and the API (`np-api`).
**There is no web or certbot service here**: jackson-coker's nginx serves the website's static
files from `~/npi/dist` and proxies `/api/` (API and Swagger UI) to `np-api` over the external
`shared-web` network. The matching `npidata.cc` blocks live in `C:\code\jackson-coker\deploy\nginx.conf`.

Full runbook (DNS, certificate, importing the data): [`README-shared-server.md`](README-shared-server.md).
Master rules: [`../AGENTS.md`](../AGENTS.md).

## Files

- `docker-compose.yml`, `Dockerfile.api`, `Dockerfile.migrations`: copied to the server by `../deploy.bat`.
- `.env.example`: the server's `~/npi/.env` (`POSTGRES_PASSWORD` only; no JWT, the API is open).
- `../deploy.bat`, `../reset-db.bat`, `../server-import.bat`: deploy, wipe the server database, run the importer against the server database from this machine.

## Known gaps / verification status

- **Not run end to end.** The files were written by reading the jacksontherapy and jackson-coker
  setups; no Docker daemon or SSH access was available. Run `deploy.bat` once and check
  `docker compose ps` / `logs` on the server.
- The Postgres host port is **5440** (set by you).
- The shortage map loads `/geo/us-counties.geojson` (about 940 KB, 160 KB compressed) and `/geo/us-states.geojson` from the website's `dist`. In `C:\code\jackson-coker\deploy\nginx.conf` (not in this repo, not edited) the `npidata.cc` block should add `application/geo+json` to `gzip_types` (nginx may not know `.geojson` and would send it uncompressed as `application/octet-stream`, which still works) and give `/geo/` a long `expires`. `deploy/nginx.conf` and `Dockerfile.web` here are the older single-container variant and were left as they were.
- The importer is not a container: run it with `../server-import.bat`.
- The API trusts forwarded headers (`ForwardedHeaders__Enabled=true`) only because nginx sits in
  front of it; never publish the API port.
