# Status: executive release, phase 1 (2026-10-29)

Built from `PLAN-executive-phase1.md` on branch `executive-phase1` (nothing pushed or merged). Spelling is standard US. No production action was taken, no package was added, no feature flag was changed.

The work ran in a cloud container (.NET 10, PostgreSQL 16, Chromium with software WebGL), not on the owner's machine, against scratch databases `npi` (real source files for the new CMS sources) and `npi_svc` (tests). The full 9.8 million row NPPES database was **not** available, so every full-scale check in plan section 12 is listed below as not verified, with its command.

## Summary

| Package | Result | Commit |
|---|---|---|
| G1 Foundation tables and index | Done | `bf45c39` |
| G2 Chart kit | Done | `7e308dc` |
| G3 PPEF on the provider page and in search | Done | `a86aabb` |
| G4 Organization pages and leaderboard | Done | `46390c2` |
| G5 Ownership explorer | Done | `2b7d4e0` |
| G6 Three CMS sources and facility sections | Done | `380fd83` |
| G7 Charts and maps on existing pages | Done (backend commit `b527736`, website in the G7 website commit) | see `git log` |
| G8 Docs, catalog, contract, status | Done (this file) | see `git log` |

## G1 Foundation tables and index

Built: `[Indexed]` on `ProviderMedicareEnrollment.EnrollmentId`; computed tables `ProviderBillingOrganization`, `MarketSupply` (raw bands, 90 and 365 day registration windows, no "licensed in 3+ states") and `RegistrationMonth` (120 months, current primary taxonomy and practice state, deactivated NPIs included); commands `recompute-billing-orgs` and `recompute-market`; `recompute-landing` also fills `registration_month`; hooks after the loads that feed them; migration `AddExecutivePhase1Foundation`; `SCHEMA.md`, `Import/AGENTS.md`, `docs/profile-billing-organizations.md`.
Verified: Import.Tests on real PostgreSQL for each recompute (resolved and dropped reassignments, bands across a year boundary with a fixed date, both windows, deactivated NPIs counted, idempotent replace); `DataContextSmokeTests` updated for the three entities.
Not verified: row counts and run times at full scale (needs the full database).

## G2 Chart kit

Built: `components/charts/` (`BarList`, `ColumnChart`, `StackedColumns`, `LineChart`, `StackedBar100`, `StatTile`, `ChartFrame`, `ZipPointLayer`, tooltip and legend helpers), `lib/chartScale.ts`, `lib/zipPoints.ts`, the six `--color-chart-*` tokens in both themes, a Charts section in `Website/AGENTS.md`.
Verified: component tests (data, empty, Table toggle, tooltip on focus, ink-colored labels) and a token test for both themes.

## G3 PPEF on the provider page and in search

Built: `MedicareStatusModel.BillsThrough`, `MedicareSpecialties`, `EnrollmentLocations`; filters `ReassignsToNpi` and `MedicareSpecialtyFilter` (one `EXISTS` each, validator rules); URL keys and chips; a "Medicare billing" block on the provider page and the same lines in the provider PDF. Wording is "bills Medicare through", never "employed by".
Verified: ProviderMedicareTests, PostgresPpefTests on real PostgreSQL, validator tests.
Not verified: the X2.3 done-when (a sampled group's clinician list compared with Care Compare): needs the full PPEF load and a hand check.

## G4 Organization pages and leaderboard

Built: API `organization/leaderboard`, `organization/{npi}`, `organization/{npi}/clinicians`; pages `/organization/:npi` and `/organizations`; sitemap section for organizations with 25 or more clinicians; footer and About links; the limit sentence on every page.
Not verified: browser check against real data; full-scale timings.

## G5 Ownership explorer

Built: API `ownership/summary`, `ownership/owners`, `ownership/owner/{pacid}` (404 for a person) and `map-point/ownership`; pages `/ownership` and `/owner/:pacId`; the facility page falls back to the enrollment when a CCN has no `Facility` row; `docs/profile-ownership-explorer.md`. A flag CMS leaves empty is "not published", never "no". No individual-owner pages.
Not verified: full-scale queries (commands in the profile doc); a filter UI for the owner on the search page.

## G6 Three CMS sources and facility sections

Built: kinds `CmsHospitalCostReport` (59), `CmsPbjNurseStaffing` (60), `CmsNursingHomeProviderInfo` (61) with tables, migration, importers, registry, `refresh-all` order, cadences in both `appsettings.json`, a "Staffing and finances" catalog group, `download-data-extra.ps1`, three profiles; `FacilityModel.CostReport` and `.NursingHome`; facility sections with facts only (no ranks).
Verified on the real files (scratch DB): cost report 6,109 rows to 6,026 CCNs; nursing home info 14,686; PBJ 1,317,134 daily rows to 14,474 CCN-quarters in 9 s; none rejected.
Not verified: CCN match share against `Facility` and `FacilityEnrollment` (needs the full database; SQL is in the profile docs), loading four PBJ quarters (only 2026 Q2 was downloaded), `download-data-extra.ps1` (PowerShell was not run).

## G7 Charts and maps on existing pages

Built:
- Backend: `landing/specialty/{slug}/insights?state=`, `landing/location/{state}/area-insights?city=`, `landing/insights`, `landing/county/{fips}/county-insights`, `facility/{ccn}/clinician-specialties`, `provider/changes/weekly`. Results are cached; the key embeds the computed-table timestamps so a recompute in another process invalidates it.
- Website: `components/InsightSections.tsx` (lazy on every page; a section whose data is missing renders nothing, so pages stay whole), `CountyRateMap` (county choropleth on the supply ramp with the shortage map's quintile rules), `lib/insights.ts`. Pages: specialty (national and state: county map, years since graduation, registrations, billing organizations, top states or counties), location (largest specialties, registrations with two lines, county map for a state), home ("The registry at a glance"), hospital facility page (affiliated clinicians by specialty), `/changes` (changes per week, empty state until the weekly feed has rows), shortage-map county panel (largest specialties).
- About page: "Staffing and finances" and "Charts and maps" sections.
Verified: `ExecutiveInsightsTests` (11, in memory), `LandingControllerIT`, `FacilityControllerIT` and `ProviderControllerIT` additions, vitest for `lib/insights` and every section (data, empty, error, Table toggle), 170 smoke renders, Playwright `e2e/tests/visuals.spec.ts` (mocked API from synthetic fixtures): every chart page at 1280 and 390 px in light and dark, no horizontal scroll at phone width, and an interaction test (hover a bar, Table toggle, county map canvas present, follow a link to the state page). Screenshots are in `src/Nullref.NpiData.Website/test-results/visuals/` (gitignored). County maps are captured on their own (`*-map1-*.png`) because a full-page capture clears a WebGL canvas.
Checked by eye (and fixed from what showed): specialty national and state, home, changes, hospital and nursing home facility pages at 1280 and 390 px. Findings fixed: chart labels were about 7 px at phone width (label size now set per width in `index.css`), month labels collided and the end label was clipped on the phone line chart (fewer labels and value-only end labels through `lib/useNarrow.ts`), the graduation columns' band names collided on a phone (drawn as a bar list there, same order), an "Other" row supplied by a caller was not neutral (`BarList`), and the map frame was too tall on a phone.
All screenshots (every page, 1280 and 390 px, light and dark) were then inspected one by one and an automated clipped-label and overlap check now runs in the visual spec before each screenshot. Fixed: y-axis ticks clipped and the "0" overlapping the first x label at phone width (wider left and bottom margins), 100% bar percent labels drawn at about 7 px (the bar has no viewBox; `chart-svg-px`). Not verified: charts against real registry data, only fixtures; software WebGL needs several seconds for the first frame, so map timing on real GPUs is unknown. Fixture artifacts, not defects: the nursing home fixture shows hospital general information, and the hospital fixture's affiliated-provider list shows an error because that endpoint is not mocked.

## Deviations from the plan

- Location insights route is `landing/location/{state}/area-insights` and the county route is `landing/county/{fips}/county-insights`: NSwag names a client method from the last path segment and two `insights` methods with the same parameter types do not compile. The query strings are as planned.
- Extra endpoints beyond the plan: `landing/insights` (home page), `landing/county/{fips}/county-insights` (county panel), `facility/{ccn}/clinician-specialties` and `provider/changes/weekly` (the plan listed the visuals but named only two endpoints).
- G4 (closed): `ProviderListModel.BillingClinicianCount` is filled for the page in one grouped query (`ProviderService.FillBillingClinicianCounts`), and `ResultsList` shows the line with a link to the organization page.
- G3 (closed): the filter panel has an NPI input and a Medicare specialty code input (`MedicareSpecialtyInput`, `lib/medicareSpecialty.ts`).
- Cache invalidation is by computed-table timestamps in the key, not by a signal after the recompute.
- Generated query constructors reject null strings, so the optional insight filters are small query models (`LandingStateFilterQueryModel`, `LandingCityFilterQueryModel`) and the controller passes an empty string to the service.
- `ControllerValidationTests` and `ModelValidationTests` caught `OwnerPointModel.Name` (G5) missing a `[MaxLength]`; fixed in the G7 follow-up commit.
- `src/nuget.config` was changed in the cloud copy to point at the local feed and was not committed.

## Choices made

- PBJ accepts several files and keeps four quarters; the cost report takes its year from the file name.
- Contract labor share = contract / (salaries + contract), null when missing or the total is not positive.
- Registrations leave out the current month; county rates include counties with a population and no clinicians (zero), and a county without a population has no rate.
- Charts never show made-up numbers: a missing section is simply absent; the weekly change chart says the feed has not started.

## Tests (one project at a time against `npi_svc`)

| Project | Total | Pass | Fail |
|---|---|---|---|
| Import.Tests | 557 | 557 | 0 |
| Services.Core.Tests | 630 | 623 | 7 (baseline: `ProviderSearchTests` x6, `ProviderBulkTests.Export_OverTheCap`) |
| RestApi.Tests | 259 | 256 | 3 (baseline: `ProviderControllerIT` city, firstName, organizationName) |
| RestApi.ValidatorTests | 32 | 32 | 0 |
| Infrastructure.Tests | 85 | 85 | 0 |
| Website vitest | 507 | 503 | 4 (baseline: `ExportButton` cap, `ExternalLink`, `SearchPage` x2) |
| Website smoke | 170 renders | 170 | 0 |
| Playwright `visuals` | 53 | 53 | 0 |

The seven Services.Core and three RestApi failures fail the same way on the baseline commit (`db0529a`); they come from in-memory contains and starts-with behavior. `PostgresSuppressionTests` and one `SnapshotImporterTests` case failed once while other work shared the scratch database and passed when run alone. `eslint` reports one pre-existing error (`HomePage.tsx` media-has-caption). `tsc -b` is clean.

## Not verified, with the commands

- Row counts and run times of the four computed tables: `dotnet run --project src/Nullref.NpiData.Import -- recompute-billing-orgs`, `recompute-market`, `recompute-landing`, then the counts in `SCHEMA.md`.
- `EXPLAIN (ANALYZE)` on organization detail and clinicians for the largest organization, the national leaderboard for family medicine and nurse practitioners, both insights endpoints for national family medicine, and the ownership summary (budgets in plan section 12; record results in `RestApi/AGENTS.md`).
- Hand checks of 10 organizations, 10 owners, 10 hospitals and 10 nursing homes against their source rows.
- X2.3 clinician list against Care Compare for a sampled group.
- `download-data-extra.ps1` on Windows; the four-quarter PBJ load.

## Left for the owner

1. Run V0 (the production load and server rebuild) when ready; nothing here touched the server.
2. Run the full-scale checks above and record the results.
3. Delete `C:\code\npi\_to_delete\` (a temporary bundle moved aside because deleting was not allowed) and review the branch.
4. Decide the open items that block the out-of-scope work: the market brief (V-D1 to V-D4), new map metrics (V3), the staffing rankings rule (V-D10), recruiter signals (V6, V-D11), individual-owner pages (V-D7), the `/map` alias (V-D14).
