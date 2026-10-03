@echo off
setlocal

REM =====================================================================
REM  Bring the local NPI database up to date from the CMS download page.
REM
REM  Every run:
REM    1. reads https://download.cms.gov/nppes/NPI_Files.html
REM    2. applies the "Weekly Incremental NPI Files" newer than the data
REM       already imported (oldest first)
REM    3. applies the "Monthly NPI Deactivation File" when a new one is out
REM  Nothing new means nothing happens, so it is safe to run as often as you
REM  like. Schedule it weekly with schedule-weekly-update.bat.
REM
REM  Any extra arguments go to the importer, for example:
REM    update-npi.bat --DryRun=true            show what would be done
REM    update-npi.bat --AllowFull=true         also load the monthly FULL file
REM                                            when the weekly files cannot reach
REM                                            back to the data you have (about
REM                                            1.1 GB download, 11 GB unpacked)
REM    update-npi.bat --WorkDirectory=D:\npi\updates
REM
REM  Exit codes: 0 ok (or already up to date), 1 failed, 2 bad usage,
REM  3 CMS changed the page or file layout, 4 the weekly files do not reach
REM  back to your data (run with --AllowFull=true or import the full file).
REM
REM  Connection string: set ConnectionStrings__Default before running, or
REM  accept the local default below (same as rebuild-db.bat, database "npi").
REM =====================================================================

set ROOT=%~dp0
set IMPORT_PROJ=%ROOT%src\Nullref.NpiData.Import\Nullref.NpiData.Import.csproj

if not defined ConnectionStrings__Default set ConnectionStrings__Default=Host=localhost;Database=npi;Username=postgres;Password=postgres

dotnet run -c Release --project "%IMPORT_PROJ%" -- update %*
exit /b %errorlevel%
