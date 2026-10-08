<#
  Downloads every enrichment file the importer needs into D:\npi, named the way
  `refresh-all` expects (source name prefix, _yyyy for yearly sources).

    download-data.bat                 everything that can be automated
    download-data.bat -Skip OpenPayments,UtilizationByService      leave out big files
    download-data.bat -Force          download again even if the file is already there
    download-data.bat -ListOnly       resolve and print the URLs, download nothing

  Resumable: an interrupted download continues the next time (partial file is *.part).
  Latest versions are looked up at run time from CMS's own catalogs, so no URL goes stale.
  Texas and California license files cannot be automated: see the note at the end.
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
New-Item -ItemType Directory -Force -Path (Join-Path $Dest 'hrsa-extra') | Out-Null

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

# data.cms.gov catalog: datasets are one entry per release, titled "<name> : yyyy-MM-dd"; take the newest release.
Write-Host 'Reading the CMS data catalog...'
$catalog = Get-Json 'https://data.cms.gov/data.json'
$cmsDatasets = @(Val $catalog 'dataset')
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
  return [pscustomobject]@{ Url = $url; Year = $bestDate.Year; Date = $bestDate }
}

$jobs = New-Object System.Collections.ArrayList
function Add-Job([string]$key, [string]$name, [string]$url, [string]$folder = '') {
  [void]$jobs.Add([pscustomobject]@{ Key = $key; Name = $name; Url = $url; Folder = $folder })
}

# --- CMS Provider Data Catalog (fixed dataset ids, current file looked up) ---
foreach ($p in @(
  @('Clinicians', 'CmsClinicians.csv', 'mj5m-pzi6'),
  @('FacilityAffiliation', 'CmsFacilityAffiliation.csv', '27ea-46a8'),
  @('Facility', 'CmsFacility.csv', 'xubh-q36u'))) {
  $item = Get-Json "https://data.cms.gov/provider-data/api/1/metastore/schemas/dataset/items/$($p[2])"
  Add-Job $p[0] $p[1] (Csv-Url $item)
}

# --- data.cms.gov, newest release of each ---
$e = Latest-Cms 'Medicare Fee-For-Service Public Provider Enrollment';        Add-Job 'PublicEnrollment' 'CmsPublicEnrollment.csv' $e.Url
$e = Latest-Cms 'Order and Referring';                                        Add-Job 'OrderReferring' 'CmsOrderReferring.csv' $e.Url
$e = Latest-Cms 'Opt Out Affidavits';                                         Add-Job 'OptOut' 'CmsOptOut.csv' $e.Url
$e = Latest-Cms 'Revoked Medicare Providers and Suppliers';                   Add-Job 'Revoked' 'CmsRevoked.csv' $e.Url
$e = Latest-Cms 'Medicare Physician & Other Practitioners - by Provider';     Add-Job 'UtilizationByProvider' "CmsUtilizationByProvider_$($e.Year).csv" $e.Url
$e = Latest-Cms 'Medicare Physician & Other Practitioners - by Provider and Service'; Add-Job 'UtilizationByService' "CmsUtilizationByService_$($e.Year).csv" $e.Url
$e = Latest-Cms 'Medicare Part D Prescribers - by Provider';                  Add-Job 'PartD' "CmsPartDByProvider_$($e.Year).csv" $e.Url

# --- Open Payments: newest program year that has all three detail files ---
$op = Get-Json 'https://openpaymentsdata.cms.gov/api/1/metastore/schemas/dataset/items'
$byYear = @{}
foreach ($item in @($op)) {
  $t = [string](Val $item 'title')
  if ($t -match '^(\d{4}) (General|Research|Ownership) Payment Data$') {
    $y = [int]$Matches[1]; $kind = $Matches[2]
    if (-not $byYear.ContainsKey($y)) { $byYear[$y] = @{} }
    $byYear[$y][$kind] = Csv-Url $item
  }
}
$year = [int](($byYear.Keys | Where-Object { $byYear[$_].Count -eq 3 } | Measure-Object -Maximum).Maximum)
if (-not $year -or -not $byYear.ContainsKey($year)) { throw 'No Open Payments year with general, research and ownership files.' }
foreach ($k in 'General', 'Research', 'Ownership') { Add-Job 'OpenPayments' "CmsOpenPayments${k}_$year.csv" $byYear[$year][$k] }

# --- fixed URLs ---
Add-Job 'Exclusions' 'OigLeie.csv' 'https://oig.hhs.gov/exclusions/downloadables/UPDATED.csv'
Add-Job 'Census' 'CensusZctaCounty.txt' 'https://www2.census.gov/geo/docs/maps-data/data/rel2020/zcta520/tab20_zcta520_county20_natl.txt'
# HRSA publishes one file per discipline with different headers: primary care is the refresh-all file, the other two are loaded by `import-all.bat hrsa`.
Add-Job 'Hrsa' 'HrsaHpsa.csv' 'https://data.hrsa.gov/DataDownload/DD_Files/BCD_HPSA_FCT_DET_PC.csv'
Add-Job 'Hrsa' 'HrsaHpsa_MentalHealth.csv' 'https://data.hrsa.gov/DataDownload/DD_Files/BCD_HPSA_FCT_DET_MH.csv' 'hrsa-extra'
Add-Job 'Hrsa' 'HrsaHpsa_Dental.csv' 'https://data.hrsa.gov/DataDownload/DD_Files/BCD_HPSA_FCT_DET_DH.csv' 'hrsa-extra'

$failed = @()
foreach ($j in $jobs) {
  if ($skips -contains $j.Key) { Write-Host "SKIP  $($j.Name) (-Skip $($j.Key))"; continue }
  if (-not $j.Url) { Write-Host "FAIL  $($j.Name): no URL found"; $failed += $j.Name; continue }
  $dir = if ($j.Folder) { Join-Path $Dest $j.Folder } else { $Dest }
  $file = Join-Path $dir $j.Name
  Write-Host "$($j.Name)  <-  $($j.Url)"
  if ($ListOnly) { continue }
  if ((Test-Path $file) -and -not $Force) { Write-Host '  already there, skipped (use -Force to replace)'; continue }
  & curl.exe -L --fail --retry 5 --retry-delay 5 -C - --progress-bar -o "$file.part" $j.Url
  if ($LASTEXITCODE -ne 0) { Write-Host "  FAILED (curl exit $LASTEXITCODE); run again to resume"; $failed += $j.Name; continue }
  Move-Item -Force "$file.part" $file
  Write-Host ("  done, {0:N0} MB" -f ((Get-Item $file).Length / 1MB))
}

Write-Host ''
Write-Host 'NOT AUTOMATED (state boards, optional):'
Write-Host '  California: download the DCA public info file from https://dca.box.com/s/oss6hf8jys2bmgxqd2gdz7w4oepm2il9 (free, refreshed monthly),'
Write-Host '              take the Medical Board CSV and save it as StateBoardCa.csv in the folder above.'
Write-Host '  Texas:      the Texas Medical Board sells licensee data reports at https://orssp.tmb.state.tx.us ; there is no free file. Save as StateBoardTx.csv if you buy one.'
if ($failed.Count) { Write-Host ''; Write-Host ("Failed: " + ($failed -join ', ')); exit 1 }
exit 0
