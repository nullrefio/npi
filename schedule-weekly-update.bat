@echo off
setlocal

REM =====================================================================
REM  Register a Windows scheduled task that runs update-npi.bat every
REM  Monday at 09:00 (CMS publishes the weekly file early on Monday) and
REM  appends its output to update-npi.log next to this file.
REM
REM    schedule-weekly-update.bat            create or replace the task
REM    schedule-weekly-update.bat remove     delete the task
REM
REM  The task runs while you are logged on. The update is idempotent, so a
REM  missed week is simply caught up by the next run (the weekly files stay
REM  on the CMS page for several weeks; if the gap grows beyond that the run
REM  stops with exit code 4 and tells you to load the monthly full file).
REM  Want it more often? Change /SC WEEKLY /D MON to /SC DAILY.
REM  Run whether or not you are logged on: open Task Scheduler, edit the task.
REM =====================================================================

set ROOT=%~dp0
set TASK=NpiData weekly update

if /I "%~1"=="remove" (
  schtasks /Delete /TN "%TASK%" /F
  exit /b %errorlevel%
)

schtasks /Create /TN "%TASK%" /SC WEEKLY /D MON /ST 09:00 /F /TR "cmd /c \"\"%ROOT%update-npi.bat\" >> \"%ROOT%update-npi.log\" 2>&1\""
if errorlevel 1 (
  echo *** Could not create the scheduled task ***
  exit /b 1
)

echo.
echo Task "%TASK%" created: every Monday at 09:00, log in "%ROOT%update-npi.log".
echo Run it now with:  schtasks /Run /TN "%TASK%"
