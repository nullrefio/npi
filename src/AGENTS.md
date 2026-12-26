# AGENTS.md

## What this is

`src/` holds **Nullref.NpiData**: a .NET 10 backend (EF Core / PostgreSQL, an importer, a
feature-sliced service layer and an open versioned REST API) plus a public React + Vite website.
The data is the CMS NPPES registry. It is public, so nothing in it is treated as sensitive and
there are no accounts, tokens or logins anywhere.

**The coding standard is `C:\code\standards.md`.** Structure mirrors the reference project
(same layer and project naming, feature slices, EF and service patterns). Do not invent new
structure; follow the standard and extend this file when it diverges.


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

`global.json` pins the .NET 10 SDK (`10.0.100`, `rollForward: latestFeature`). The Nullref.* packages come from
`https://nuget.nullref.io/index.json`. `Nullref.Analyzers.CommandQueryGenerator` and `Nullref.Geolocation.ApiGateway.ApiClient` are not
there yet and still come from `C:\code\nullref-nuget` (see `nuget.config`).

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
- `SecureToken` and the HTML sanitizer were not copied from the reference project (no accounts, no free-text input).
- Executive release (do not fix back):
  - **A billing organization is not an employer.** `ProviderBillingOrganization` comes from Medicare reassignments and says where a clinician bills Medicare. Pages, charts and the PDFs say "bills Medicare through", never "employed by", and clinicians who do not bill Medicare are not in it.
  - **Individual owners have no pages, lists or search.** Only organization owners get an `/owner/:pacId` page; a person who owns a facility appears on that facility's page only, and a person's PAC ID returns 404.
  - **PBJ is stored as quarterly aggregates only** (`NursingHomeStaffing`, one row per CCN and quarter, the latest four quarters). The daily rows are streamed and never stored.
  - **One cost report per CCN** (`HospitalCostReport`): the report with the latest fiscal year end, and on a tie the longest period.
  - **No chart library.** Charts are inline SVG components in `components/charts/` with the tokens `--color-chart-1..6`; a library is not added.
  - **The PDFs are built in the browser** (jsPDF, `lib/providerPdf.ts`, `lib/marketPdf.ts`, shared helpers in `lib/pdfCommon.ts`), never on the server.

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
| X7.2 | importers done, run on the real HRSA files; provider-facing part built in code on fixtures: `AreaContext.UnderservedAreas` (MUA/P lines, county level), `AreaContext.HealthCenterSitesWithin10Miles`, filter `InUnderservedCounty`, website lines and the filter checkbox "County has a medically underserved area designation" (`inUnderservedCounty` in `searchParams.ts`, off by default); **not checked against HRSA's own lookup for sampled counties (the plan's done-when) or at real scale**. X2 and X5 (Florida) are not finished |
| X6.1 (OTP part) | done and tested on a sample shaped like the real file: kind `CmsOtpProviders` 29, table `provider_otp_enrollment`, `Medicare.OpioidTreatmentProgramSince`, filter `IsOpioidTreatmentProgram`, website filter, line and source note. **Profiled on the real 2026-10-05 file (`docs/profile-cms-otp.md`) but the importer was not run on it.** Facility enrollment and owners (X6.2 onward) are not started |
| X3.1 | done and **run on the real August 2026 file** (`docs/profile-cms-taxonomy-crosswalk.md`): kind `CmsTaxonomyCrosswalk` 24, table `medicare_specialty_taxonomy`, 557 rows. X3.2 (resolve, harmonized specialty list) is not built: it needs X2 |
| X8 | done; the **real PY 2024 file parses end to end** (520,011 rows, `docs/profile-cms-mips.md`) but was only matched on a sample: kind `CmsMipsClinician` 34 (needs `--DataYear`), table `provider_mips_score` (one row per clinician and reporting source), `ProviderModel.MipsScores`, collapsed website section, no filter and no sort |
| X6.2 | done; **all twelve real CMS files import end to end** (`docs/profile-cms-facility-enrollment.md`: 57,617 enrollments, 889,969 owner rows; one file per run, six facility types): kinds `CmsFacilityEnrollment` 30 and `CmsFacilityOwners` 31, tables `facility_enrollment` and `facility_owner` (no foreign keys; owners are loaded after their enrollments), `FacilityModel.Enrollment` with owners ordered ownership first, filter `OwnerPacId` on `GET api/v1/facility`, an "Enrollment and ownership" section on the facility page. Owner addresses are never imported. Deviations: percentage is a decimal, owner name is nullable (CMS publishes about 9% of the SNF rows without one), no `ProviderId` on the enrollment (the NPI is joined at read time). Only hospitals have a facility page, so the other five types are stored but not shown yet |
| X4.1 (SAM.gov) | done; the **real extract parses end to end** (`docs/profile-gsa-sam-exclusions.md`: 169,033 rows, 7,543 with a usable NPI) but was only matched on a sample: kind `GsaSamExclusions` 25, table `provider_sam_exclusion`, `ProviderModel.SamExclusions` (a separate list; `Exclusions` stays the OIG list), `IsExcluded` and the exclusion filter, verify and bulk check count either list, change events, website notice next to the OIG one (never merged). **Deviation from the plan:** the plan turns `Exclusions` into an `ExclusionSummaryModel`; this keeps the shape additive so no consumer breaks. `0000000000` is treated as no NPI; 47 real NPIs appear under several names (profile doc). State Medicaid lists (X4.2) are separate |
| X4.2 (state Medicaid) | done for **five states** (NY, AZ, IA, MA, MD; the only ones whose real files were profiled or opened, see `docs/state-medicaid-survey.md` for all 51 jurisdictions and how far each was checked, 20 could not be verified): one shared kind `StateMedicaidExclusion` 26 and table `provider_state_medicaid_exclusion` (`StateCode`, `ListName`), five importers on one abstract `StateMedicaidSource` (a `DELETE` per state, so loading one state never touches another). `ProviderModel.StateMedicaidExclusions` is a third list beside `Exclusions` (OIG) and `SamExclusions`, never merged; `IsExcluded`, the exclusion filter, verify and bulk (`MEDICAID-XX` source tokens) count it. Only 10-digit NPI tokens are kept (state cells hold the word SSN, nine-digit values, state IDs and several NPIs; the rest is counted `npi_token_unusable`, never stored or logged). The About page has a coverage table (`GET import-run/state-exclusion-coverage`, anonymous: state, list, listings, providers, loaded date from the newest row of each state). The unmatched-spike alert now runs for this kind and compares only runs with the same `source_url` (`OpsChecks.SpikeQuery`), so one state's file never looks like a spike against another's. **Not built:** change events for this kind (the kind is shared). Matched share on the real files, estimated from a 50% NPPES sample: NY 98%, AZ 97%, IA ~100%, MA 91%, MD 97% (`docs/profile-full-nppes-matching.md`). Details in `docs/profile-state-medicaid.md` |
| X1 (NPPES side files) | done; real monthly and weekly files profiled and imported on the test database (`docs/profile-nppes-side-files.md`): kinds `NppesPracticeLocation` 21, `NppesOtherName` 22, `NppesEndpoint` 23, tables `provider_practice_location`, `provider_other_name`, `provider_endpoint`, imported by `update` after the main file (a weekly file replaces only the NPIs it lists, `@partial`; a removed last row waits for the monthly file). Search: state, city, ZIP and distance also match secondary locations (`IncludeSecondaryLocations`, default true, `AddressType=Mailing` ignores them; state, city and ZIP must hold on the same location; distance is to the nearest location), `ProviderListModel.SecondaryLocationCount` and `MatchedLocation`, `IncludeOtherNames` also matches organization additional names, filter `EndpointTypeFilter`. Profile: `SecondaryLocations`, `OtherOrganizationNames`, `Endpoints`; suppression hides secondary street lines. Adds two parameters to the generated `ProviderGetAsync`. **Not checked:** a full NPPES load with the full side files; endpoints are never tested or searched by address text |
| X5 (state boards) | **Washington and Delaware**: kind `StateBoardDe` 54 (Delaware DPR, all professions, discipline flag deliberately unread because the file says N on suspended and revoked licenses; 95% of sampled NPPES Delaware numbers match). Washington: kind `StateBoardWa` 28 fills `state_license` (2,459,900 rows from the real file), linked by profession code plus 8 digits (`NpiNormalization.LicenseNumberNormalized(state, number)`; 738 of 878 real NPPES WA cells match; digits-only numbers do not); names and `BirthYear` are never mapped. **Florida stopped**: the MQA download now needs a sign-in (302 to a login, 403 on floridahealth.gov), nothing worked around; kind 27 is held for it. Linking at scale on the 50% sample: 80.1% of WA individual cells match. **Not built:** `Profession`/`ProfessionCode`/`Npi` columns and the `LicenseStatus` filter (deviations recorded in `docs/state-board-survey.md`, which also lists TX, CA, WA loaded, FL held and the steps for adding a state). WA's notice says birth year was removed for privacy but 1,723 rows still carry one; I read the notice as resolved and the importer cannot read it (`docs/profile-state-board-wa.md`, which says how to switch WA off) |

## Shortage map (PLAN-shortage-map.md)

| Phase | State |
|---|---|
| M0 | done: profiles of the HRSA and Census boundary files, `docs/shortage-map-basemap-decision.md` (no basemap tiles) |
| M1 | done: `tools/build-county-geojson`, `Website/public/geo/*` (generated; see Website/AGENTS.md) |
| M2 | done: `Features/ShortageArea` (county summary and detail), `ShortageAreaController`, provider `CountyFipsFilter`; deviation: no `CountyName` or `StateCode` columns (the GeoJSON carries the names). Facility HPSA designations are left out of counts and colors: do not fix back |
| M3 | done: `/shortage-areas[/:fips]` (MapLibre, no basemap), county panel, table view, both themes, links from header, footer, home and About, smoke and unit tests, a Playwright spec (not run). Deviations (do not fix back): no sitemap (the site has none yet), the HRSA finder link address is unverified, no `maxBounds` (longitude wrapping breaks the shifted Alaska), territories other than Puerto Rico are in the table only |
| M4 | optional, not started |

## Ops hardening and the source catalog (2026-10)

- **NPPES mass-change guard**, a monthly full-file size and sample check, a weekly-file size check and a deactivation-report cap, all refused before the first batch commits: `NppesMassChangeGuard`, described in `Nullref.NpiData.Import/AGENTS.md`. `--AcceptMassChange=true` overrides it for one run.
- **Source cadences** are set for every source in both `appsettings.json` files (kept identical, tested by `SourceCadenceConfigTests`). A source never loaded reads Missing, so `/api/health` is Degraded on a fresh install until every source has loaded once; that is expected, not a fault.
- **Source catalog**: `GET api/v1/source` and `GET api/v1/source/{kind}` (anonymous) list every source with publisher, group, key, refresh schedule, coverage, official URL, freshness against its cadence and the last load's match rate. Code: `Services.Core/Features/Source/` (`SourceCatalog` holds the texts, `SourceService` joins them with `import_run` and `SourceCadenceSettings`), `SourceController`, `SourceKeyConstants`. Website: `/sources` (`SourcesPage`, `lib/sourceCatalog.ts`), linked from the footer and the About page. **Drift risk (deliberate, do not fix back):** the catalog texts duplicate the website's `lib/sources.ts` (which feeds the About page); a new source needs both, plus the cadence entries. An unknown name for `{kind}` is a 422 (the project's enum binding), not a 404.
- **Delaware** board source `StateBoardDe` 54 (see the X5 row above). Surveyed and held: Colorado (needs a profession-aware key), Illinois (ODbL terms), Texas nurses (ambiguous keys); see `docs/state-board-survey.md`.
- **PPEF unblocked**: all five Public Provider Enrollment files are reachable through `data.cms.gov/data-api/v1/dataset/<uuid>/resources`; profile in `docs/profile-cms-ppef.md`. The X2 importer is not built. The four PPEF sub-file importers (kinds 55 to 58) are built and were run on the real Q3 2026 files; see `Import/AGENTS.md`. API and website parts are not built.
- **Payer directories (P0 survey)**: `docs/payer-endpoint-survey.md`. The plan's 48-hour gate failed for the full role crawl of Humana, Molina and Kaiser; do not start P1 as written. `tools/probe_payer_fhir.py` repeats the survey.
- A full 9.5M-row NPPES load, `EXPLAIN` timings at scale and the real docker-compose backup and restore were **not** done (disk, network and no daemon in the cloud container). `docs/full-load-runbook.md` is the checklist to run on the real machine.
- `ExternalLink.test.tsx` fails on a clean checkout in the cloud environment (the screen-reader text loses its leading space in the accessible name); it is unrelated to these changes and not fixed here.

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

## Easy wins (PLAN-easy-wins.md)

Decisions follow the plan's recommendations unless a row says otherwise.

| Phase | State |
|---|---|
| W1 operations baseline | done: backup / restore-test / disk scripts (`deploy/*.sh`, **not run**: no Docker or Postgres here), `GET api/health` with `SourceCadence` staleness, `IOpsNotifier` webhook alerts (importer failures, unmatched-row jumps, stale sources from the API host, `check-health` for disk), Serilog rolling files (30 days), About page "Stale" marker. Deviations (do not fix back): a source configured as `NppesFull` also counts weekly loads (that is how NPPES updates arrive); the stale-source alert runs inside the API host (`StaleSourceAlertService`), not only from the importer, so it needs no open database port; no `[HasPermissionSkipValidate]` on any endpoint (the plan names it, this project has no permission code) |
| W2 legal pages and review | done in code: four pages (`/terms`, `/privacy`, `/data-disclaimer`, `/removal`) linked from the footer and About, `ProviderDisplaySuppression` (table, migration, `AddressSuppressed` flag, `suppress` importer command), `Features:BulkVerify` / `Features:ExclusionBanner` (default off, `GET api/v1/feature`), `docs/legal-review-brief.md`. **Not done: the brief is not sent and no outcome is recorded, so `Features:*` stay off.** The exclusion banner already existed (E3.2), so it is now hidden until the flag is turned on (W-D8). Review outcome: none yet |
| W3 change history and feed | done: `ProviderChange` (append-only, identity `Sequence` cursor, 24-month pruning), events written in the same transaction as the change by the NPPES merge, the deactivation report and the exclusion / revocation / opt-out snapshots, the mass-change guard (`--AcceptMassChange=true`), `GET provider/changes` (cursor, oldest first, or `NewestFirst` for the website), `POST provider/changes/query` (5,000 NPIs, `bulk` bucket), `GET provider/{npi}/history`, the profile's Record history and `/changes`. Verified on PostgreSQL 16 (importer, feed and `EXPLAIN` figures in `RestApi/AGENTS.md`). Deviations (do not fix back): no events on the first full load or a source's first load; cursor paging with an added newest-first mode; the guard threshold is 5% with a floor of 100 events; flag spelled `--AcceptMassChange`; no permission attributes (the API is open). **Not covered yet:** LEIE-only types in the plan beyond exclusions (SAM, state Medicaid, license status, pending enrollment) arrive with their sources; NPPES has no mass-change guard (chunked commits); a state filter on a state with no changes walks the whole feed index (see RestApi/AGENTS.md) |
| W4 bulk verify and export | done in code, verify-batch **off until `Features:BulkVerify` is on** (404 before that, the `/verify` page is a not-found page and the footer link is hidden): `POST provider/verify-batch` (JSON) and `POST provider/verify-batch/upload` (multipart CSV) answer one CSV row per input row for up to 5,000 rows; `GET provider/export?<search query>` answers the first 10,000 rows of a search as CSV; both in the `bulk` bucket; website `/verify` and an always-enabled "Export CSV" button on the search page. Nothing uploaded is stored; the log line is the row count. Verified on PostgreSQL 16 with 1,005,000 providers: 5,000 rows in 2.5 s, export of 5,000 rows 0.2 s, export capped at 10,000 of 1,005,006 in 2.3 s (details in `RestApi/AGENTS.md`). Deviations (do not fix back): two routes for verify-batch because OpenAPI allows one operation per method and path; the CSV is built in memory and sent whole (at most 10,000 rows, about 1 MB) rather than streamed row by row; export is one ordered `LIMIT 10001` query, not a loop over pages (that design took 125 s on the same data); a cell that starts with `=`, `+`, `-`, `@`, tab or CR gets a leading apostrophe in the CSV so a spreadsheet cannot run it (the one place output text differs from the source). **Not covered:** `exclusion_sources` is `LEIE` only (SAM and state Medicaid are not loaded); a license number is checked against the TX and CA board files only, `NotLoaded` for any other state; the 30 second target was measured on 1 M providers, not on the full 9.5 M NPPES database |
| W5 small Medicare lists | done in code and tested on samples; the three real files were profiled and the DME file (56,962 suppliers, 705,271 supply rows) and the revalidation file (2,961,444 rows) were imported from the real downloads in 21 s and 10 s (`docs/profile-w5-sources.md`). Kinds `CmsDmeSuppliers` 41, `CmsPendingPhysician` 42, `CmsRevalidationDue` 43, `CmsPendingNonPhysician` 44; tables `provider_medicare_pending`, `provider_revalidation_due`, `medical_equipment_supplier`, `medical_equipment_supplier_category`. Pending enrollment and the next revalidation due date are in the provider's `Medicare` section (`EnrollmentPending`, `EnrollmentPendingCategories`, `RevalidationDueDate`), the search filter `MedicareEnrollmentPending`, the bulk `medicare_status` value `Pending` and the change types `PendingEnrollmentAdded` / `PendingEnrollmentCleared` (written for the two pending files, no event for the first load of each). Equipment suppliers are a lookup of their own: `GET equipment-supplier` (search, `StateFilter`, `Zip5Filter`, `CategoryFilter` = must carry every kind, `AcceptsAssignment`), `GET equipment-supplier/{id}`, `GET equipment-supplier/category`; website `/equipment-suppliers` and `/equipment-suppliers/:id`. **Deviations from the plan (do not fix back):** the DMEPOS file has **no NPI**, so suppliers are not linked to providers (decided with the user: own table); the pending files give only NPI and name (no date, no status), so the page says "listed as pending" and nothing about how long; the revalidation file has a due date for only 9.5% of rows, an empty adjusted date column and non-unique enrollment ids, so only dated rows are kept, keyed by NPI and enrollment id, and only a date on or after today is shown; the two pending files have their own kinds (42 and 44) so each has its own baseline for change events (one kind would turn the second file's first load into thousands of "added" events). **Not covered:** matching of the pending and revalidation files against a real NPPES load (no NPPES database was available when they were loaded, so every row counted as unmatched; matching is tested on sample files only); an emptied pending file (header only) leaves the previous rows in place instead of clearing them; adding `MedicareEnrollmentPending` changes the positional parameter list of the generated `ProviderGetAsync` client (the repo's own tests were updated; external callers should use named arguments); no map or distance search for suppliers (the file has coordinates, nothing uses them yet); no cadence is configured for the new sources in `SourceCadence` (operator setting) |
| W6 Medicare price transparency | done in code and tested; the **importer was run on the real 2026 and 2025 CMS releases** (see `docs/profile-w6-sources.md`), the API and website only on the mock data. Kind `CmsPhysicianFeeSchedule` 53; tables `fee_schedule_locality`, `fee_schedule_locality_county`, `fee_schedule_rate`; command `import-fee-schedule`. API `GET fee-schedule/{code}`, `fee-schedule/{code}/county-amounts`; provider top services carry `MedicareRate`; website `/price/:code` (county map, locality table, year over year) and a "Medicare allows" column on the provider page. **Deviations (do not fix back):** money columns are `numeric(18,4)` (repo convention) not `decimal(12,2)`; counties come from an embedded Census list (`us-counties.csv`), not `zip_county` (incomplete); the CMS locality text is resolved by name and what does not resolve is listed, not guessed (Guam and the Virgin Islands are unresolved); no ZIP-to-locality file exists at CMS, so a provider reaches its locality through ZIP, county, locality; top-service rows carry no place of service, so both amounts are shown; no CPT descriptor is imported. **Not verified:** the amounts against the CMS lookup tool (only hand calculations of the formula), the price map in a browser |
| W7 area data | done in code and tested on samples; **not run against the real sources** (see `docs/profile-w7-sources.md`). Kinds `CensusAcs` 45, `CensusCbsaDelineation` 46, `BlsOews` 47; tables `area_demographics`, `county_cbsa`, `area_provider_supply` (computed), `occupation_wage`; commands `fetch-acs` and `recompute-supply`. API `GET area/{fips}`, `area/county-supply`, `area/supply-group`; provider `AreaContext`; website: supply layer on the shortage map, county panel facts, provider "Area context". **Deviations (do not fix back):** the taxonomy-group and SOC maps are C# (`TaxonomyGroups`, `TaxonomyOccupations`), not CSV; `MarginsJson` is not stored; the county panel's `ActiveProviderCount` was not switched to `AreaProviderSupply` (different question); the CBSA file must be saved as CSV by hand (title lines removed); ACS needs a Census key (`fetch-acs`); the supply layer has its own ramp and is never combined with the HPSA score; wages are always worded as the occupation's wage in the metro. **Not verified:** the live ACS API, the real OEWS file and header (bls.gov answered 403), the real CBSA CSV through the importer, the supply recompute at the real 9.5 M provider scale, the map layer in a browser |
| W8 340B and VA facilities | done in code and tested on samples; **neither source was run for real** (see `docs/profile-w8-sources.md`). Kinds `Hrsa340B` 48, `VaFacilities` 49; tables `facility340b_entity`, `va_facility`; command `fetch-va`. API `GET va-facility`, `va-facility/{id}`, `map-point/{layer}`, `facility?is340B=`, `FacilityModel.Program340B`, `ProviderAreaContextModel.VaFacilitiesWithin25Miles`; website 340B line on the facility page, `/va-facility`, optional marker layers on the shortage map. **Decisions:** the 340B link to a hospital is by exact CCN only; a 340B entity is mapped at its ZIP centre because the export has no coordinates; VA facilities are their own lookup, never linked to providers. **Not verified:** the 340B export header (assumed), the VA API live, the markers in a browser |
| W9 SEO landing pages and sitemap | done in code and tested; the recompute SQL ran on a real PostgreSQL with the sample file, **nothing ran at the real 9.5 M provider scale**. Tables `landing_city`, `landing_specialty_area` (computed after every NPPES load and after a `CensusZctaCounty` load; command `recompute-landing`). API `GET landing/specialty[/{slug}[/{state}[/{city}]]]`, `GET landing/location[/{state}[/{city}]]`; root `GET /sitemap.xml` and `/sitemap-{section}-{page}.xml` (not versioned, not in the OpenAPI document); website `/specialty/:slug?/:state?/:city?`, `/location/:state?/:city?`, canonical and `noindex` meta, JSON-LD `ItemList`, `public/robots.txt`. **Deviations (do not fix back):** the NUCC definition text is not imported (the plan's page copy comes from the classification and specialization words); counts are precomputed, never live; a city name becomes one page per county only when at least two counties each hold 30% or more of its providers and 25 or more providers (`LandingRules.SplitMinShare`, `SplitMinProviders`); the supply rate on a state page is for the taxonomy group of the specialty (`TaxonomyGroups`), not the specialty itself; the sitemap lists active providers only and has no disk cache (page counts and the landing lists are cached an hour in memory; provider files use `OrderBy(Npi).Skip/Take`); a landing page below five providers is shown but `noindex` and is left out of the sitemap; city names are shown as the registry publishes them, title-cased by the website. **Operator tasks:** the shared nginx must send `/sitemap.xml` and `/sitemap-*.xml` to the API (see `deploy/README-sitemap.md`); the 8-week Search Console measurement (W9.3) is not something code can do. **Not verified:** the recompute at the real scale, the quality of the city slugs and county splits on real data, the sitemap at 9.5 M providers (190 files), the nginx routing |
| R1 recruiter signals | done in code and tested on samples and a scratch PostgreSQL; **off until `Features:RecruiterSignals` is on**; `provider_signal` and `recompute-signals` **not run at full scale**. See `STATUS-executive-release.md`. |
| R2 market brief and PDF | done in code and tested (in memory, on a scratch PostgreSQL, Vitest, smoke, Playwright with mocked API). `GET market/specialties`, `market/{slug}?state=&cbsa=&county=`, `market/{slug}/employers`; website `/market` and the four brief routes, client-side PDF (`lib/marketPdf.ts` on `lib/pdfCommon.ts`), sitemap section `market` (national and state pages only). The employers endpoint and the brief's billing section call the organization leaderboard (`OrganizationService.Get`), which gained `CbsaCode` and `CountyFips`. **Deviations (do not fix back):** no locum-ready pool and no ownership context (they depend on later phases); no metro or county picker (those pages are reached by link or URL); metro and county pages are `noindex`; the age chart uses short band labels; the PDF puts the dated source list in a section and names only in the footer. **Not verified:** `EXPLAIN (ANALYZE)` of the employers ranking and the Medicare sum at the full database (national family medicine and nurse practitioners are the risk; over 1 s means a computed `MarketEmployer` table), the 10-brief hand-SQL comparison. |
| R3 opportunity map | done in code and tested (in memory, on a scratch PostgreSQL, Vitest, smoke, Playwright with mocked API). `GET market/metric?metric=&slug=&group=` (exactly one of slug or group, else 422; 404 unknown; cached an hour), `MarketMetricConstants` (SupplyPer100k, RetirementExposure, NewNpiPer100k, SupplyGap, LocumReadyShare); website layer `Market` on `/shortage-areas` (`discipline=Market&metric=&slug=` or `&supplyGroup=`), `lib/marketMetric.ts`, tokens `--color-metric-1..5` and `--color-gap-1..5`, `/map` redirects to the layer. **Deviations (do not fix back):** the old Supply layer stays as it is (the Market layer's supply metric is the new one, with a population floor); the licensed-in-3+-states metric exists only while `Features:RecruiterSignals` is on (404 otherwise, not in the picker). **Not verified:** run time of the metric query at the full database (the locum join in particular), the real API with Playwright. |
| W10 payer languages | **blocked, not built.** It amends `PLAN-payer-networks.md` P1 (`PlanNetMapper`, `ProviderNetworkListing`), and none of P0/P1 exists in the code (no payer directory importer, no `ProviderNetworkListing`). A language table with no source would be dead code. Build P0/P1 first (P0 is a survey that can stop the project) |
| W11 hospital price files | feasibility gate run, **stop and report** (see `docs/hospital-price-survey.md`): 6 of 12 sampled systems confirmed on the v3.0.0 template (50%), 7 of 12 readable (58%), under the 60% line, with the misses mostly access refusals; the ten-file parse was not done. Nothing built |
| W12 ACO participation | profiled, **no-go on participant pages** (see `docs/aco-profile.md`): the MSSP (15,370 rows) and REACH (234,886 rows) participant files carry no NPI, CCN or TIN, only names (individuals' names in REACH), so 0% could be linked. The ACO directory alone (511 + 74 entities) is an option, not built |
| W13 ClinicalTrials.gov | **deferred** (optional). The provider-facing part needs the R2 matcher of `PLAN-research-grants.md`, which is not built; the site-level part (recruiting studies near a ZIP) is also the "recruiting trials nearby" count W7.4 mentions, which `area/{fips}` therefore does not carry |
