# Run Nullref.NpiData locally in Docker Desktop

Runs the **API** and the **website** (nginx) in Docker against the PostgreSQL that is already on this machine
(database `npi`). It does not create a database and never touches yours unless you pass `-Migrate`.

```
cd C:\code\npi\deploy\local
.\install.ps1
```
or double-click `install.bat`. The first run builds the images (several minutes) and opens http://localhost:8080.

| URL | What |
|---|---|
| http://localhost:8080/ | Website |
| http://localhost:8080/api/swagger | Swagger UI |

## Prerequisites
- Docker Desktop running (Compose v2.17+).
- `C:\code\nullref-nuget` exists (the private Nullref.* packages; change `NULLREF_NUGET_DIR` in `.env` if elsewhere).
- Your Postgres reachable from containers. The script tests this and prints the fix. Normally:
  `listen_addresses = '*'` in `postgresql.conf`, a `pg_hba.conf` line for `172.16.0.0/12`, and the firewall open for Docker.
- Database `npi`, user/password `postgres`/`postgres`, port 5432. Different? Edit `.env` (`DB_PORT`, `DB_NAME`, `DB_USER`, `DB_PASSWORD`).

## Everyday
```
.\install.ps1 -NoBuild      # restart without rebuilding
.\install.ps1 -Migrate      # apply migrations to your database first (opt-in; same runner as rebuild-db.bat)
.\install.ps1 -Down         # stop the containers
docker compose logs -f api  # API logs
```
Data loading is unchanged: use `..\..\import-all-local.bat` as before.
