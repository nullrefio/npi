@echo off
setlocal

REM =====================================================================
REM  Rebuild the LOCAL npidata database from empty: drop it, create it,
REM  apply the EF migrations, then the embedded Scripts/Always/*.sql
REM  (pg_trgm, trigram indexes, importer staging tables).
REM
REM  DESTRUCTIVE: every row in the target database is lost. The migration
REM  runner refuses any host other than this machine, so this script can
REM  not be pointed at a server by accident.
REM
REM  Connection string: set ConnectionStrings__Default before running, or
REM  accept the local default below. Re-load the data afterwards with
REM    dotnet run --project src\Nullref.NpiData.Import -- import --file <csv>
REM =====================================================================

set ROOT=%~dp0
set MIGRATIONS_PROJ=%ROOT%src\Nullref.NpiData.DataStorage.Migrations\Nullref.NpiData.DataStorage.Migrations.csproj

if not defined ConnectionStrings__Default set ConnectionStrings__Default=Host=localhost;Database=npidata;Username=postgres;Password=postgres

echo.
echo *** WARNING: this DROPS the database named in ConnectionStrings__Default ***
echo *** on the local PostgreSQL server and recreates it empty.               ***
echo.
set /p CONFIRM="Type YES (all caps) to continue: "
if not "%CONFIRM%"=="YES" (
  echo Aborted - no changes made.
  exit /b 1
)

echo.
echo === Dropping, recreating and migrating ===
dotnet run --project "%MIGRATIONS_PROJ%" -- --Recreate=true
if errorlevel 1 goto :error

echo.
echo === Rebuild complete ===
goto :eof

:error
echo.
echo *** REBUILD FAILED - see the error above ***
exit /b 1
