@echo off
setlocal

REM =====================================================================
REM  Load ALL data into the LIVE npidata database (npidata.cc) from this
REM  machine. The server connection string (the first non-localhost "Default" line,
REM  commented out or not) and the geolocation address are read at run time from
REM  src\Nullref.NpiData.Import\appsettings.development.json (gitignored), so no
REM  password is stored in this file and switching the active line there does
REM  not redirect this script. For the local database use import-all-local.bat.
REM
REM    import-all.bat               all steps below, in order
REM    import-all.bat nppes         1. NPPES full file
REM    import-all.bat taxonomy      2. NUCC taxonomy
REM    import-all.bat dryrun        3a. show what refresh-all would load, change nothing
REM    import-all.bat enrich        3b. every enrichment file in %SRC_DIR%
REM    import-all.bat hrsa          3c. the mental health and dental HRSA files
REM    import-all.bat geo           4. ZIP locations (needs the geolocation gateway running)
REM
REM  Add skip-nppes to any command to leave out the NPPES load, e.g.
REM    import-all.bat skip-nppes        (everything except NPPES)
REM    import-all.bat taxonomy skip-nppes
REM
REM  Add --skip:N to read past the first N records of the NPPES file without
REM  loading them (continue a stopped load; N is a record count, about 9.5 million
REM  in total), e.g.
REM    import-all.bat nppes --skip:1000000
REM    import-all.bat --skip:1000000        (all steps, NPPES starting after record 1,000,000)
REM  The skipped records are still read, so a big N takes a minute or so before
REM  the first row loads. Only the NPPES step uses it. --skip=N works too.
REM
REM  Safe to re-run: unchanged rows are skipped, a source already loaded
REM  from the same file name and size is skipped, snapshots are replaced whole.
REM  Needs the server's Postgres port 5440 open for your IP (Lightsail firewall).
REM =====================================================================

set NPPES_FILE=D:\npi\npidata_pfile_20050523-20260913.csv
set NUCC_FILE=D:\npi\nucc_taxonomy_261.csv
set SRC_DIR=D:\npi

set ROOT=%~dp0
set IMPORT_PROJ=%ROOT%src\Nullref.NpiData.Import\Nullref.NpiData.Import.csproj
set DEVSETTINGS=%ROOT%src\Nullref.NpiData.Import\appsettings.development.json

if not exist "%DEVSETTINGS%" (
  echo Missing %DEVSETTINGS%
  exit /b 2
)

set "SETTINGS_CMD=%TEMP%\npi-import-settings-%RANDOM%%RANDOM%.cmd"
powershell -NoProfile -ExecutionPolicy Bypass -File "%ROOT%read-dev-settings.ps1" -SettingsFile "%DEVSETTINGS%" -CmdFile "%SETTINGS_CMD%" -Live
if errorlevel 1 ( echo Could not read %DEVSETTINGS%& exit /b 2 )
call "%SETTINGS_CMD%"
del "%SETTINGS_CMD%" >nul 2>&1

if not defined ConnectionStrings__Default (
  echo No non-localhost Default connection string, commented or not, found in %DEVSETTINGS%
  exit /b 2
)
for /f "tokens=1,2 delims=;" %%A in ("%ConnectionStrings__Default%") do echo Target: %%A  %%B

set STEP=all
set SKIP_NPPES=
set SKIP_ROWS=
set SKIP_WAIT=
for %%A in (%*) do call :parseArg "%%~A"
if defined SKIP_WAIT (
  echo --skip needs a record count, e.g. --skip:1000000
  exit /b 2
)
if defined SKIP_ROWS (
  echo %SKIP_ROWS%| findstr /R /X "[0-9][0-9]*" >nul
  if errorlevel 1 (
    echo --skip needs a whole number of records, got "%SKIP_ROWS%"
    exit /b 2
  )
)
if defined SKIP_NPPES echo NPPES step skipped (skip-nppes).
set NPPES_SKIP=
if defined SKIP_ROWS (
  if defined SKIP_NPPES (
    echo Ignoring --skip:%SKIP_ROWS%, the NPPES step is skipped.
  ) else (
    set NPPES_SKIP=--Skip=%SKIP_ROWS%
  )
)

if /I "%STEP%"=="dryrun" goto confirmed
echo.
echo *** This writes to the LIVE database ***
set /p CONFIRM="Type YES (all caps) to continue: "
if not "%CONFIRM%"=="YES" (
  echo Aborted - nothing was run.
  exit /b 1
)
:confirmed

if /I "%STEP%"=="all" if defined SKIP_NPPES goto taxonomy
if /I "%STEP%"=="all"      goto nppes
if /I "%STEP%"=="nppes"    goto nppes
if /I "%STEP%"=="taxonomy" goto taxonomy
if /I "%STEP%"=="dryrun"   goto dryrun
if /I "%STEP%"=="enrich"   goto enrich
if /I "%STEP%"=="hrsa"     goto hrsa
if /I "%STEP%"=="geo"      goto geo
echo Unknown step "%STEP%". See the top of this file.
exit /b 2

:nppes
echo.
echo === 1. NPPES full file (about 9.5 million providers, takes hours over the internet) ===
if defined NPPES_SKIP echo Skipping the first %SKIP_ROWS% records of the file.
dotnet run -c Release --project "%IMPORT_PROJ%" -- import --File="%NPPES_FILE%" %NPPES_SKIP%
if errorlevel 1 ( echo *** NPPES import failed ***& exit /b 1 )
if /I not "%STEP%"=="all" exit /b 0

:taxonomy
echo.
echo === 2. NUCC taxonomy ===
dotnet run -c Release --project "%IMPORT_PROJ%" -- import-taxonomy --TaxonomyFile="%NUCC_FILE%"
if errorlevel 1 ( echo *** Taxonomy import failed ***& exit /b 1 )
if /I not "%STEP%"=="all" exit /b 0
goto enrich

:dryrun
echo.
echo === 3a. Plan for the enrichment files in %SRC_DIR% ===
dotnet run -c Release --project "%IMPORT_PROJ%" -- refresh-all --Directory="%SRC_DIR%" --SkipGeolocation=true --DryRun=true
exit /b %errorlevel%

:enrich
echo.
echo === 3b. Enrichment files in %SRC_DIR% ===
dotnet run -c Release --project "%IMPORT_PROJ%" -- refresh-all --Directory="%SRC_DIR%" --SkipGeolocation=true
if errorlevel 1 ( echo *** At least one source failed, see SOURCE= lines above ***& exit /b 1 )
if /I not "%STEP%"=="all" exit /b 0

:hrsa
echo.
echo === 3c. HRSA mental health and dental (primary care is loaded by refresh-all) ===
for %%F in ("%SRC_DIR%\hrsa-extra\*.csv") do (
  dotnet run -c Release --project "%IMPORT_PROJ%" -- import --Source=HrsaHpsa --File="%%~fF"
  if errorlevel 1 ( echo *** HRSA import failed for %%~nxF ***& exit /b 1 )
)
if /I not "%STEP%"=="all" exit /b 0

:geo
echo.
echo === 4. ZIP locations via %Geolocation__BaseUrl% ===
dotnet run -c Release --project "%IMPORT_PROJ%" -- import --Source=NullrefGeolocation
exit /b %errorlevel%

REM One command line word: skip-nppes, --skip:N (or --skip N / --skip=N), otherwise the step name.
:parseArg
set "ARG=%~1"
if defined SKIP_WAIT (
  set "SKIP_ROWS=%ARG%"
  set "SKIP_WAIT="
  exit /b 0
)
if /I "%ARG%"=="skip-nppes" (
  set SKIP_NPPES=1
  exit /b 0
)
if /I "%ARG%"=="--skip-nppes" (
  set SKIP_NPPES=1
  exit /b 0
)
if /I "%ARG%"=="--skip" (
  set SKIP_WAIT=1
  exit /b 0
)
if /I "%ARG:~0,7%"=="--skip:" (
  set "SKIP_ROWS=%ARG:~7%"
  exit /b 0
)
set "STEP=%ARG%"
exit /b 0
