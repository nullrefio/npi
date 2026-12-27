<div align="center">

# NPI Data

**Every U.S. healthcare provider, with the public record beside it.**

Search about 9.8 million National Provider Identifiers, joined with public Medicare,
exclusion, shortage-area and state license data. Free website, open REST API, no sign-up.

[**▶ Watch the 1-minute demo**](https://npidata.cc/demo/demo.mp4) · [**Live site**](https://npidata.cc) · [**API explorer**](https://npidata.cc/api/swagger) · [**API docs**](https://npidata.cc/documentation) · [**Data sources**](https://npidata.cc/sources)

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![PostgreSQL 17](https://img.shields.io/badge/PostgreSQL-17-4169E1)
![React 18](https://img.shields.io/badge/React-18-20232A)
![TypeScript](https://img.shields.io/badge/TypeScript-5-3178C6)

[![Play the one-minute NPI Data demo](docs/screenshots/demo-video.png)](https://npidata.cc/demo/demo.mp4)

*Click to watch: search, profile, PDF export, bulk check, shortage map and API in one minute.*

</div>

---

## What it is

Every U.S. healthcare provider has a National Provider Identifier (NPI). The official registry says who a provider is,
but the answers people need next are spread across dozens of separate government files, in different formats and on
different schedules: are they excluded from federal programs, are they enrolled in Medicare, where did they train,
which hospitals do they work with, is this area short of doctors?

NPI Data is a working product that brings those files together. It loads them into one database, joins them, and serves
the result through a public website and an open REST API. Every section of a profile names its source and date, and
missing data is never presented as a "no".

**Who it is for**

- **Credentialing teams:** start a file from the public record, with exclusions and license data beside the registry entry
- **Network and workforce planners:** see supply, age bands and shortage areas by specialty and place
- **Health-tech developers:** look up and search providers through a free API

| | |
|---|---|
| **9,797,327** providers | 7,469,940 individual clinicians, 1,972,058 organizations |
| **49** public datasets | CMS, HHS-OIG, SAM.gov, HRSA, Census, BLS, VA, NUCC and state boards and Medicaid programs |
| **About 28 GB** of raw files | Unpacked size of the downloaded source files for a full load |
| **About 22 GB** database | PostgreSQL, fully loaded, including indexes |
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

## What it does

| Area | Capability |
|---|---|
| **Search** | Name, NPI, specialty, place, license, status and distance from a ZIP code, with exact counts, shareable URLs and CSV export |
| **Provider profiles** | Registry details, training, affiliations, Medicare status and activity, exclusions, state licenses, industry payments and area context |
| **Organizations and facilities** | Facility enrollment, ownership, staffing, finances, VA facilities and equipment suppliers |
| **Bulk check** | Up to 5,000 NPIs at once against public lists |
| **Change feed** | What changed in provider records between data loads |
| **Market briefs** | Supply and demand signals by specialty, state, metro area or county, as a page or PDF |
| **Shortage map** | HRSA primary care, mental health and dental shortage designations on an interactive map |
| **Medicare prices** | Fee schedule amounts by payment locality |
| **Open API** | Versioned REST API with Swagger documentation, no key, rate limited per IP |

## Engineering highlights

- **Large data loads.** A .NET console importer brings 49 public datasets, about 28 GB of raw files, into PostgreSQL with binary `COPY`. The registry alone is an 11 GB file with 9.8 million providers.
- **Incremental updates.** Weekly and monthly registry files are compared by content hash, so only changed records are rewritten.
- **Guards against bad source files.** A truncated download, a changed file layout or a flood of deactivations is refused before it reaches live data.
- **Query and load performance.** Indexes are designed around the actual search patterns. Trigram indexes on the main provider table made bulk imports very slow, so they were replaced with prefix indexes.
- **Layered backend.** Feature-sliced service layer between an EF Core data layer and the API, with a generated .NET API client.
- **Modern front end.** React and TypeScript with TanStack Query, MapLibre maps and in-browser PDF generation.
- **Testing.** More than 1,500 passing .NET tests, plus Vitest component tests and Playwright end-to-end tests for the website.
- **Operations.** Docker Compose and nginx deployment, health checks, database backup and restore scripts.
- **Scripted demo video.** The product video is generated from code with Playwright and Remotion, so it can be re-rendered when the site changes.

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
- The `Nullref.*` NuGet packages: all but one come from https://nuget.nullref.io; that one needs a local folder (see `src/nuget.config`)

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

## License

Copyright (c) 2026 Chris Davis. Free for noncommercial use under the [PolyForm Noncommercial License 1.0.0](LICENSE).
All other rights are reserved. **For commercial use, contact Chris Davis at [cdavis@nullref.io](mailto:cdavis@nullref.io).**

## Disclaimer

Not affiliated with or endorsed by the Centers for Medicare & Medicaid Services. This is a lookup tool, not a credential verification service. A missing section means the source has no record, which says nothing either way.

<div align="center">

Designed and built by **Chris Davis** · [Nullref.io](https://nullref.io)

</div>
