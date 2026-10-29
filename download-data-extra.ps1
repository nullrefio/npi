<#
  Downloads the files for the newer sources into D:\npi, named the way `refresh-all` expects.
  download-data.ps1 covers the original sources; this one covers the rest that can be automated.

    download-data-extra.bat                  everything below
    download-data-extra.bat -Skip Sam,Wa     leave out some groups (keys: Cms, Mips, Dme, Hrsa, Wa, Sam, Fee)
    download-data-extra.bat -Force           download again even if the file is already there
    download-data-extra.bat -ListOnly        print the URLs, download nothing

  Resumable (partial file is *.part). Newest releases are looked up at run time from CMS's own catalog.

  NOT automated (see the end of the run): Texas and California license files, state Medicaid lists,
  340B, VA (needs a free key, use fetch-va), ACS (needs a free Census key, use fetch-acs),
  Census CBSA delineation and BLS OEWS (both sites refuse scripted downloads: save by hand).
#>
param(
  [string]$Dest = 'D:\npi',
  [string]$Skip = '',
  [switch]$Force,
  [switch]$ListOnly
)
$ErrorActionPreference = 'Stop'
$skips = @($Skip -split '[,; ]+' | Where-Object { $_ })
New-Item -ItemType Directory -Force -Path $Dest | Out-Null
$failed = @()

function Get-Json([string]$url) {
  $tmp = Join-Path $env:TEMP ([guid]::NewGuid().ToString() + '.json')
  & curl.exe -sS -L --fail --retry 3 -o $tmp $url
  if ($LASTEXITCODE -ne 0) { throw "Could not fetch $url" }
  $text = [IO.File]::ReadAllText($tmp)
  Remove-Item $tmp -Force
  if ($PSVersionTable.PSVersion.Major -ge 6) { return ($text | ConvertFrom-Json -AsHashtable -Depth 30) }
  Add-Type -AssemblyName System.Web.Extensions
  $s = New-Object System.Web.Script.Serialization.JavaScriptSerializer
  $s.MaxJsonLength = [int]::MaxValue
  $s.RecursionLimit = 200
  return $s.DeserializeObject($text)
}
function Val($o, [string]$k) { if ($o -is [System.Collections.IDictionary] -and ($o.Keys -contains $k)) { return $o[$k] } return $null }
function Csv-Url($dataset) {
  foreach ($d in @(Val $dataset 'distribution')) {
    $fmt = [string](Val $d 'format'); $mt = [string](Val $d 'mediaType')
    if ($fmt -eq 'CSV' -or $mt -eq 'text/csv') { $u = Val $d 'downloadURL'; if ($u) { return [string]$u } }
  }
  return $null
}

Write-Host 'Reading the CMS data catalog...'
$cmsDatasets = @(Val (Get-Json 'https://data.cms.gov/data.json') 'dataset')
function Latest-Cms([string]$baseTitle) {
  $best = $null; $bestDate = [datetime]::MinValue
  foreach ($ds in $cmsDatasets) {
    $t = [string](Val $ds 'title')
    if (-not $t.StartsWith($baseTitle + ' : ')) { continue }
    $d = [datetime]::MinValue
    if (-not [datetime]::TryParse($t.Substring($baseTitle.Length + 3), [ref]$d)) { continue }
    if ($d -gt $bestDate) { $best = $ds; $bestDate = $d }
  }
  if (-not $best) { throw "Not found in the CMS catalog: $baseTitle" }
  $url = Csv-Url $best
  if (-not $url) { throw "No CSV link for $baseTitle" }
  return $url
}

# The newest $n releases of a dataset family, oldest first (the PBJ staffing file is one release per quarter).
function Latest-CmsMany([string]$baseTitle, [int]$n) {
  $found = @()
  foreach ($ds in $cmsDatasets) {
    $t = [string](Val $ds 'title')
    if (-not $t.StartsWith($baseTitle + ' : ')) { continue }
    $d = [datetime]::MinValue
    if (-not [datetime]::TryParse($t.Substring($baseTitle.Length + 3), [ref]$d)) { continue }
    $url = Csv-Url $ds
    if ($url) { $found += [pscustomobject]@{ Date = $d; Url = $url } }
  }
  if (-not $found.Count) { throw "Not found in the CMS catalog: $baseTitle" }
  return @($found | Sort-Object Date -Descending | Select-Object -First $n | Sort-Object Date | ForEach-Object { $_.Url })
}

function Fetch([string]$key, [string]$name, [string]$url, [string]$folder = '') {
  if ($skips -contains $key) { Write-Host "SKIP  $name (-Skip $key)"; return }
  $dir = if ($folder) { Join-Path $Dest $folder } else { $Dest }
  New-Item -ItemType Directory -Force -Path $dir | Out-Null
  $file = Join-Path $dir $name
  Write-Host "$name  <-  $url"
  if ($ListOnly) { return }
  if ((Test-Path $file) -and -not $Force) { Write-Host '  already there, skipped (use -Force to replace)'; return }
  & curl.exe -L --fail --retry 5 --retry-delay 5 -C - --progress-bar -o "$file.part" $url
  if ($LASTEXITCODE -ne 0) { Write-Host "  FAILED (curl exit $LASTEXITCODE); run again to resume"; $script:failed += $name; return }
  Move-Item -Force "$file.part" $file
  Write-Host ("  done, {0:N0} MB" -f ((Get-Item $file).Length / 1MB))
}
function Try-Fetch([string]$key, [string]$name, [scriptblock]$resolve, [string]$folder = '') {
  try { $u = & $resolve; Fetch $key $name $u $folder }
  catch { Write-Host "FAIL  ${name}: $($_.Exception.Message)"; $script:failed += $name }
}

# --- data.cms.gov catalog (newest release of each) ---
Try-Fetch 'Cms' 'CmsOtpProviders.csv'           { Latest-Cms 'Opioid Treatment Program Providers' }
Try-Fetch 'Cms' 'CmsPendingPhysician.csv'       { Latest-Cms 'Pending Initial Logging and Tracking Physicians' }
Try-Fetch 'Cms' 'CmsPendingNonPhysician.csv'    { Latest-Cms 'Pending Initial Logging and Tracking Non Physicians' }
Try-Fetch 'Cms' 'CmsRevalidationDue.csv'        { Latest-Cms 'Revalidation Due Date List' }
Try-Fetch 'Cms' 'CmsTaxonomyCrosswalk.csv'      { Latest-Cms 'Medicare Provider and Supplier Taxonomy Crosswalk' }
# Facility enrollment first, then owners (the owners load needs the enrollments). One file per facility type.
$types = [ordered]@{
  'Hospital' = 'Hospital'; 'SNF' = 'Skilled Nursing Facility'; 'HHA' = 'Home Health Agency'
  'Hospice' = 'Hospice'; 'RHC' = 'Rural Health Clinic'; 'FQHC' = 'Federally Qualified Health Center' }
foreach ($k in $types.Keys) {
  $t = $types[$k]
  $sb = { Latest-Cms "$t Enrollments" }.GetNewClosure()
  Try-Fetch 'Cms' "CmsFacilityEnrollment_$k.csv" $sb
}
foreach ($k in $types.Keys) {
  $t = $types[$k]
  $sb = { Latest-Cms "$t All Owners" }.GetNewClosure()
  Try-Fetch 'Cms' "CmsFacilityOwners_$k.csv" $sb
}

# Staffing and finances (plan executive phase 1, G6). The cost report file does not say its year, so the year from the CMS file name goes into ours (CmsHospitalCostReport_2024.csv).
try {
  $u = Latest-Cms 'Hospital Provider Cost Report'
  if ($u -notmatch 'CostReport_(\d{4})_') { throw 'No year in the cost report file name' }
  Fetch 'Cms' "CmsHospitalCostReport_$($Matches[1]).csv" $u
} catch { Write-Host "FAIL  CmsHospitalCostReport: $($_.Exception.Message)"; $script:failed += 'CmsHospitalCostReport' }
# The four newest quarters of Payroll Based Journal daily nurse staffing (about 240 MB each); refresh-all loads them oldest first, one run per file.
try {
  foreach ($u in (Latest-CmsMany 'Payroll Based Journal Daily Nurse Staffing' 4)) {
    if ($u -notmatch 'CY(\d{4}Q[1-4])') { throw "No quarter in the PBJ file name: $u" }
    Fetch 'Cms' "CmsPbjNurseStaffing_$($Matches[1]).csv" $u
  }
} catch { Write-Host "FAIL  CmsPbjNurseStaffing: $($_.Exception.Message)"; $script:failed += 'CmsPbjNurseStaffing' }

# --- CMS Provider Data Catalog ---
Try-Fetch 'Mips' 'CmsMipsClinician_2024.csv' { Csv-Url (Get-Json 'https://data.cms.gov/provider-data/api/1/metastore/schemas/dataset/items/a174-a962') }
Try-Fetch 'Cms'  'CmsNursingHomeProviderInfo.csv' { Csv-Url (Get-Json 'https://data.cms.gov/provider-data/api/1/metastore/schemas/dataset/items/4pq5-n9py') }
Try-Fetch 'Dme'  'CmsDmeSuppliers.csv'       { Csv-Url (Get-Json 'https://data.cms.gov/provider-data/api/1/metastore/schemas/dataset/items/ct36-nrcq') }

# --- HRSA, Washington ---
Fetch 'Hrsa' 'HrsaMuaP.csv' 'https://data.hrsa.gov/DataDownload/DD_Files/MUA_DET.csv'
Fetch 'Hrsa' 'HrsaHealthCenterSites.csv' 'https://data.hrsa.gov/DataDownload/DD_Files/Health_Center_Service_Delivery_and_LookAlike_Sites.csv'
Fetch 'Wa'   'StateBoardWa.csv' 'https://data.wa.gov/api/views/qxh8-f4bd/rows.csv?accessType=DOWNLOAD'

# --- SAM.gov exclusions: newest daily zip, unpacked to GsaSamExclusions.csv ---
if ($skips -contains 'Sam') { Write-Host 'SKIP  GsaSamExclusions.csv (-Skip Sam)' }
elseif (-not $ListOnly) {
  $target = Join-Path $Dest 'GsaSamExclusions.csv'
  if ((Test-Path $target) -and -not $Force) { Write-Host 'GsaSamExclusions.csv  already there, skipped (use -Force to replace)' }
  else {
    try {
      $list = Get-Json 'https://sam.gov/api/prod/fileextractservices/v1/api/listfiles?domain=Exclusions/Public%20V2&privacy=Public'
      $files = @((Val (Val $list '_embedded') 'customS3ObjectSummaryList') | Where-Object { [string](Val $_ 'displayKey') -like 'SAM_Exclusions_Public_Extract_V2_*' })
      if (-not $files.Count) { throw 'no extract in the SAM file list' }
      $newest = ($files | Sort-Object { [string](Val $_ 'displayKey') } | Select-Object -Last 1)
      $zipName = [string](Val $newest 'displayKey')
      $zip = Join-Path $env:TEMP $zipName
      Write-Host "GsaSamExclusions.csv  <-  $zipName"
      & curl.exe -L --fail --retry 5 -o $zip "https://sam.gov/api/prod/fileextractservices/v1/api/download/Exclusions/Public%20V2/${zipName}?privacy=Public"
      if ($LASTEXITCODE -ne 0) { throw "curl exit $LASTEXITCODE" }
      $tmpDir = Join-Path $env:TEMP ([guid]::NewGuid().ToString())
      Expand-Archive -Path $zip -DestinationPath $tmpDir -Force
      $csv = Get-ChildItem $tmpDir -Filter *.csv | Select-Object -First 1
      if (-not $csv) { throw 'no CSV inside the zip' }
      Move-Item -Force $csv.FullName $target
      Remove-Item $zip, $tmpDir -Recurse -Force
      Write-Host '  done'
    } catch { Write-Host "FAIL  GsaSamExclusions.csv: $($_.Exception.Message)"; $failed += 'GsaSamExclusions.csv' }
  }
} else { Write-Host 'GsaSamExclusions.csv  <-  newest SAM_Exclusions_Public_Extract_V2_*.ZIP from the SAM file list' }

# --- Medicare fee schedule releases (not part of refresh-all: see import-all.bat fee step) ---
Fetch 'Fee' 'rvu26d.zip' 'https://www.cms.gov/files/zip/rvu26d.zip' 'fee-schedule'
Fetch 'Fee' 'rvu25d.zip' 'https://www.cms.gov/files/zip/rvu25d.zip' 'fee-schedule'

Write-Host ''
Write-Host 'NOT AUTOMATED:'
Write-Host '  Census CBSA delineation (List 1): census.gov refuses scripted downloads. Download the xlsx from'
Write-Host '    https://www.census.gov/geographies/reference-files/time-series/demo/metro-micro/delineation-files.html ,'
Write-Host '    delete the two title lines above the header, save as CSV: D:\npi\CensusCbsaDelineation.csv'
Write-Host '  BLS OEWS: bls.gov refuses scripted downloads. Get oesm<yy>ma.zip from https://www.bls.gov/oes/tables.htm ,'
Write-Host '    save the metro/nonmetro sheet as CSV: D:\npi\BlsOews_<year>.csv'
Write-Host '  Census ACS and VA facilities: run fetch-acs (needs Census__ApiKey) and fetch-va (needs Va__ApiKey), both free keys.'
Write-Host '  340B: the HRSA OPAIS export is only reachable through an interactive page. Save it as D:\npi\Hrsa340B.csv.'
Write-Host '  Texas (paid) and California (manual box.com link): see download-data.ps1 notes. State Medicaid lists (NY, AZ, IA, MA, MD):'
Write-Host '    see docs\state-medicaid-survey.md for each list; save as StateMedicaid<NY|AZ|IA|MA|MD>.csv.'
if ($failed.Count) { Write-Host ''; Write-Host ("Failed: " + ($failed -join ', ')); exit 1 }
exit 0
