@echo off
rem Double-click, or pass arguments through to install.ps1, e.g.  install.bat -Sample 50000
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1" %*
if "%~1"=="" pause
