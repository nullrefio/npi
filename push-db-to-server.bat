@echo off
setlocal enabledelayedexpansion

REM =====================================================================
REM  Copy the LOCAL npi database to the LIVE server and make it the
REM  production npidata database.
REM
REM    1. pg_dump -Fc (custom format, already compressed) of the local npi
REM       database, without the importer's stage schema, no owners or ACLs
REM    2. the dump is test-listed, and row counts are written beside it
REM    3. scp to the server, SHA-256 checked on both ends
REM    4. deploy\restore-dump.sh on the server restores it as the production
REM       user npidata (password from ~/npi/.env on the server - it is never
REM       typed or stored here) into a scratch database, compares counts,
REM       then swaps it in. The previous production database is kept as
REM       npidata_old_<timestamp>; nothing is dropped for you.
REM
REM  The site's API is stopped while this runs (restore takes a long while on
REM  9.8 M providers: expect an hour or more, mostly index builds).
REM
REM    push-db-to-server.bat              dump, upload, restore, swap
REM    push-db-to-server.bat dump-only    stop after step 2 (check the dump first)
REM
REM  Local connection: NPI_PGHOST, NPI_PGPORT, NPI_PGDATABASE, NPI_PGUSER,
REM  NPI_PGPASSWORD (default localhost:5432, npi, postgres/postgres).
REM  Same server settings as deploy.bat - keep them in sync.
REM =====================================================================
set LIGHTSAIL_HOST=ubuntu@54.85.141.228
set SSH_KEY=C:\temp\Lightsail-JandC.pem
set REMOTE_DIR=npi
set DUMP_DIR=D:\npi\backups
REM =====================================================================

set ROOT=%~dp0
if not defined NPI_PGHOST set NPI_PGHOST=localhost
if not defined NPI_PGPORT set NPI_PGPORT=5432
if not defined NPI_PGDATABASE set NPI_PGDATABASE=npi
if not defined NPI_PGUSER set NPI_PGUSER=postgres
if not defined NPI_PGPASSWORD set NPI_PGPASSWORD=postgres
set PGPASSWORD=%NPI_PGPASSWORD%

REM --- find the PostgreSQL client tools -------------------------------
set PGBIN=
where pg_dump >nul 2>&1 && set PGBIN=
if not defined PGBIN (
  where pg_dump >nul 2>&1
  if errorlevel 1 (
    for /d %%D in ("C:\Program Files\PostgreSQL\*") do if exist "%%D\bin\pg_dump.exe" set "PGBIN=%%D\bin\"
  )
)
if not defined PGBIN (
  where pg_dump >nul 2>&1 || ( echo pg_dump.exe not found. Add the PostgreSQL bin folder to PATH. & exit /b 2 )
)
REM Put the PostgreSQL folder on PATH and call the tools by plain name: a quoted path with spaces breaks inside for /f.
REM (One line, no parentheses block: PATH itself can contain parentheses.)
if defined PGBIN set "PATH=%PGBIN%;%PATH%"
set PG_DUMP=pg_dump
set PG_RESTORE=pg_restore
set PSQL=psql

for /f "tokens=3" %%V in ('%PG_DUMP% --version') do set PGVER=%%V
for /f "delims=." %%M in ("%PGVER%") do set PGMAJOR=%%M
echo Local client tools: PostgreSQL %PGVER%

if not exist "%SSH_KEY%" ( echo SSH key not found: %SSH_KEY% & exit /b 2 )
if not exist "%ROOT%deploy\restore-dump.sh" ( echo Missing deploy\restore-dump.sh & exit /b 2 )
if not exist "%DUMP_DIR%" mkdir "%DUMP_DIR%"

echo.
echo *** This replaces the PRODUCTION npidata database on %LIGHTSAIL_HOST% with a copy of ***
echo *** the local %NPI_PGDATABASE% database. The site is down while it restores.          ***
echo *** The old production database is kept on the server as npidata_old_^<timestamp^>.   ***
echo.
if /I "%~1"=="dump-only" (
  echo dump-only: nothing will be uploaded.
) else (
  set /p CONFIRM="Type YES (all caps) to continue: "
  if not "!CONFIRM!"=="YES" ( echo Aborted - nothing was done. & exit /b 1 )
)

icacls "%SSH_KEY%" /inheritance:r >nul
icacls "%SSH_KEY%" /grant:r "%USERNAME%:R" >nul
set SSHFLAGS=-i "%SSH_KEY%" -o BatchMode=yes -o ConnectTimeout=20 -o ServerAliveInterval=30 -o StrictHostKeyChecking=accept-new

for /f %%T in ('powershell -NoProfile -Command "Get-Date -Format yyyyMMdd-HHmmss"') do set STAMP=%%T
set DUMP=%DUMP_DIR%\npi-%STAMP%.dump
set DUMPNAME=npi-%STAMP%.dump
set COUNTS=%DUMP%.counts

echo.
echo === [1/6] Local sanity check ===
set PROVIDERS=
for /f %%N in ('%PSQL% -X -At -h %NPI_PGHOST% -p %NPI_PGPORT% -U %NPI_PGUSER% -d %NPI_PGDATABASE% -c "SELECT count(*) FROM public.provider"') do set PROVIDERS=%%N
if not defined PROVIDERS ( echo Could not read the local database. & exit /b 1 )
echo Local provider rows: %PROVIDERS%
if %PROVIDERS% LSS 1000000 (
  echo Refusing to push: fewer than 1,000,000 providers locally. Is the load finished?
  exit /b 1
)
for /f %%N in ('%PSQL% -X -At -h %NPI_PGHOST% -p %NPI_PGPORT% -U %NPI_PGUSER% -d %NPI_PGDATABASE% -c "SELECT count(*) FROM public.import_run WHERE status = 1"') do set RUNNINGIMPORTS=%%N
if not "%RUNNINGIMPORTS%"=="0" ( echo A local import is still running. Wait for it to finish. & exit /b 1 )

echo.
echo === [2/6] Dumping to %DUMP% (custom format, compression level 6) ===
if exist "%COUNTS%" del "%COUNTS%"
for %%T in (provider provider_taxonomy import_run) do (
  for /f %%N in ('%PSQL% -X -At -h %NPI_PGHOST% -p %NPI_PGPORT% -U %NPI_PGUSER% -d %NPI_PGDATABASE% -c "SELECT count(*) FROM public.%%T"') do >>"%COUNTS%" echo %%T %%N
)
%PG_DUMP% -h %NPI_PGHOST% -p %NPI_PGPORT% -U %NPI_PGUSER% -d %NPI_PGDATABASE% -Fc -Z 6 --exclude-schema=stage --no-owner --no-acl -f "%DUMP%"
if errorlevel 1 goto :error
%PG_RESTORE% --list "%DUMP%" > "%DUMP%.list"
if errorlevel 1 goto :error
for /f %%C in ('find /c /v "" ^< "%DUMP%.list"') do set LISTED=%%C
if %LISTED% LSS 50 ( echo The dump lists only %LISTED% entries - not a usable backup. & goto :error )
del "%DUMP%.list"
for %%F in ("%DUMP%") do echo Dump size: %%~zF bytes, %LISTED% entries. Counts in %COUNTS%
if /I "%~1"=="dump-only" ( echo dump-only: done. & exit /b 0 )

echo.
echo === [3/6] Hashing the dump ===
for /f %%H in ('powershell -NoProfile -Command "(Get-FileHash -Algorithm SHA256 -LiteralPath '%DUMP%').Hash.ToLower()"') do set LOCALHASH=%%H
echo SHA-256: %LOCALHASH%

echo.
echo === [4/6] Uploading to the server (this is the long part; it restarts from zero if the connection drops) ===
ssh %SSHFLAGS% %LIGHTSAIL_HOST% "mkdir -p %REMOTE_DIR%/restore" <nul
if errorlevel 1 goto :error
scp %SSHFLAGS% "%ROOT%deploy\restore-dump.sh" %LIGHTSAIL_HOST%:%REMOTE_DIR%/restore-dump.sh
if errorlevel 1 goto :error
scp %SSHFLAGS% "%COUNTS%" %LIGHTSAIL_HOST%:%REMOTE_DIR%/restore/%DUMPNAME%.counts
if errorlevel 1 goto :error
set ATTEMPTS=3
:upload
scp %SSHFLAGS% "%DUMP%" %LIGHTSAIL_HOST%:%REMOTE_DIR%/restore/%DUMPNAME%
if errorlevel 1 (
  set /a ATTEMPTS-=1
  if !ATTEMPTS! gtr 0 ( echo   upload failed, retrying... & goto :upload )
  goto :error
)

echo.
echo === [5/6] Verifying the upload ===
ssh %SSHFLAGS% %LIGHTSAIL_HOST% "cd %REMOTE_DIR%/restore && echo '%LOCALHASH%  %DUMPNAME%' | sha256sum -c -" <nul
if errorlevel 1 ( echo *** Hash mismatch after upload - nothing was restored. *** & goto :error )

echo.
echo === [6/6] Restoring on the server (as the production user, then swapping) ===
ssh %SSHFLAGS% %LIGHTSAIL_HOST% "sed -i 's/\r$//' %REMOTE_DIR%/restore-dump.sh && bash %REMOTE_DIR%/restore-dump.sh $HOME/%REMOTE_DIR%/restore/%DUMPNAME% %PGMAJOR%" <nul
if errorlevel 1 goto :error

echo.
echo === Production npidata replaced. Check https://npidata.cc and https://npidata.cc/api/health ===
echo The uploaded dump is still on the server in ~/%REMOTE_DIR%/restore - delete it when you are happy.
goto :eof

:error
echo.
echo *** PUSH FAILED - see the error above. The live database was only changed if the step-6 swap line was printed. ***
exit /b 1
