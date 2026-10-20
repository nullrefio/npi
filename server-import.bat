@echo off
setlocal

REM =====================================================================
REM  Run the NPI importer on THIS machine against the LIVE Lightsail
REM  database (the importer is not a container on the server: the full
REM  NPPES file is ~11 GB unpacked). Same idea as jacksontherapy's
REM  rebuild-db.bat, but it only imports - it never drops anything.
REM
REM  Any arguments go straight to the importer, for example:
REM    server-import.bat import --file D:\npi\npidata_pfile_20050523-20260906.csv
REM    server-import.bat update                (weekly incremental update)
REM    server-import.bat update --DryRun=true
REM  See update-npi.bat for what each mode does.
REM
REM  Needs the server's Postgres port open in the Lightsail firewall
REM  (5440/TCP, scoped to your own IP - see deploy\README-shared-server.md).
REM  The password is the POSTGRES_PASSWORD from ~/npi/.env on the server:
REM  set NPI_SERVER_PASSWORD first, or you will be asked for it. It is never
REM  stored in this repo.
REM =====================================================================
set NPI_SERVER_HOST=54.85.141.228
set NPI_SERVER_PORT=5440
REM =====================================================================

set ROOT=%~dp0
set IMPORT_PROJ=%ROOT%src\Nullref.NpiData.Import\Nullref.NpiData.Import.csproj

if "%~1"=="" (
  echo Usage: server-import.bat ^<importer arguments^>, e.g. import --file ^<csv^>  or  update
  exit /b 2
)

if not defined NPI_SERVER_PASSWORD set /p NPI_SERVER_PASSWORD="Server POSTGRES_PASSWORD: "
if not defined NPI_SERVER_PASSWORD (
  echo No password given - nothing was run.
  exit /b 1
)

echo.
echo *** This writes to the LIVE npidata database on %NPI_SERVER_HOST%:%NPI_SERVER_PORT% ***
set /p CONFIRM="Type YES (all caps) to continue: "
if not "%CONFIRM%"=="YES" (
  echo Aborted - nothing was run.
  exit /b 1
)

set ConnectionStrings__Default=Host=%NPI_SERVER_HOST%;Port=%NPI_SERVER_PORT%;Database=npidata;Username=npidata;Password=%NPI_SERVER_PASSWORD%;Timeout=30;Command Timeout=300

dotnet run -c Release --project "%IMPORT_PROJ%" -- %*
exit /b %errorlevel%
