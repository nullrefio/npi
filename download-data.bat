@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0download-data.ps1" %*
exit /b %errorlevel%
