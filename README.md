<div align="center">

# NPI Data

**Every U.S. healthcare provider, with the public record beside it.**

Search about 9.8 million National Provider Identifiers, joined with public Medicare,
exclusion, shortage-area and state license data. Free website, open REST API, no sign-up.

[**Live site**](https://npidata.cc) · [**API explorer**](https://npidata.cc/api/swagger) · [**API docs**](https://npidata.cc/documentation) · [**Data sources**](https://npidata.cc/sources)

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![PostgreSQL 17](https://img.shields.io/badge/PostgreSQL-17-4169E1)
![React 18](https://img.shields.io/badge/React-18-20232A)
![TypeScript](https://img.shields.io/badge/TypeScript-5-3178C6)

[![NPI Data home page](docs/screenshots/home.png)](https://npidata.cc)

</div>

---

## What it is

The CMS NPPES registry says who a provider is. NPI Data joins it, by NPI, with other public files so one page answers the questions people actually ask. Every section names its source and date.

| | |
|---|---|
| **9,797,327** providers | 7,469,940 individual clinicians, 1,972,058 organizations |
| **Current as of** | October 29, 2026 (registry) |
| **Updates** | Weekly and monthly from CMS; other sources on their own schedules |

## Screenshots

### Search

Filter by name, specialty, location, license, status and more. Every filter lives in the URL, so a search can be shared or exported to CSV.

![Search results with filters](docs/screenshots/search.png)

### Provider profile

Registry, Medicare, practice activity and area context on one page, with a one-click PDF and a JSON link.

![Organization profile page](docs/screenshots/profile.png)

### Market briefs

Supply, graduation age bands, new registrations and billing organizations for a specialty, by state, metro area or county.

![Family Medicine market brief for Georgia](docs/screenshots/market.png)

## Features

- **Provider search** across names, specialties, places, licenses and dates, including distance from a ZIP code
- **Profiles** with training, affiliations, Medicare status, exclusions and state licenses, where the source has them
- **PDF export** of any provider profile or market brief
- **Bulk check** of up to 5,000 NPIs, and a feed of record changes
- **Shortage map** of HRSA primary care, mental health and dental designations
- **Ownership and staffing demand** for Medicare-enrolled facilities
- **Medicare prices** by payment locality

## Using the site

1. Open [npidata.cc](https://npidata.cc) and enter a name, NPI, specialty or ZIP code.
2. Narrow the results with the filter panel.
3. Open a provider to read the record, or select **Download PDF**.
4. To check a list, go to [Check a list of NPIs](https://npidata.cc/verify).

## Using the API

No key and no account. Requests are rate limited per IP.

```bash
# One provider by NPI
curl "https://npidata.cc/api/v1/provider/1134283005"

# Search
curl "https://npidata.cc/api/v1/provider?lastName=smith&stateFilter=GA"
```

[![Swagger API explorer](docs/screenshots/api.png)](https://npidata.cc/api/swagger)

## How it works

```mermaid
flowchart LR
    A["Public files<br/>CMS, HHS-OIG, SAM.gov,<br/>HRSA, Census, state boards"] --> B[".NET importer"]
    B --> C[("PostgreSQL")]
    C --> D["REST API /api/v1"]
    D --> E["React website"]
    D --> F["Your app"]
```

## Run it locally

### Requirements

- .NET 10 SDK
- Node.js 22
- PostgreSQL 17
- The `Nullref.*` NuGet packages: most come from https://nuget.nullref.io, two still need a local folder (see `src/nuget.config`)

### 1. Create the database

```powershell
$env:ConnectionStrings__Default = "Host=localhost;Database=npi;Username=postgres;Password=<password>"
cd src
dotnet run --project Nullref.NpiData.DataStorage.Migrations
```

### 2. Load data

Download the [NPPES full file](https://download.cms.gov/nppes/NPI_Files.html), then:

```powershell
# A small sample first
dotnet run --project Nullref.NpiData.Import -- import --file <npidata.csv> --limit 10000
```

For every source, use `download-data.bat`, `download-data-extra.bat` and `import-all-local.bat` from the repo root. Check the file paths at the top of the import script first. A full load takes hours.

### 3. Start the API and website

```powershell
# API: http://localhost:6240/api/swagger
dotnet run --project Nullref.NpiData.RestApi

# Website, in a second terminal: http://localhost:5173
cd Nullref.NpiData.Website
npm install
npm run dev
```

### Or use Docker

Runs the API and website in containers against the PostgreSQL already on your machine, at http://localhost:5300 with the example settings:

```powershell
cd deploy\local
.\install.ps1
```

See [deploy/local/README.md](deploy/local/README.md) for ports and settings.

### Or run on a server

`deploy/docker-compose.yml` is a template that runs PostgreSQL, the API and the website together:

```bash
cd deploy
cp .env.example .env   # fill in the values
docker compose up -d --build
```

See [deploy/AGENTS.md](deploy/AGENTS.md) for data loading, HTTPS and backups.

### Tests

```powershell
cd src
dotnet test NpiData.slnx

cd Nullref.NpiData.Website
npm run verify
```

## Repository layout

| Path | Contents |
|---|---|
| `src/` | .NET projects and the React website |
| `deploy/` | Docker, nginx, backup and restore |
| `docs/` | Data source profiles and runbooks |
| `demo/` | Scripted marketing video (Playwright and Remotion) |
| `tools/` | Utility scripts |

Contributor notes start at [AGENTS.md](AGENTS.md).

## Disclaimer

Not affiliated with or endorsed by the Centers for Medicare & Medicaid Services. This is a lookup tool, not a credential verification service. A missing section means the source has no record, which says nothing either way.

<div align="center">

Built by [Nullref.io](https://nullref.io)

</div>
