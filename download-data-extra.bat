@echo off
REM Downloads the files for the newer sources into D:\npi (see download-data-extra.ps1 for options).
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0download-data-extra.ps1" %*
exit /b %errorlevel%
