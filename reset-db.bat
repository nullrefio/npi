@echo off
setlocal enabledelayedexpansion

REM =====================================================================
REM  DESTRUCTIVE: drops and re-creates the npidata Postgres database on
REM  Lightsail from scratch (wipes ALL data in the pgdata volume - that
REM  includes the whole imported NPPES dataset), then re-runs the EF Core
REM  migrations. The database comes back EMPTY: re-load it afterwards with
REM  server-import.bat (see deploy\README-shared-server.md).
REM
REM  Uses the same connection settings as deploy.bat - edit ONCE if those
REM  ever change, and keep both files in sync.
REM =====================================================================
set LIGHTSAIL_HOST=ubuntu@54.85.141.228
set SSH_KEY=C:\temp\Lightsail-JandC.pem
set REMOTE_DIR=npi
REM =====================================================================

echo.
echo *** WARNING: this will PERMANENTLY DELETE all data in the remote  ***
echo *** npidata Postgres database on %LIGHTSAIL_HOST%.                ***
echo *** The site will have no providers until you re-import the data. ***
echo.
set /p CONFIRM="Type YES (all caps) to continue: "
if not "%CONFIRM%"=="YES" (
  echo Aborted - no changes made.
  exit /b 1
)

icacls "%SSH_KEY%" /inheritance:r >nul
icacls "%SSH_KEY%" /grant:r "%USERNAME%:R" >nul

set SSHFLAGS=-i "%SSH_KEY%" -o BatchMode=yes -o ConnectTimeout=20 -o StrictHostKeyChecking=accept-new

REM Upload the repo's docker-compose.yml first: the containers are recreated from the file on the server,
REM so without this a changed image tag (for example a PostgreSQL major version) would not take effect.
scp %SSHFLAGS% "%~dp0deploy\docker-compose.yml" %LIGHTSAIL_HOST%:%REMOTE_DIR%/docker-compose.yml
if errorlevel 1 goto :error

echo.
echo === [1/3] Stopping the stack and deleting the postgres data volume ===
set ATTEMPTS=5
:retry1
ssh %SSHFLAGS% %LIGHTSAIL_HOST% "cd %REMOTE_DIR% && docker compose down -v --remove-orphans" <nul
if errorlevel 1 (
  set /a ATTEMPTS-=1
  if !ATTEMPTS! gtr 0 ( echo   connection dropped, retrying... & goto :retry1 )
  goto :error
)

REM "down -v" removes every container in deploy\docker-compose.yml (postgres,
REM migrate, api) plus the named "pgdata" volume - the actual database files,
REM so this is a real drop. This project has no web/certbot service of its
REM own (jackson-coker's nginx serves npidata.cc), so "down -v" here never
REM touches any other site's containers or certs. .env on the server is
REM untouched, so POSTGRES_PASSWORD stays the same.

echo.
echo === [2/3] Recreating containers: fresh Postgres, then migrations ===
set ATTEMPTS=5
:retry2
ssh %SSHFLAGS% %LIGHTSAIL_HOST% "cd %REMOTE_DIR% && docker compose up -d --build" <nul
if errorlevel 1 (
  set /a ATTEMPTS-=1
  if !ATTEMPTS! gtr 0 ( echo   connection dropped, retrying... & goto :retry2 )
  goto :error
)

echo.
echo === [3/3] Container status ===
ssh %SSHFLAGS% %LIGHTSAIL_HOST% "cd %REMOTE_DIR% && docker compose ps" <nul

echo.
echo === Database reset complete (empty - run server-import.bat to load the data) ===
echo Visit: https://npidata.cc
goto :eof

:error
echo.
echo *** DB RESET FAILED - see the error above ***
echo *** Check state with:
echo ***   ssh -i "%SSH_KEY%" %LIGHTSAIL_HOST% "cd %REMOTE_DIR% ^&^& docker compose ps"
echo *** and logs with:
echo ***   ssh -i "%SSH_KEY%" %LIGHTSAIL_HOST% "cd %REMOTE_DIR% ^&^& docker compose logs migrate api"
exit /b 1
