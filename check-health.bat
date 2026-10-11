@echo off
setlocal

REM =====================================================================
REM  Daily health check of the LOCAL setup: how fresh each monitored source
REM  is (the SourceCadence setting) and how much free space D:\npi has, with
REM  an alert to Ops:WebhookUrl for a source that just went stale or a low
REM  disk. The server's own checks are deploy\backup.sh, deploy\restore-test.sh
REM  and deploy\check-disk.sh, and the API raises the stale-source alert itself.
REM
REM  Exit codes: 0 all fine, 7 a source is stale or missing or a disk is low,
REM  2 bad usage.
REM
REM  Connection string: set ConnectionStrings__Default before running, or
REM  accept the local default below (database "npi").
REM =====================================================================

set ROOT=%~dp0
set IMPORT_PROJ=%ROOT%src\Nullref.NpiData.Import\Nullref.NpiData.Import.csproj

if not defined ConnectionStrings__Default set ConnectionStrings__Default=Host=localhost;Database=npi;Username=postgres;Password=postgres

dotnet run -c Release --project "%IMPORT_PROJ%" -- check-health %*
exit /b %errorlevel%
