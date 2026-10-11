# AGENTS.md

## What this is

`src/` holds **Nullref.NpiData**: a .NET 10 backend (EF Core / PostgreSQL, an importer, a
feature-sliced service layer and an open versioned REST API) plus a public React + Vite website.
The data is the CMS NPPES registry. It is public, so nothing in it is treated as sensitive and
there are no accounts, tokens or logins anywhere.

**The coding standard is `C:\code\standards.md`.** Structure mirrors `C:\code\jacksontherapy\src`
(same layer and project naming, feature slices, EF and service patterns). Do not invent new
structure; follow the standard and extend this file when it diverges.

> **Never import a `DataScan.*` package.** Every one has a `Nullref.*` equivalent.

## Projects

| Project | Role |
|---|---|
| `Nullref.NpiData.Domain.Types` | No dependencies. The seven `...Constants` enums and `DatabaseConstantValues` |
| `Nullref.NpiData.Infrastructure` | Cross-cutting, no EF: `StandardConfigExtensions`, `ServiceInstallerBase`, `AutoTrimAttribute`, `Validate()`, NodaTime model binders |
| `Nullref.NpiData.Infrastructure.Tests` | Unit tests for `Infrastructure` |
| `Nullref.NpiData.DataStorage` | EF Core entities, configurations, `DataContext`, `SCHEMA.md` |
| `Nullref.NpiData.DataStorage.Migrations` | Design-time host, EF migrations and the migration runner |
| `Nullref.NpiData.DataStorage.Services.Core` | Feature-sliced service layer (`Provider`, `Taxonomy`, `ImportRun`) |
| `Nullref.NpiData.DataStorage.Services.Core.Tests` | Service tests over in-memory `DataContext` |
| `Nullref.NpiData.Import` | Console importer: `profile`, `import`, `import-taxonomy` (Npgsql binary `COPY`) |
| `Nullref.NpiData.Import.Tests` | Importer tests with a checked-in sample CSV |
| `Nullref.NpiData.MockData` | Class library: small deterministic provider fixture for tests |
| `Nullref.NpiData.RestApi` | Open REST API, `/api/v1` |
| `Nullref.NpiData.RestApi.Tests` | Controller integration tests, `ApiSpecTest` |
| `Nullref.NpiData.RestApi.ValidatorTests` | Reflection convention tests |
| `Nullref.NpiData.Website` | React 18 + Vite public search site (npm, not in the `.slnx`; step 12) |
| `Nullref.NpiData.ApiClient` | Generated NuGet client for Locumfy (step 16); `model.g.cs` comes from `ApiSpecTest`, never edit |

Dependency order: **Domain.Types <- Infrastructure <- DataStorage <- DataStorage.Services.Core <- RestApi**.
Migrations <- DataStorage. Import <- DataStorage + Infrastructure (it does **not** reference
`Services.Core`). MockData <- DataStorage + Infrastructure. Each `*.Tests` project references what it
covers, plus MockData where it needs data.

## Commands

`global.json` pins the .NET 10 SDK (`10.0.100`, `rollForward: latestFeature`). The private feed is
`C:\code\nullref-nuget` (see `nuget.config`).

```
dotnet build NpiData.slnx
dotnet test  NpiData.slnx
dotnet run --project Nullref.NpiData.DataStorage.Migrations   # migration runner (ConnectionStrings__Default); add -- --Recreate=true to drop + create first
rebuild-db.bat                                                  # (repo root) the same, behind a "type YES" prompt, local host only
dotnet run --project Nullref.NpiData.Import -- profile --file <csv>
dotnet run --project Nullref.NpiData.Import -- import  --file <csv> [--limit N] [--dry-run]
update-npi.bat                                                  # (repo root) weekly update from the CMS page: new weekly files + monthly deactivation report
schedule-weekly-update.bat                                      # (repo root) Windows scheduled task, Mondays 09:00
```

## Status of PLAN.md

| Step | State |
|---|---|
| 1 Profile the real file | done (`docs/npi-profile.md`) |
| 2 Solution skeleton | done |
| 3 Entities, configurations, context | done (5 entities, `SCHEMA.md`, smoke tests) |
| 4 Migrations project, runner, `rebuild-db.bat` | done (verified on PostgreSQL 16.15) |
| 5b Weekly/monthly updater (`update`) | done (page parser, weekly files, deactivation report; run against the live CMS files on a scratch PostgreSQL; `--AllowFull` full-file path **not run**) |
| 5 NPPES importer, 5a importer tests | done (83 tests; first 300k real rows verified; **full 9.55M load not yet run**, see `Import/AGENTS.md`) |
| 6 NUCC taxonomy loader | done (`import-taxonomy`; tested on a synthetic sample, **no real NUCC file was available**) |
| 7 Service foundation | done (`ServiceBase`, `DbExtensions` with `WhereStartsWithCi`/`WhereEqualsCi`, `NpiValidator`) |
| 8 Feature slices | done (Provider, Taxonomy, ImportRun) |
| 9 service tests | done (177 tests, in memory) |
| 10 REST API | done (113 integration tests, 32 convention tests; open, rate limited, CORS, 422 validation) |
| 11 API tests | done; EXPLAIN timings on a **300k-row** slice recorded in `RestApi/AGENTS.md` (one slow plan flagged; full scale not measured) |
| 12 Website scaffold | done |
| 13 Pages and search UX | done |
| 14 Website tests | done (71 Vitest, SSR smoke; Playwright specs written, **not run**) |
| 15 Deploy | files written in `../deploy`, **not run** (no Docker in the VM) |
| 16 ApiClient | done (`Nullref.NpiData.ApiClient`, 12 round-trip tests; packed to a scratch folder only, **not** to the real feed) |
| 17 Locumfy cutover | not started (needs the Locumfy repo, a loaded production database and a deployed API) |

## Deliberate deviations from the standard

Each is recorded here with a "do not fix this back" note once the code exists.

- Open API: no accounts or authentication of any kind; abuse protection is per-IP rate limiting and capped page sizes (step 10/11).
- Importer uses Npgsql binary `COPY` and set-based SQL, not EF `SaveChanges` (step 5).
- NPI is the public route key (`{npi:regex(^\d{10}$)}`), not a GUID (step 10).
- Derived search columns `CredentialNormalized`, `PracticePostalCode5`, `PrimaryTaxonomyCode` and `SourceHash` are written by the importer in the same statement as their source (step 3/5).
- No `MockData.TestHarness`; the importer with `--limit` and the sample CSV replaces it (step 9).
- `SecureToken` and the HTML sanitizer were not copied from jacksontherapy (no accounts, no free-text input).

## Environment notes

- Linux builds (the agent VM) use a `nuget.config` override that maps the feed to its Linux mount and
  an `ArtifactsPath` outside the repo, so no Linux-built `bin/`/`obj/` appears in the Windows tree.

## Rules

- Files are CRLF (`.gitattributes`); `*.sh`, `*.yml`, `*.yaml`, `*.tf` are LF.
- Update the relevant `AGENTS.md` in the same change as the code. `CLAUDE.md` is a pointer only.

## Enrichment (PLAN-provider-enrichment.md)

| Phase | State |
|---|---|
| E1 generalize the importer (`Sources/`, `--Source=`, snapshot replace, `ImportRun` source fields, `import-run/sources`) | done (see `Import/AGENTS.md`) |
| E2.1, E2.2 | done: tables; `CmsClinicians`, `CmsFacilityAffiliation`, `CmsFacility` importers |
| E2.3 | done: `ProviderModel` training / groups / facilities, seven new search filters, `Features/Facility`, `FacilityController`, mock enrichment fixtures |
| E2.4 | done: provider page sections, `/facility/:ccn`, filter section, `SourceNote`, tests and smoke renders (Playwright specs not added or run) |
| E3.1 | done: `ProviderExclusion` table, `OigLeie` importer, `ExclusionFilterConstants`, `ExclusionTypeDisplay` |
| E3.2 | done: `ProviderModel.Exclusions` / `IsExcluded`, list flag, `ExclusionStatus` filter, verify flag, exclusion banner, badge, filter, About text (Playwright specs not added or run) |
| E4.1 | done: four tables, `CmsPublicEnrollment`, `CmsOrderReferring`, `CmsOptOut`, `CmsRevoked` importers |
| E4.2 | done: `ProviderModel.Medicare`, three Medicare filters, Medicare panel, About text (Playwright specs not added or run) |
| E5.1 | done: three tables, `CmsUtilizationByProvider` / `CmsUtilizationByService` / `CmsPartDByProvider` importers, `RequiresDataYear`, per-run `SourceStats.State` |
| E5.2 | done: `ProviderModel.PracticeActivity`, `PerformsHcpcsFilter`, `PrescribesInPartD`, activity panel, HCPCS input, About text (Playwright specs not added or run) |
| E6.0 | done: client pin, `Geolocation` settings, `IZipGeolocationService` (Infrastructure), stubbed-HTTP tests |
| E6.1 | done: `ZipGeo` cache and `ZipCounty` tables, `NullrefGeolocation` cache-fill command, `CensusZctaCounty` source (county has its own table: deviation) |
| E6.2 | done: `NearPostalCode` / `RadiusMiles`, `DistanceMiles`, 503/422 behavior, tests incl. PostgreSQL, website radius filter and distance display, About text (coverage share not measured: no real data) |
| E6.3 | done: `ShortageArea` table, `HrsaHpsa` source, `ProviderModel.ShortageAreas`, `InShortageCountyFilter`, website filter and panel, About text (county link approximate; HpsaId not unique alone: deviation) |
| E7 | done: `ProviderIndustryPayment`, three Open Payments file sources (kind 17), `ProviderModel.IndustryPayments`, collapsed website section, About text (totals only; no filter or sort) |
| E8 | done: `StateLicense` table, `StateBoardTx` / `StateBoardCa` sources, `ProviderModel.StateLicenses`, website license status and discipline flag, About text (header names and board URLs unverified) |
| E9 | done: provider page order and Sources footer, About "Every source" table, JSON-LD, `refresh-all` drop-folder command, shortage index reordered county-first, performance notes (not measured at scale) |

## Enrichment, part 2 (PLAN-provider-enrichment-2.md)

| Phase | State |
|---|---|
| X7.1 | done: `UnderservedArea` and `HealthCenterSite` tables, `MuaDesignationConstants`, kinds `HrsaMuaP` 32 and `HrsaHealthCenterSites` 33 (one row per MUA/P and county: deviation) |
| X7.2 | importers done, run on the real HRSA files; **the provider-facing part of X7.2 (`AreaContext`, `InUnderservedCounty`, "health center sites within 10 miles") is not built**: the shortage map (PLAN-shortage-map.md) needs only the tables and importers. X1 to X6 and X8 are not started |

## Shortage map (PLAN-shortage-map.md)

| Phase | State |
|---|---|
| M0 | done: profiles of the HRSA and Census boundary files, `docs/shortage-map-basemap-decision.md` (no basemap tiles) |
| M1 | done: `tools/build-county-geojson`, `Website/public/geo/*` (generated; see Website/AGENTS.md) |
| M2 | done: `Features/ShortageArea` (county summary and detail), `ShortageAreaController`, provider `CountyFipsFilter`; deviation: no `CountyName` or `StateCode` columns (the GeoJSON carries the names). Facility HPSA designations are left out of counts and colors: do not fix back |
| M3 | done: `/shortage-areas[/:fips]` (MapLibre, no basemap), county panel, table view, both themes, links from header, footer, home and About, smoke and unit tests, a Playwright spec (not run). Deviations (do not fix back): no sitemap (the site has none yet), the HRSA finder link address is unverified, no `maxBounds` (longitude wrapping breaks the shifted Alaska), territories other than Puerto Rico are in the table only |
| M4 | optional, not started |

## Known gaps and verification status

- **Verified on real files (2026-10-04, header and parse only, scratch DB):** HRSA HPSA primary-care file (80,201 rows, 48.8 MB): after a fix for its trailing-comma header, 0 rejects, 48,840 withdrawn skipped, 113 without county, 9,146 (HPSA, county) rows stored. OIG LEIE `UPDATED.csv` (84,001 rows, 15.6 MB): 0 rejects, 75,120 rows without an NPI (counted, as designed). The Census ZCTA file was blocked (HTTP 403) from the build VM. Nothing else has been run against real data. Header contracts for every CMS, Census, HRSA, Open Payments and state board source were written from published layouts and tested on hand-made samples; profile each real file first (research and ownership NPI columns of Open Payments, the `CmsRevoked` layout and the TX and CA board headers are the least certain).
- Not measured at full scale (about 9.5M providers): loads, `EXPLAIN` timings (including the new filters, the `= ANY(zips)` plan and the distance sort), the 9.8M-row by-service reducer, Open Payments in-memory aggregation size, About-page distance coverage.
- Not checked against external references: HPSA labels (HRSA lookup), Open Payments totals.
- Geolocation client: the real gateway was not reachable (stubbed HTTP only); a newer client version (2026.927.515) exists.
- `refresh-all` was not run against real files. Playwright specs for the enrichment features were not added. `standards.md` was unreachable; this file was used instead.
- Deliberate deviations (do not fix back): `ProviderPartDSummary` is its own table; `PartDBrandSharePercent` is skipped; `ZipCounty` is its own table; Haversine is computed in C#; `NullrefGeolocation` is a cache-fill command; `ShortageArea` has one row per HPSA and county; Open Payments is three sources sharing kind 17; `StateLicense` index is non-unique with dedupe in SQL and `IsCurrent` always null; `refresh-all` does not download.

## Clinical restyle (PLAN-restyle-clinical.md)

| Phase | State |
|---|---|
| R1 tokens, fonts, favicon, `theme.test.ts` | done |
| R2 header and footer | done |
| R3 Home page | done (no sales elements, no verification promise, no fake provider card: see Website/AGENTS.md) |
| R4 inner pages | done (styling pass; shortage ramp re-tuned, `shortageMap.test.ts` unchanged) |
| R5 PDF palette and brand name | done |

Details and what was not checked: `Nullref.NpiData.Website/AGENTS.md`, last section.
