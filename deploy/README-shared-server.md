# Sharing the Lightsail server with jackson-coker and the other sites

`npidata.cc` deploys to the **same Lightsail instance** as jackson-coker,
jacksonphysiciansearch, locumtenens, jacksontherapy and the rest
(`ubuntu@54.85.141.228`), as an independent Docker Compose project living in
its own `~/npi` directory on the server. It does **not** run its own nginx or
certbot - jackson-coker's nginx container already owns host ports 80/443, and
two containers can't both bind the same host port, so this site is served as an
extra `server_name` block inside jackson-coker's existing nginx. That nginx
serves the website's static files from `~/npi/dist` and proxies `/api/` (the
REST API **and** Swagger UI at `/api/swagger`) to the `np-api` container over
the shared external Docker network `shared-web`. It is the same pattern as
jacksontherapy (`C:\code\jacksontherapy\deploy\README-shared-server.md`).

`C:\code\npi\deploy.bat` only ever touches this project's own containers
(postgres, migrate, np-api) and this project's `dist/` folder on the server. It
never restarts or rebuilds any other site's containers.

Containers, as in `docker-compose.yml`: `postgres` (database `npidata`, host
port **5440**), `migrate` (one-off), `np-api` (`http://np-api:8080`, never
published to the host).

## One-time server setup (do this once, not per-deploy)

1. **Shared network already exists** (`docker network create shared-web`, done
   when the earlier sites were added). Nothing to do.

2. **Create the server folders and the `.env`.** SSH in and run:
   ```
   mkdir -p ~/npi/dist
   cp /dev/null ~/npi/.env && chmod 600 ~/npi/.env
   echo "POSTGRES_PASSWORD=$(openssl rand -hex 24)" >> ~/npi/.env
   cat ~/npi/.env     # note the password, you need it for server-import.bat
   ```
   Creating `~/npi/dist` yourself matters: if jackson-coker's nginx is started
   first with a bind mount to a folder that does not exist, Docker creates it
   owned by root and `deploy.bat` (running as `ubuntu`) can no longer extract
   into it. `deploy.bat` never touches `.env`.

3. **Deploy jackson-coker** (`C:\code\jackson-coker\deploy.bat`) so the server
   picks up its updated `docker-compose.yml` (a bind mount for `../npi/dist`)
   and `nginx.conf` (the new `npidata.cc` server blocks). Its deploy ends with
   `docker compose restart web`, which loads them. The new site is served over
   plain HTTP at this point (no cert yet).

4. **Deploy this project** (`C:\code\npi\deploy.bat`): `~/npi` gets its compose
   file and Dockerfiles, `dist/` is filled, and postgres, the migrations and
   `np-api` come up on `shared-web`. The database is **empty** until step 8.

   Order matters the first time: step 3 before step 4. After that, any of the
   projects can be redeployed independently in any order.

5. **DNS**: at the registrar for `npidata.cc`, add
   ```
   npidata.cc.      A   54.85.141.228
   www.npidata.cc.  A   54.85.141.228
   ```
   Check with `dig +short npidata.cc` before requesting a certificate.

6. **Issue the certificate.** Certbot is jackson-coker's container, so run it
   from there:
   ```
   cd ~/jackson-coker
   docker compose run --rm --entrypoint certbot certbot certonly \
     --webroot -w /var/www/certbot \
     -d npidata.cc -d www.npidata.cc \
     --email YOUR_REAL_EMAIL --agree-tos --no-eff-email
   ```
   This writes `~/jackson-coker/certbot/conf/live/npidata.cc/` (its own cert,
   like the other unrelated domains).

7. **Cut over to HTTPS**: in `jackson-coker/deploy/nginx.conf`, in the
   `npidata.cc` section, uncomment the `listen 443 ssl` server block and
   replace the HTTP block's content with the redirect (the file has both
   versions marked; keep the `/.well-known/acme-challenge/` location on port
   80). Commit it in the jackson-coker repo and run its `deploy.bat` again.
   Renewal is already handled by jackson-coker's `certbot` service and its
   weekly `docker compose restart web` cron job.

8. **Load the data** (the site shows no providers until you do). The importer
   runs on your own machine against the server database:
   1. In the Lightsail console open **5440/TCP** in the instance firewall,
      scoped to **your own IP**. Close it again when the import is done.
   2. Download the full NPPES file from https://download.cms.gov/nppes/NPI_Files.html
      and unzip it (about 1.1 GB zipped, 11 GB unpacked).
   3. `C:\code\npi\server-import.bat import --file <path to npidata_pfile_*.csv>`
      (it asks for the `POSTGRES_PASSWORD` from `~/npi/.env`, or set
      `NPI_SERVER_PASSWORD` first). The other `update`/refresh modes of the
      importer work the same way, see `update-npi.bat` and `src/Nullref.NpiData.Import`.
   4. Weekly updates afterwards: `server-import.bat update` (open the port
      only while it runs). `schedule-weekly-update.bat` still schedules the
      *local* database only.

## Redeploying after the one-time setup

Just run `deploy.bat`. It rebuilds and restarts `postgres`, `migrate` and
`np-api` (`docker compose up -d --build --force-recreate`) and updates
`~/npi/dist` in place; nginx picks up changed static files without a restart.
Postgres data lives in the `pgdata` volume and survives redeploys.

`reset-db.bat` wipes that volume (the whole imported dataset) and re-runs the
migrations; the database is then empty again until `server-import.bat import`.

## Things to know

- **No auth anywhere.** The API, Swagger UI and the site are public by design
  (see `PLAN-update-deploy.md`). The only protection is the per-IP rate limiter,
  which needs the real client IP: compose sets `ForwardedHeaders__Enabled=true`
  and nginx sets `X-Forwarded-For`. The API port is not published, so nothing
  can bypass nginx.
- **Postgres port 5440** is the host port for this project (the others use 5432-5435). If
  another site on the box already uses it, change it in `docker-compose.yml`
  and `server-import.bat`.
- `Geolocation__BaseUrl` points at `http://geo.nullref.io` (the shared
  Nullref.GeoLocation service, reached over the public internet exactly like
  jacksontherapy does).
- The old single-host files (`Dockerfile.dotnet`, `Dockerfile.web`,
  `nginx.conf`, `nuget.docker.config`) from the first draft are superseded by
  this setup, which builds locally and ships published output like the other
  sites.

## Operations: backups, restore test, alerts (plan W1)

One-time, after the first deploy:

1. Mount a disk (or a separate folder on another volume) at `/var/backups/npidata`, owned by `ubuntu`. Backups on the database volume do not survive losing it.
2. Optionally add `OPS_WEBHOOK_URL=<webhook>` and `OFFSITE_CMD=<command that copies "$FILE" off the host>` to `~/npi/.env`. `OPS_WEBHOOK_URL` is passed to the API; the scripts read both. `chmod 600 ~/npi/.env` stays.
3. Run `bash ~/npi/backup.sh`, then `bash ~/npi/restore-test.sh`, once by hand and read the output.
4. Add the three cron lines from `deploy/AGENTS.md` (`crontab -e`).
5. Register an external uptime check on `https://npidata.cc/api/health`.
