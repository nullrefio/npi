<#
.SYNOPSIS
    Run the Nullref.NpiData API and website in Docker Desktop against the PostgreSQL already on this machine.

.DESCRIPTION
    Builds the API and website images and starts them (nginx serves the site and proxies /api/).
    No database is created: the containers connect to your local Postgres (database npi) as
    host.docker.internal. Safe to re-run; it rebuilds what changed.

.EXAMPLE
    .\install.ps1              # build + start, open the site
    .\install.ps1 -Migrate     # also apply migrations to your database first (opt-in)
    .\install.ps1 -NoBuild     # restart without rebuilding
    .\install.ps1 -Down        # stop the containers (the database is untouched)
#>
[CmdletBinding()]
param(
    [switch]$Migrate,         # apply EF migrations to the existing database before starting
    [switch]$Down,            # stop the containers
    [switch]$NoBuild,         # skip the image build
    [switch]$NoOpen           # do not open the browser
)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

function Step($m) { Write-Host "==> $m" -ForegroundColor Cyan }
function Fail($m) { Write-Host "ERROR: $m" -ForegroundColor Red; exit 1 }

# docker writes progress to stderr; don't let that abort the script.
function Dk {
    $old = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
    try { & docker @args } finally { $ErrorActionPreference = $old }
}

if (-not (Get-Command docker -ErrorAction SilentlyContinue)) { Fail 'Docker is not installed. Install Docker Desktop: https://www.docker.com/products/docker-desktop/' }
Dk info *> $null
if ($LASTEXITCODE -ne 0) { Fail 'Docker Desktop is not running. Start it, wait for "Engine running", then run this again.' }

if (-not (Test-Path .env)) {
    Copy-Item .env.example .env
    Step 'Created deploy\local\.env from .env.example (edit it if your database port or password differ)'
}
$cfg = @{}
Get-Content .env | ForEach-Object { if ($_ -match '^\s*([A-Za-z_][A-Za-z0-9_]*)\s*=\s*(.*?)\s*$') { $cfg[$Matches[1]] = $Matches[2] } }
function Cfg($k, $d) { if ($cfg[$k]) { $cfg[$k] } else { $d } }
$appPort = Cfg 'APP_PORT' '8080'
$dbHost  = Cfg 'DB_HOST' 'host.docker.internal'
$dbPort  = Cfg 'DB_PORT' '5432'
$dbName  = Cfg 'DB_NAME' 'npi'

if ($Down) {
    Step 'Stopping the containers (your database is not touched)'
    Dk compose --profile migrate down --remove-orphans
    exit 0
}

$nuget = Cfg 'NULLREF_NUGET_DIR' 'C:/code/nullref-nuget'
if (-not (Test-Path $nuget)) { Fail "NuGet feed folder not found: '$nuget'. Set NULLREF_NUGET_DIR in deploy\local\.env." }

# Can a container reach the Postgres on this machine? Postgres must listen beyond localhost and allow Docker's network.
Step "Checking that containers can reach PostgreSQL at ${dbHost}:${dbPort}"
Dk run --rm --add-host=host.docker.internal:host-gateway postgres:16-alpine pg_isready -h $dbHost -p $dbPort -t 10 *> $null
if ($LASTEXITCODE -ne 0) {
    Write-Host @"

Containers cannot reach PostgreSQL on this machine at ${dbHost}:${dbPort}. Postgres is probably only listening on localhost.
Fix it once (then restart the Postgres service):
  postgresql.conf   listen_addresses = '*'
  pg_hba.conf       host  all  all  172.16.0.0/12   scram-sha-256     (add 192.168.0.0/16 too if needed)
  Windows Firewall  allow inbound TCP $dbPort from the Docker network (private profile)
If your Postgres is on another port, set DB_PORT in deploy\local\.env.
"@ -ForegroundColor Yellow
    Fail 'PostgreSQL is not reachable from Docker.'
}

if (-not $NoBuild) {
    Step 'Building images (first build takes several minutes: dotnet restore + npm ci)'
    Dk compose build
    if ($LASTEXITCODE -ne 0) { Fail 'Build failed. See the output above.' }
    if ($Migrate) {
        Dk compose --profile migrate build migrate
        if ($LASTEXITCODE -ne 0) { Fail 'Building the migration runner failed.' }
    }
}

if ($Migrate) {
    Step "Applying migrations to database '$dbName'"
    Dk compose --profile migrate run --rm migrate
    if ($LASTEXITCODE -ne 0) { Fail 'The migration failed. See the output above; nothing else was started.' }
}

Step 'Starting API and website'
Dk compose up -d
if ($LASTEXITCODE -ne 0) { Fail 'The containers did not start.' }

Step "Waiting for http://localhost:$appPort"
$ready = $false
for ($i = 0; $i -lt 60 -and -not $ready; $i++) {
    try {
        $r = Invoke-WebRequest -Uri "http://localhost:$appPort/api/swagger/v1/swagger.json" -UseBasicParsing -TimeoutSec 3
        if ($r.StatusCode -eq 200) { $ready = $true }
    } catch { Start-Sleep -Seconds 2 }
}
if (-not $ready) {
    Dk compose logs --no-color --tail 60 api web
    Fail 'The API did not answer within 2 minutes. Logs above.'
}

Write-Host ''
Write-Host 'Nullref.NpiData is running against your local database.' -ForegroundColor Green
Write-Host "  Website   http://localhost:$appPort/"
Write-Host "  Swagger   http://localhost:$appPort/api/swagger"
Write-Host "  Database  ${dbHost}:${dbPort} / $dbName (yours, unchanged)"
Write-Host ''
Write-Host 'Stop: .\install.ps1 -Down    Logs: docker compose logs -f api'
if (-not $NoOpen) { Start-Process "http://localhost:$appPort/" }
