# Status: executive release (2026-10-29)

Built from `PLAN-executive-release.md` on branch `executive-release` (created from `executive-phase1`; nothing pushed or merged). Spelling is standard US. No production action was taken, no package was added, no feature flag was changed anywhere but the default-off setting below. Done in a cloud container (.NET 10, PostgreSQL 16, Chromium), not on the owner's machine.

## Decisions

V-D1 to V-D14 are **adopted as recommended in the plan**, as instructed. Nothing in R1 contradicted any of them. Choices R1 made inside them are listed under the package.

## Summary

| Package | Result | Commit |
|---|---|---|
| R1 ProviderSignal and recruiter signals (flagged) | Done | 68ca988 |
| R2 Market brief and PDF | Done | 56de714 |
| R3 Opportunity map metrics | Done (nursing-home county layer not done) | 4cfd21b |
| R4 Staffing demand | Done | 1363fc0 |
| R5 Cross-cutting, docs and status | Done | see `git log` |
| V0 Production load | **Not done: owner only** | none |

## R1 ProviderSignal and recruiter signals (V1.4 and V6)

Built:
- `ProviderSignal` entity and migration `AddProviderSignal`; `ProviderSignals.Recompute` (replaced in one transaction), the `recompute-signals` command (prints `SIGNAL_ROWS=`), hooked into `DerivedTables.RecomputeBillingAndMarket` and `SnapshotImporter` (after `CmsClinicians`, `CmsUtilizationByProvider` and the four state board loads).
- `Features:RecruiterSignals` (default false in `appsettings.json` and compose `FEATURE_RECRUITER_SIGNALS`); `GET api/v1/feature` now also returns `ChangeHistoryStart` (oldest `provider_change` row, null when empty).
- Six filters on `ProviderListQueryModel` with `ValidationResult` rules; `ProviderService` applies them with one EXISTS on `provider_signal` (all on the same row) and one on `provider_change` for recently moved. With the switch off every one is ignored (search only; the plan's export and bulk paths use the same base query, so they ignore them too).
- `ProviderModel.Signals` (`ProviderSignalModel`: license state count, latest out-of-state license state and issue date, billing organization count), filled only with the switch on.
- Website: `lib/searchPresets.ts` (7 presets), URL keys and chips in `searchParams.ts`, a gated "Licenses and billing" filter section and preset chips in `FilterPanel`, a gated "Licenses and billing" panel on the provider page. Docs: AGENTS.md files, `SCHEMA.md`, section 6a of `docs/legal-review-brief.md`, `src/AGENTS.md` status row. Contract regenerated.

Choices:
- Preset names say what the filter is ("Licensed in 3 or more states", "License issued in another state, last 180 days"), not who the person is, so "Locum-ready" and "Early career" from the plan became filter names; the filters are the plan's.
- The Medicare volume percentile is 0 to 99 inside a (primary taxonomy, practice state) group and is null in a group under 5, so a tiny group never ranks.
- The out-of-state line reads "Most recent license outside the practice state: WA, issued ..." because the date is the latest issue date, not the first (the plan's "Licensed in {state} since" would imply the earliest).
- A shared URL that carries a signal filter while the switch is off drops it on the website; the API ignores it.
- The recently moved control appears only when the change feed reaches back 90 days (`ChangeHistoryStart`).

Verified (scratch PostgreSQL, in-memory and Vitest):
- Import.Tests 558 pass (new `ProviderSignalsTests`: license counting, the out-of-state license, a license not on the board, group size, billing, percentiles 0 to 99, no rows for organizations, deactivated providers or a lone provider, idempotent replacement).
- Services.Core.Tests: new `PostgresSignalTests` (each filter alone and combined, switch off ignoring them, the 90-day gate, the provider page signals) and `RecruiterSignalValidationTests`, `FeatureServiceTests`; the only failures are the 7 that fail on `main` (ProviderSearchTests x6, ProviderBulkTests x1).
- RestApi.Tests 259: 256 pass, the 3 baseline `ProviderControllerIT`; `ApiSpecTest` and the generated client pass; ValidatorTests 32 pass.
- Vitest 528: 524 pass, the 4 baseline (ExportButton, ExternalLink, SearchPage x2); new tests for presets (round trip, year arithmetic, hand edited URLs), `signalLines`, and `FilterPanel` with the switch on and off. `tsc -b` clean, `npm run build` ok, smoke 170 renders, eslint clean except the baseline `HomePage.tsx` media-has-caption.

Not verified:
- `provider_signal` row counts and recompute run time at full scale (the full database was not available); the percentile query in particular is untested at 9 M providers.
- That each filter returns the same NPIs as hand-written SQL on the full database (the plan's "done when"); it was checked only on seeded samples.
- Playwright and the real browser rendering of the new filter section and panel (not run); the website smoke renders do not turn the switch on.
- The legal review of section 6a: **do not switch `FEATURE_RECRUITER_SIGNALS` on in production before counsel has seen it.**

## R2: market brief and PDF (V2)

Built:
- `Features/Market` (`IMarketService`, `MarketService`, models, `MarketController`): `GET market/specialties` (cached a day), `GET market/{slug}` with `state`, `cbsa` or `county` (404 unknown slug or area, 422 for more than one area, cached an hour with the supply compute time in the key) and `GET market/{slug}/employers`. Sections: supply per 100k against state and country, graduation bands and retirement exposure with the known-year share, new registrations (90 days, 12 months), demand (ACS, HPSA and MUA counties, health center sites), BLS pay (metro only), Medicare activity, top billing organizations. Each has its own source and as-of date.
- One ranking: employers and the brief's billing section call `OrganizationService.Get(OrganizationLeaderboardQueryModel)`, which now takes `CbsaCode` and `CountyFips` (ZIPs through `zip_county`, cache key extended). `ILandingService` gained `FindSpecialty` and `SpecialtiesByCode`.
- Sitemap section `market` (national and state pages with 5 or more clinicians) and `/market` among the static pages.
- Website: `MarketPage` (hub plus four routes), `lib/market.ts` (URL helper, view), `lib/pdfCommon.ts` (shared with `providerPdf.ts`), `lib/marketPdf.ts`, a link from the specialty landing pages. Contract regenerated.

Choices: the fourth headline tile is the clinician count (the locum-ready pool is omitted); metro and county briefs are `noindex`; short age labels so six columns fit at 390 px.

Verified: Services.Core.Tests (new `MarketServiceTests` 13, `PostgresMarketTests` on real PostgreSQL, sitemap test; only the 7 baseline failures), RestApi.Tests (new `MarketControllerIT`; only the 3 baseline), Vitest 556 (4 baseline), `tsc -b`, build, smoke 179 renders, eslint (baseline only), Playwright `market` and the market pages of `visuals` (light and dark, 1280 and 390 px, no overlap or horizontal scroll) against a mocked API; the PDF was rendered and read (two pages).

Not verified: `EXPLAIN (ANALYZE)` on the full database for the employers ranking and the Medicare sum (the V2.1 performance gate; if over 1 s nationally add `MarketEmployer`), the 10-brief comparison with hand SQL, the real API with Playwright.

## R3: opportunity map (V3)

Built:
- `GET api/v1/market/metric?metric=&slug=&group=` (`IMarketService.Get(MarketMetricQueryModel)`, query `CountyMetric`): exactly one of a specialty slug or a field (taxonomy group, case-insensitive), else 422; unknown specialty or field 404; cached an hour with the `market_supply` compute time in the key. `MarketMetricConstants` (Unknown 0, SupplyPer100k 1, RetirementExposure 2, NewNpiPer100k 3, SupplyGap 4, LocumReadyShare 5) in Domain.Types. Result: every county with a population or a supply row (`value` null where nothing is shown), the clinician count and population, the national rate, `PopulationFloor` (5,000) and `MinimumClinicians` (5).
- Metric rules: rates need 5,000 residents (V-D defaults recorded as constants `MarketService.MetricPopulationFloor`, `MetricMinimumClinicians`); SupplyGap is the county rate as a percent of the national rate; RetirementExposure and LocumReadyShare are shares and need 5 clinicians; a populated county with no clinicians is 0, not missing. LocumReadyShare reads only `provider_signal` (3 or more license states, `LocumReadyMinStates`) and answers 404 while `Features:RecruiterSignals` is off.
- Website: layer `Market` ("Opportunity metrics") on `/shortage-areas` with a metric picker, a specialty picker and a field picker; sequential `--color-metric-1..5` and diverging `--color-gap-1..5` in both themes; legend with printed cut points; table (lowest first for supply and gap, highest first for the shares) matching the map; county panel with the value, the clinician count and an "Open the market brief" link for a specialty; URL keys `discipline=Market&metric=&slug=` (or `supplyGroup=`, `group=` also read); `/map` redirects to the layer. Contract regenerated.

Choices: the gap uses fixed steps (50, 80, 120, 200 percent of national) rather than quintiles so the middle step always means "near national"; the other metrics use quintiles of the counties that have a value; the old Supply layer is untouched; `/map` goes to `/shortage-areas?discipline=Market`.

Verified: Services.Core.Tests (new `MarketServiceTests` metric cases, `PostgresMarketTests` on real PostgreSQL including the locum join), RestApi.Tests (new `MarketControllerIT` cases; only the 3 baseline failures), Vitest (`marketMetric.test.ts`, `ShortageMapPage.test.tsx` market cases, ramp checks in both themes; the other failures are baseline), `tsc -b`, smoke 185 renders, Playwright `visuals` opportunity pages against a mocked API.

Not verified: the metric query at the full database (the unfiltered `market_supply` read for a large group and the `provider_signal` join; if over 1 s add a computed county-metric table), the real API with Playwright, a hand-SQL check of one county per metric.

## R4: staffing demand (V5.2, V5.3)

Built:
- `Features/StaffingDemand` and `StaffingController`: `GET staffing/hospitals`, `staffing/nursing-homes`, `staffing/summary` (details in `Services.Core/AGENTS.md`). Hospitals rank by contract labor share with dollars as the second sort; a share above 25% is an outlier, listed apart (`outliers=true`), unranked, with a note. Nursing homes: contract share of nursing hours in the latest quarter, four-quarter trend, turnover, staffing rating, chain, owner flags; filters for state, CBSA, chain and owner flag. Flagged organization owners come with their PAC ID for the `/owner` links.
- Outlier threshold `OutlierShare = 0.25`, a documented constant set from the real 2024 file (2,984 reports with both figures: median 3.5%, 90th 11.7%, 98th about 25%; 52 above 25%) and recorded in `docs/profile-cms-hospital-cost-report.md`. Checked on the real file with the same formula: it flags 34 of the 35 Kaiser Foundation rows (the Hawaii row, 2.8%, is ranked) and spares University Hospital at Syracuse (21.9%) and Johns Hopkins (15.0%).
- Website: `/staffing-demand` (tabs, state picker, headline row, state and list charts with table views, ranked and outlier tables, CSV download, links to facility and owner pages), route, footer and About text, sitemap static path. Contract regenerated (openapi, `api-schema.d.ts`, `model.g.cs`).
- Also fixed two R3 convention failures in `MarketMetricModel` (`[EnumDataType]`, `[LocalDateTimeRange]`) so the validator tests pass.

Choices: the share is contract labor / (salaries + contract labor), the same as the facility page; only a CCN's one stored report is used (the table keeps one row per CCN); a state median needs 5 facilities; the CSV is built in the browser from the API pages (cap 1,000 rows); the nursing-home county layer in the opportunity map is **not done** (it would need a county metric table over the nursing-home file and a new metric constant; not cheap or consistent with the current layer).

Verified: Services.Core.Tests (new `StaffingDemandServiceTests` 15, `PostgresStaffingDemandTests` on real PostgreSQL covering search, owner flag, outliers and summary), RestApi.Tests (`StaffingControllerIT` 12, `ApiSpecTest`), ValidatorTests 32 of 32, Vitest (`staffing.test.ts`, `StaffingDemandPage.test.tsx`; the other failures are baseline), `tsc -b`, build, smoke 189 renders, Playwright `staffing` (mocked API: state filter, sort, CSV download, tabs) and the staffing pages of `visuals` at 1280 and 390 px in light and dark (read; no overlap or horizontal scroll).

Not verified: the queries on the full database (name and state are correlated lookups per row; if the unfiltered nursing-home list is over 1 s add a computed table), the real API with Playwright, the CBSA filter on PostgreSQL (in-memory only).

## R5: cross-cutting, docs and status

Built:
- Home page band "For executives and recruiters" with four entry points (market briefs, the opportunity map at `/shortage-areas?discipline=Market`, the ownership explorer, staffing demand), each naming its source and cadence from `lib/sources.ts`; test in `HomePage.test.tsx`.
- `lib/sources.ts`: the four CMS PPEF sources (reassignments, practice locations, secondary specialties, additional NPIs) were missing and are added to the "Medicare status and activity" group, with matching `lib/legal.ts` notes (matched by enrollment ID, never by name; correct through PECOS). The other sources already matched the backend catalog.
- About: a "Market briefs and the opportunity map" section; Documentation roadmap: billing relationships now true plus the four PPEF entries.
- `docs/legal-review-brief.md` section 6b (V5): facility names beside self-reported contract labor, the 25% outlier note, questions for counsel. Section 6a (R1) is confirmed as written.
- `PLAN-demo-video.md` section 3a: three optional executive scenes (market brief and PDF, supply gap layer, ownership or staffing), text only; nothing captured.
- `src/AGENTS.md`: six "do not fix back" deviations (billing organization is not an employer; no individual owner pages; PBJ stored as quarterly aggregates only; one cost report per CCN; no chart library; PDFs built in the browser).

Verification on the branch tip (scratch PostgreSQL 16, `npi_svc`, each test project run alone):
- `dotnet build` of the whole solution: 0 errors. `dotnet ef migrations has-pending-model-changes`: none.
- Import.Tests 558 of 558; Infrastructure.Tests 85 of 85.
- Services.Core.Tests 676 of 684: the 7 baseline failures (ProviderSearchTests x6, ProviderBulkTests.Export_OverTheCap) plus `PostgresSuppressionTests`, which fails on a duplicate key in `FeeScheduleService.GetProviderRates` (code this branch does not touch) because the shared scratch database holds leftover fee rows; it passed in an earlier run and is a test-database state problem, not checked on a clean database in this pass.
- RestApi.Tests 292 of 295: the 3 baseline `ProviderControllerIT` search cases.
- Website: `tsc` clean, `npm run build` ok, smoke 189 renders, Vitest 587 of 591 (the 4 baseline: ExportButton, ExternalLink, SearchPage x2), eslint: the baseline `HomePage.tsx` media-has-caption and `e2e/tests/directories.spec.ts` import-type error, both older than this work.
- Playwright against the dev server with no API: `market`, `staffing` and `navigation` pass (14 tests); `pages-smoke`, `provider`, `search`, `shortage-map` and `sources` (32 tests) fail only because they need a running API (500 and ECONNREFUSED on port 6240), so they were **not verified**. The `visuals` run was not repeated in R5 (R2 to R4 ran their pages).

## Left for the owner

1. **V0, the production load**, is yours alone: nothing was run against production or the full 9.8 M row database. Run the loads and `recompute-signals` there, then the full-scale checks below.
2. Full-scale checks not done: row counts of `provider_billing_organization`, `market_supply`, `provider_signal`; `EXPLAIN (ANALYZE)` for the employers ranking, the Medicare sum, the unfiltered `market_supply` read, the `provider_signal` percentile and the nursing-home list (add a computed table where over 1 s); hand checks of 10 organizations, 10 owners, 10 hospitals, 10 nursing homes and 10 market briefs against SQL; each signal filter against hand-written SQL.
3. **Legal review** of sections 6a and 6b of `docs/legal-review-brief.md`; keep `Features:RecruiterSignals` off in production until then.
4. Run the tests on your PostgreSQL 17 (the cloud used 16) and compile on your machine.
5. Cleanup on your machine: delete `C:\code\npi\_to_delete\` (bundles, moved because deleting was not allowed) and stray `.git` temp files (`tmp_idx_*`, the stale lock moved to `.git/stale-maintenance-lock`).
6. Not done: the nursing-home county layer of the opportunity map; the demo video scenes are text only.
