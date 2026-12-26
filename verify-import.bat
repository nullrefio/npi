@echo off
setlocal

REM =====================================================================
REM  Read-only check of the LOCAL npi database. Writes the full report to
REM  logs\verify-import-<timestamp>.txt and shows it on screen.
REM
REM    verify-import.bat          all checks (about a minute on the full load)
REM    verify-import.bat csv      also counts the NPPES CSV lines to compare with provider rows
REM
REM  Connection: set NPI_PGHOST, NPI_PGPORT, NPI_PGDATABASE, NPI_PGUSER, NPI_PGPASSWORD to override
REM  the local default (localhost:5432, database npi, postgres/postgres).
REM  Nothing is written to the database: the session is read-only.
REM =====================================================================

set ROOT=%~dp0
set NPPES_FILE=D:\npi\npidata_pfile_20050523-20260913.csv

if not defined NPI_PGHOST set NPI_PGHOST=localhost
if not defined NPI_PGPORT set NPI_PGPORT=5432
if not defined NPI_PGDATABASE set NPI_PGDATABASE=npi
if not defined NPI_PGUSER set NPI_PGUSER=postgres
if not defined NPI_PGPASSWORD set NPI_PGPASSWORD=postgres
set PGPASSWORD=%NPI_PGPASSWORD%

set PSQL=
where psql >nul 2>&1 && set PSQL=psql
if not defined PSQL (
  for /f "delims=" %%P in ('dir /b /s "C:\Program Files\PostgreSQL\psql.exe" 2^>nul') do if not defined PSQL set "PSQL=%%P"
)
if not defined PSQL (
  for /d %%D in ("C:\Program Files\PostgreSQL\*") do if exist "%%D\bin\psql.exe" set "PSQL=%%D\bin\psql.exe"
)
if not defined PSQL (
  echo psql.exe not found. Add the PostgreSQL bin folder to PATH, then run this again.
  exit /b 2
)

if not exist "%ROOT%logs" mkdir "%ROOT%logs"
for /f %%T in ('powershell -NoProfile -Command "Get-Date -Format yyyyMMdd-HHmmss"') do set STAMP=%%T
set OUT=%ROOT%logs\verify-import-%STAMP%.txt

set EXPECTED=
if /I "%~1"=="csv" (
  echo Counting data lines in %NPPES_FILE% ... this takes a minute or two.
  for /f %%N in ('powershell -NoProfile -Command "$n=0; foreach($l in [IO.File]::ReadLines('%NPPES_FILE%')){$n++}; $n-1"') do set EXPECTED=-v expected_nppes=%%N
)

echo Checking %NPI_PGUSER%@%NPI_PGHOST%:%NPI_PGPORT%/%NPI_PGDATABASE%
"%PSQL%" -X -h %NPI_PGHOST% -p %NPI_PGPORT% -U %NPI_PGUSER% -d %NPI_PGDATABASE% %EXPECTED% -f "%ROOT%verify-import.sql" > "%OUT%" 2>&1
type "%OUT%"
echo.
echo Report saved to %OUT%
exit /b 0
