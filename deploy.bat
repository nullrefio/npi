@echo off
setlocal enabledelayedexpansion

REM =====================================================================
REM  Deploy Nullref.NpiData (npidata.cc) to Lightsail. It shares the server
REM  with jackson-coker, jacksontherapy and the other sites - see
REM  deploy\README-shared-server.md for the one-time network/nginx/DNS/cert
REM  wiring that has to exist before this works.
REM  Edit the three values below ONCE, then just double-click this file
REM  (or run it from a terminal) any time you want to push a new deploy.
REM =====================================================================
set LIGHTSAIL_HOST=ubuntu@54.85.141.228
set SSH_KEY=C:\temp\Lightsail-JandC.pem
set REMOTE_DIR=npi
REM =====================================================================

set ROOT=%~dp0
set OUT=%ROOT%deploy-out
set LOGFILE=%ROOT%deploy-run.log
set STATUSFILE=%ROOT%.deploy-exit.tmp

REM Auto-logging relaunch (same pattern as jacksontherapy's deploy.bat): the
REM script runs itself a second time, marked __RUN__, and tees all output to
REM both the console and deploy-run.log. cmd.exe can't see the real exit code
REM through the pipe, so the inner run writes 0/1 to a status file instead.
if /I "%~1"=="__RUN__" goto :main

del /q "%STATUSFILE%" >nul 2>&1
"%~f0" __RUN__ 2>&1 | powershell -NoProfile -Command "$input | Tee-Object -FilePath '%LOGFILE%'"

set "EXITCODE=1"
if exist "%STATUSFILE%" (
  set /p EXITCODE=<"%STATUSFILE%"
  del /q "%STATUSFILE%" >nul 2>&1
)
echo.
echo Full log saved to: %LOGFILE%
pause
exit /b %EXITCODE%

:main

REM Windows leaves SSH private keys readable by other local accounts by
REM default, which OpenSSH refuses to use ("bad permissions"). Lock the key
REM down to just the current user every run.
icacls "%SSH_KEY%" /inheritance:r >nul
icacls "%SSH_KEY%" /grant:r "%USERNAME%:R" >nul

echo.
echo === [1/5] Cleaning previous build output ===
REM Wipe bin/obj for every .NET project so every deploy is a real rebuild
REM (an incremental build can reuse stale output and Docker then never
REM recreates the container). Skip anything under node_modules - several npm
REM packages ship their own "bin" folder and deleting those breaks the
REM frontend build.
for /d /r "%ROOT%src" %%d in (bin,obj) do (
  set "cleandir=%%d"
  if "!cleandir!"=="!cleandir:node_modules=!" (
    if exist "%%d" rmdir /S /Q "%%d"
  )
)

echo.
echo === [2/5] Publishing API ===
if exist "%OUT%\api" rmdir /S /Q "%OUT%\api"
dotnet publish "%ROOT%src\Nullref.NpiData.RestApi\Nullref.NpiData.RestApi.csproj" -c Release -o "%OUT%\api"
if errorlevel 1 goto :error

echo.
echo === [3/5] Publishing DB migrations ===
if exist "%OUT%\migrations" rmdir /S /Q "%OUT%\migrations"
dotnet publish "%ROOT%src\Nullref.NpiData.DataStorage.Migrations\Nullref.NpiData.DataStorage.Migrations.csproj" -c Release -o "%OUT%\migrations"
if errorlevel 1 goto :error

REM Local-only dev settings (gitignored) should never ship to the server -
REM they'd otherwise silently win over the docker-compose environment values.
if exist "%OUT%\api\appsettings.Development.json" del /Q "%OUT%\api\appsettings.Development.json"
if exist "%OUT%\api\appsettings.development.json" del /Q "%OUT%\api\appsettings.development.json"
if exist "%OUT%\migrations\appsettings.Development.json" del /Q "%OUT%\migrations\appsettings.Development.json"
if exist "%OUT%\migrations\appsettings.development.json" del /Q "%OUT%\migrations\appsettings.development.json"

echo.
echo === [4/5] Building frontend ===
pushd "%ROOT%src\Nullref.NpiData.Website"
call npm ci
if errorlevel 1 (popd & goto :error)
call npm run build
if errorlevel 1 (popd & goto :error)
popd
if exist "%OUT%\dist" rmdir /S /Q "%OUT%\dist"
xcopy /E /I /Y "%ROOT%src\Nullref.NpiData.Website\dist" "%OUT%\dist" >nul
if errorlevel 1 goto :error

echo.
echo === [5/5] Staging compose files, uploading to Lightsail, restarting containers ===

copy /Y "%ROOT%deploy\docker-compose.yml"     "%OUT%\docker-compose.yml" >nul
copy /Y "%ROOT%deploy\Dockerfile.api"         "%OUT%\Dockerfile.api" >nul
copy /Y "%ROOT%deploy\Dockerfile.migrations"  "%OUT%\Dockerfile.migrations" >nul
REM Ops scripts (cron on the server runs them with bash; see deploy\AGENTS.md "Operations").
copy /Y "%ROOT%deploy\backup.sh"              "%OUT%\backup.sh" >nul
copy /Y "%ROOT%deploy\restore-test.sh"        "%OUT%\restore-test.sh" >nul
copy /Y "%ROOT%deploy\check-disk.sh"          "%OUT%\check-disk.sh" >nul
if errorlevel 1 goto :error

REM BatchMode (no interactive prompts to hang on), ConnectTimeout (fail fast
REM if the network is down), StrictHostKeyChecking=accept-new (auto-accept on
REM first connect instead of blocking for a "yes").
set SSHFLAGS=-i "%SSH_KEY%" -o BatchMode=yes -o ConnectTimeout=20 -o StrictHostKeyChecking=accept-new

echo [5a/5e] mkdir remote dir
set ATTEMPTS=5
:retry5a
ssh %SSHFLAGS% %LIGHTSAIL_HOST% "mkdir -p %REMOTE_DIR% %REMOTE_DIR%/logs" <nul
if errorlevel 1 (
  set /a ATTEMPTS-=1
  if !ATTEMPTS! gtr 0 ( echo   connection dropped, retrying... & goto :retry5a )
  goto :error
)

REM One archive instead of hundreds of single-file scp round trips.
if exist "%ROOT%deploy-out.tar.gz" del /Q "%ROOT%deploy-out.tar.gz"
echo [5b/5e] Bundling deploy-out.tar.gz
tar -czf "%ROOT%deploy-out.tar.gz" -C "%OUT%" .
if errorlevel 1 goto :error

echo [5c/5e] Uploading archive via scp (this may take a minute)
set ATTEMPTS=5
:retry5c
scp %SSHFLAGS% "%ROOT%deploy-out.tar.gz" %LIGHTSAIL_HOST%:%REMOTE_DIR%.tar.gz <nul
if errorlevel 1 (
  set /a ATTEMPTS-=1
  if !ATTEMPTS! gtr 0 ( echo   connection dropped, retrying... & goto :retry5c )
  goto :error
)
if exist "%ROOT%deploy-out.tar.gz" del /Q "%ROOT%deploy-out.tar.gz"

REM Extracting on top won't delete files removed on your side, and never
REM touches the server's own .env - that file only ever lives on the server
REM (see deploy/.env.example).
echo [5d/5e] Extracting archive on server
set ATTEMPTS=5
:retry5d
ssh %SSHFLAGS% %LIGHTSAIL_HOST% "tar -xzf %REMOTE_DIR%.tar.gz -C %REMOTE_DIR% && rm %REMOTE_DIR%.tar.gz" <nul
if errorlevel 1 (
  set /a ATTEMPTS-=1
  if !ATTEMPTS! gtr 0 ( echo   connection dropped, retrying... & goto :retry5d )
  goto :error
)

echo [5e/5e] Building and restarting containers (pulling images / migrating may take a few minutes)
set ATTEMPTS=5
:retry5e
REM --force-recreate guarantees the containers are really replaced even if
REM Docker thinks the rebuilt image is identical. This project has no
REM web/certbot service of its own (see deploy\README-shared-server.md), so
REM there is nothing to restart afterward beyond postgres, migrate and
REM np-api - jackson-coker's nginx picks up the refreshed dist/ on its own.
ssh %SSHFLAGS% %LIGHTSAIL_HOST% "cd %REMOTE_DIR% && docker compose up -d --build --force-recreate" <nul
if errorlevel 1 (
  set /a ATTEMPTS-=1
  if !ATTEMPTS! gtr 0 ( echo   connection dropped, retrying... & goto :retry5e )
  goto :error
)

echo.
echo === Deploy complete ===
echo Visit: https://npidata.cc
echo (First deploy? See deploy\README-shared-server.md for the one-time DNS/cert/nginx setup and the data import.)
echo 0 > "%STATUSFILE%"
goto :eof

:error
echo.
echo *** DEPLOY FAILED - see the error above ***
echo 1 > "%STATUSFILE%"
exit /b 1
