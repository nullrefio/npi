@echo off
rem Downloads the open data files that are not in D:\npi yet. Usage: tools\fetch-sources.bat [target folder, default D:\npi]
setlocal
set "T=%~1"
if "%T%"=="" set "T=D:\npi"
if not exist "%T%\ppef" mkdir "%T%\ppef"
set "C=curl.exe -L --fail --retry 5 --retry-delay 5 --max-time 1800 -o"
echo Delaware licensing (about 52 MB)
%C% "%T%\StateBoardDe.csv" "https://data.delaware.gov/api/views/pjnv-eaih/rows.csv?accessType=DOWNLOAD"
for %%F in (Additional_NPIs Reassignment_Extract Practice_Location_Extract Secondary_Specialty_Extract) do (
  echo PPEF %%F
  if not exist "%T%\ppef\PPEF_%%F_2026.07.17.csv" %C% "%T%\ppef\PPEF_%%F_2026.07.17.csv" "https://data.cms.gov/sites/default/files/2026-07/PPEF_%%F_2026.07.17.csv"
)
echo Done. Load one file: refresh-all --Directory=%T% --Only=StateBoardDe
