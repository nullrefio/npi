@echo off
setlocal enabledelayedexpansion

REM =====================================================================
REM  Upload the demo video to the production server's "demo" folder.
REM  The folder only exists on the server (~/npi/dist/demo, served by
REM  nginx at https://npidata.cc/demo/) - there is no local copy in the
REM  website project, and deploy.bat extracts on top of dist/ without
REM  deleting, so the video survives normal site deploys.
REM  Uses the same host/key as deploy.bat - keep them in sync.
REM =====================================================================
set LIGHTSAIL_HOST=ubuntu@54.85.141.228
set SSH_KEY=C:\temp\Lightsail-JandC.pem
set REMOTE_DEMO_DIR=npi/dist/demo
REM =====================================================================

set ROOT=%~dp0
REM The compressed web copy (1280 wide, ~7 MB; the 1080p master is ~31 MB).
set VIDEO=%ROOT%demo\out\npidata-demo-60s-voiced-web.mp4

if not exist "%VIDEO%" (
  echo *** Video not found: %VIDEO%
  goto :error
)

REM Same SSH key permission fix as deploy.bat (OpenSSH refuses keys that
REM other local accounts can read).
icacls "%SSH_KEY%" /inheritance:r >nul
icacls "%SSH_KEY%" /grant:r "%USERNAME%:R" >nul

set SSHFLAGS=-i "%SSH_KEY%" -o BatchMode=yes -o ConnectTimeout=20 -o StrictHostKeyChecking=accept-new

echo.
echo === [1/2] Creating %REMOTE_DEMO_DIR% on the server ===
set ATTEMPTS=5
:retry1
ssh %SSHFLAGS% %LIGHTSAIL_HOST% "mkdir -p %REMOTE_DEMO_DIR%" <nul
if errorlevel 1 (
  set /a ATTEMPTS-=1
  if !ATTEMPTS! gtr 0 ( echo   connection dropped, retrying... & goto :retry1 )
  goto :error
)

echo.
echo === [2/2] Uploading as demo.mp4 ===
set ATTEMPTS=5
:retry2
scp %SSHFLAGS% "%VIDEO%" %LIGHTSAIL_HOST%:%REMOTE_DEMO_DIR%/demo.mp4 <nul
if errorlevel 1 (
  set /a ATTEMPTS-=1
  if !ATTEMPTS! gtr 0 ( echo   connection dropped, retrying... & goto :retry2 )
  goto :error
)

echo.
echo === Demo upload complete ===
echo Visit: https://npidata.cc/demo/demo.mp4
pause
exit /b 0

:error
echo.
echo *** DEMO UPLOAD FAILED - see the error above ***
pause
exit /b 1
