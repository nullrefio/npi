# Plan: executive release, phase 1 (no open decisions, visuals first)

Companion to `PLAN-executive-release.md` and `PLAN-market-intelligence.md`. Neither file changes. This plan is the subset of the executive release that needs **no decision from the owner**, plus a set of charts and maps on pages that already exist. It is written to be handed to an agent and run unattended from start to finish.

Read order: `C:\code\standards.md`, `C:\code\jacksontherapy\src\AGENTS.md`, `PLAN.md`, `PLAN-provider-enrichment-2.md` (section 4, X2), `PLAN-shortage-map.md`, `PLAN-executive-release.md`, then this file. If this plan and the standard disagree, the standard wins: record the conflict in the status file and continue with the standard's way.

---

## 0. How to run this plan (rules for the agent)

1. **Do not stop to ask.** Where this plan leaves a detail open, pick the option that matches the existing code and the principles in §11, record it in the status file under "Choices made", and carry on.
2. **Never touch production.** No SSH, no `deploy.bat`, `push-db-to-server.bat`, `server-import.bat` or `reset-db.bat` against the server, no edits to `~/npi/.env`, no feature-flag changes. Local and test databases only.
3. **No new packages.** No new npm or NuGet dependencies. Charts are inline SVG React components (§2); maps use the MapLibre already in the site. No new PDFs (the provider PDF only gains text lines in G3).
4. **Branch and commits.** Work on a branch `executive-phase1`. One commit (or more) per work package, each building and passing its tests. Do not push, merge or open a pull request.
5. **Status file.** Keep `STATUS-executive-phase1.md` in the repo root, in the style of `STATUS-ops-catalog.md`: per package what was built, what was verified and how, what was not verified and why, choices made, and test counts per project.
6. **Data you can't reach.** If the full local database (9.8 M NPPES rows) isn't available, build and test against fixtures and a small database. Record every full-scale check (§12) as "not verified: needs the full database", with the exact command or SQL to run later. If `D:\npi\sources` isn't available, download into a gitignored `sources/` folder in the repo, or work from header-and-sample fixtures, and say so.
7. **Tests one project at a time** against one database (the known foreign-key interference in `Import.Tests`). The pre-existing `ExternalLink.test.tsx` failure is not yours to fix; note it if it still fails.
8. **Stop only** if a step would need any of the above to be broken, or if the solution stops building and you can't restore it. Write the reason in the status file before stopping.
9. **US spelling** in all text, code comments and docs.

---

## 1. Scope

### In scope (work packages, in this order)
| # | Package | Why no decision is needed |
|---|---|---|
| G1 | Foundation tables and an index | Pure data plumbing over loaded tables, following the `AreaProviderSupply` pattern |
| G2 | Chart kit (shared SVG components and tokens) | Design rules are fixed in §2, colors pre-validated |
| G3 | PPEF on the provider page and in search (X2.3) | Already specified and approved in `PLAN-provider-enrichment-2.md` X2.3 |
| G4 | Organization pages and the billing-organization list | Facts from PPEF, with wording fixed by the PPEF catalog text ("where a clinician bills, not who employs them") |
| G5 | Ownership explorer, neutral version | Facts from loaded owner tables; no headline claim, so no profile gate |
| G6 | Three new CMS sources and facility-page sections (no rankings) | Importers follow the existing source pattern; pages show facts only |
| G7 | Charts and maps on existing pages | Pages and routes already exist; charts show counts and bands, no new definitions |
| G8 | Docs, catalog, contract and the status file | Required by the standard |

### Out of scope (each needs a decision in `PLAN-executive-release.md` §2)
- V0, the production load and server rebuild: owner only.
- The market brief page and PDF (V-D1 to V-D4: specialty level, routes, retirement threshold, new-entrant label). G1 builds the data underneath them.
- The new map metrics: supply gap, retirement exposure, locum-ready share and their floors (V3).
- The staffing-demand **rankings** page and the contract-labor outlier rule (V-D10). G6 loads the data and shows it per facility.
- Recruiter signals, presets and the `ProviderSignal` table (V6, V-D11: legal review).
- Individual-owner pages of any kind (V-D7): not built.
- The `/map` alias (V-D14), home-page positioning beyond the "at a glance" band in G7, and changes to the demo video.

---

## 2. Chart and map rules (apply to every visual in this plan)

### Form: pick by the data's job
| Job | Form | Used for |
|---|---|---|
| Ranking a list (top N) | **Horizontal bar list**, labels left, value at bar end | specialties, billing organizations, owners, states |
| Distribution over ordered bands | **Column histogram** | graduation decades, age bands |
| Change over time | **Line** (one or two series), area only for a single total | registrations per month |
| Parts of a whole over time | **Stacked columns** (at most 3 segments) | employee vs contract hours by quarter |
| Parts of a whole, one moment | **Single stacked bar** (100%), never a pie or donut | facilities by ownership flag |
| One headline number | **Stat tile** (number, label, source and date), not a chart | beds, FTEs, clinician count |
| Where | **County choropleth** (existing county GeoJSON) or **ZIP point map** sized by count | supply per 100k, clinician locations, facilities |

### Color (validated on 2026-10-29 with the dataviz palette validator against this site's surfaces)
Add these tokens to `index.css` under `:root` and `[data-theme='dark']`. Assign categorical slots **in this fixed order, never cycled**; a seventh category folds into "Other".

| Token | Light (surface `#ffffff`) | Dark (surface `#121b2b`) |
|---|---|---|
| `--color-chart-1` blue | `#2a78d6` | `#3987e5` |
| `--color-chart-2` orange | `#eb6834` | `#d95926` |
| `--color-chart-3` aqua | `#1baf7a` | `#199e70` |
| `--color-chart-4` yellow | `#eda100` | `#c98500` |
| `--color-chart-5` magenta | `#e87ba4` | `#d55181` |
| `--color-chart-6` violet | `#6250d6` | `#9085e9` |

Results: light passes lightness, chroma, CVD separation (worst adjacent 9.1) and the normal-vision floor (19.6); three light slots (aqua, yellow, magenta) are under 3:1 contrast, which is legal **only with visible labels or a table view**, and every chart here has both. Dark passes every check (worst adjacent CVD 8.4).
- **Single-series bars and lines** use `--color-primary`.
- **Magnitude** (choropleths, sequential) reuses the existing ramps: `--color-supply-1..5` for supply, `--color-shortage-*` for designations, `--color-price-*` for prices. One hue, light to dark; never a rainbow.
- **Status colors** (`--color-danger`, amber) are reserved for status and never used as a series.
- **Text never wears a series color.** Values, labels and legends use `--color-ink` and `--color-ink-muted`.

### Marks and anatomy
- Bars: thin, 4 px rounded at the data end, anchored square at the baseline, 2 px surface gap between adjacent bars and stacked segments.
- Lines 2 px; markers at least 8 px; recessive gridlines (`--color-border`), axis in `--color-border-strong`.
- **One y-axis, always.** Two measures of different scale are two charts.
- Selective direct labels (end values, the top item), never a number on every point.
- Legend whenever there are 2 or more series, plus direct labels when there are 4 or fewer; none for a single series (the title names it).
- Every chart has a title, a one-line "what this shows", and a **source and as-of line** (the site's existing `SourceNote` component).

### Interaction and access
- Hover and focus tooltips on every bar, point and column (crosshair on lines), with hit targets larger than the mark. Touch: tap shows the tooltip.
- **Every chart has a "Table" toggle** showing the same numbers, and a visually hidden summary for screen readers.
- Both themes are selected deliberately (the token table above), not inverted. AA text contrast. Reduced motion: no animated transitions.
- Phone width: charts reflow to full width, horizontal bar lists replace any wide column chart, and the page has no horizontal scroll.
- **Render and look:** each chart gets a Playwright screenshot at 1280 px and 390 px in light and dark, checked for label collisions and overflow before the package is marked done. Screenshots go in `src/Nullref.NpiData.Website/test-results/visuals/` (gitignored) and are listed in the status file.

---

## 3. G1: foundation tables and an index

1. **Index:** `[Indexed]` (non-unique) on `ProviderMedicareEnrollment.EnrollmentId`. Migration, `SCHEMA.md`.
2. **`ProviderBillingOrganization`** (computed): as specified in `PLAN-executive-release.md` V1.2: one row per individual provider and billing organization (`ProviderId`, `OrganizationProviderId`, `IndividualEnrollmentId`, `OrganizationEnrollmentId`, `EnrollmentState`, `ComputedFromRunId`, `ComputedTimestamp`), both provider columns indexed. Organization side must be `EntityType` Organization; individual-to-individual pairs are dropped and counted. Command `recompute-billing-orgs`, also run after `CmsPpefReassignment` and `CmsPublicEnrollment` loads. Write `docs/profile-billing-organizations.md` (resolved share, dropped rows and reasons, the 20 largest organizations).
3. **`MarketSupply`** (computed): as V1.3, with two changes that keep decisions open: store **raw bands only** (`Years0To9` … `Years40Plus`, `KnownGraduationYearCount`) and **two registration windows** (`NewNpiLast90Days`, `NewNpiLast365Days`); no "licensed in 3+ states" column. Keyed by `CountyFips` + `TaxonomyCode`; groups are sums of codes, so it serves both the taxonomy and the `TaxonomyGroups` views. Command `recompute-market`, also run after NPPES, Doctors and Clinicians, ZIP-to-county and PPEF loads.
4. **`RegistrationMonth`** (computed, new): `TaxonomyCode` (empty string = all), `State` (empty = national), `EntityType`, `Month` (first day), `Count`. Counts every NPI by `EnumerationDate` month for the **last 120 months**, by current primary taxonomy and practice state, **including NPIs deactivated since** (a registration happened either way; the chart says so). Empty-string-allowed keys as in `LandingSpecialtyArea`. Recomputed with `recompute-landing`.
5. All four in `SCHEMA.md` with expected and measured row counts, and in `Import/AGENTS.md` with run times.

**Tests:** Import.Tests on real PostgreSQL for each recompute (resolved and dropped reassignments; bands across a year boundary with a fixed `IDateService`; the 90 and 365 day windows; deactivated NPIs counted in `RegistrationMonth`; idempotent replace).

---

## 4. G2: chart kit

`src/Nullref.NpiData.Website/src/components/charts/`, all inline SVG, typed, no dependency:
- `BarList` (horizontal ranked bars, optional link per row, "Other" row)
- `ColumnChart` (bands or months, single series)
- `StackedColumns` (2 or 3 segments, legend)
- `LineChart` (1 or 2 series, crosshair tooltip, direct end labels)
- `StackedBar100` (one 100% bar with legend and labels)
- `StatTile` (number, label, optional delta text in ink tokens)
- `ChartFrame` (title, subtitle, `SourceNote`, Table toggle, the hidden summary)
- `ZipPointLayer` for the existing map components (circles sized by count, clustered at low zoom)
- `lib/chartScale.ts` (nice ticks, compact number format reusing `lib/format.ts`)

Tokens from §2 in `index.css`. A `/documentation` "Charts" note is not needed; add a short section to `Website/AGENTS.md` with the rules in §2 so later work follows them.

**Tests:** Vitest per component (renders with data, empty state, Table toggle shows the same values, tooltip on focus, labels in ink tokens not series colors); a token test that every `--color-chart-*` exists in both themes.

---

## 5. G3: PPEF on the provider page and in search (X2.3 as approved)

Build `PLAN-provider-enrichment-2.md` X2.3 against the tables as actually built (one source per PPEF file, per `docs/profile-cms-ppef.md`):
- `MedicareStatusModel` gains `BillsThrough` (organization name, NPI, link; from `ProviderBillingOrganization`), `MedicareSpecialties` (primary plus secondary from `MedicareEnrollmentSpecialty`, with NUCC names through the X3 crosswalk where one exists) and `EnrollmentLocations` (city, state, ZIP per enrollment).
- Filters on `ProviderListQueryModel`: `ReassignsToNpi` (10 digits) and `MedicareSpecialtyFilter` (list of provider type codes, at most 20), each one `EXISTS`, with validator rules like the existing filters; `searchParams.ts` keys and tests.
- Provider page: a "Medicare billing" block: "Bills Medicare through" with links to G4 pages, Medicare specialties, enrollment locations, each with the PPEF release date. Wording: **"bills Medicare through", never "employed by"**.
- The provider PDF gains the same lines (text only).

**Done when:** X2.3's own done-when (a sampled group's clinician list compared with Care Compare, differences recorded) is met, or recorded as not verified with the reason.

---

## 6. G4: organization pages and the billing-organization list

API (`Features/Organization`, controller `organization`, anonymous, rate-limited, cached one hour):
| Route | Returns |
|---|---|
| `GET api/v1/organization/{npi}` | NPPES identity; clinician count; counts by primary taxonomy and by credential; clinician counts per practice ZIP (for the map) and per state; top 10 affiliated hospitals (from the clinicians' `ProviderFacilityAffiliation`); owners and flags when the NPI is also an enrolled facility. 404 for an individual NPI or an organization nobody bills through. |
| `GET api/v1/organization/{npi}/clinicians` | Paged `ProviderListModel` (reuse the search projection) with `taxonomyCode` and `state` filters. |
| `GET api/v1/organization/leaderboard?taxonomyCode=&group=&state=&pageNumber=&pageSize=` | Organizations ranked by clinicians billing through them, optionally for one taxonomy code or group and one state. `pageSize` at most 50. |

Website:
- `/organization/:npi`: stat tiles (clinicians, specialties, states); **BarList** of clinicians by specialty (top 12 plus Other); **BarList** by credential; **ZIP point map** of where its clinicians practice; **BarList** of affiliated hospitals linking to facility pages; owners section when present; the clinician list with the existing `Pager`.
- `/organizations`: the leaderboard with taxonomy, group and state pickers (reuse `TaxonomyPicker` and the state list) and a **BarList** of the top 10 above the full table.
- Links: provider page "Bills Medicare through" rows; organization search results get "{n} clinicians bill Medicare through this organization"; footer and About link to `/organizations`.
- Page text states the limit once: "Built from Medicare reassignments: where clinicians bill Medicare, not who employs them. Clinicians who don't bill Medicare aren't counted."
- SEO: title and description from data; sitemap entries for organizations with 25 or more clinicians.

---

## 7. G5: ownership explorer (neutral)

No headline about any one ownership type, so the V4.0 profile gate doesn't apply. The profile is still written (`docs/profile-ownership-explorer.md`: owner counts by type, flag fill rates true, false and null, the 20 largest owners, how many enrollments resolve to a US practice ZIP through their NPI).

API (`Features/Ownership`, controller `ownership`):
| Route | Returns |
|---|---|
| `GET api/v1/ownership/summary?state=&facilityType=` | Facility counts by type, and by each flag value (true, false, not published) for private equity, holding company, REIT, for-profit and nonprofit. |
| `GET api/v1/ownership/owners?search=&flag=&facilityType=&state=&order=&pageNumber=&pageSize=` | Paged **organization** owners with facility counts by type. Individual owners are never listed. |
| `GET api/v1/ownership/owner/{pacId}` | Flags, roles and percentages, and every facility the owner is listed on. 404 for an individual owner's PAC ID. |
| `GET api/v1/map-point/ownership?flag=&facilityType=` | Through the existing `MapPointLayers` mechanism; one point per enrollment at the ZIP center of the NPPES practice address of its NPI. |

Website:
- `/ownership`: a **StackedBar100** per facility type showing each flag as yes / no / not published (one chart per flag, small multiples, so no flag is singled out); the facility map with flag and type toggles; the owners table with a **BarList** of the 10 largest by facility count; state picker.
- `/owner/:pacId`: stat tiles (facilities, types, states); **BarList** of facilities by state; a mini map; the facility list grouped by type. Wording: "CMS lists {owner} as {role} of {n} facilities"; non-ownership roles labeled as such.
- Facility page: organization owners link to `/owner/:pacId`. If `/facility/:ccn` returns 404 for a CCN that has a `FacilityEnrollment` and no `Facility` row (nursing homes, hospices, home health), add the fallback in `FacilityService` (name and type from the enrollment, address from the NPPES record of its NPI).
- Footer and About link to `/ownership`.

---

## 8. G6: three new CMS sources, shown per facility

Sources, files and tables exactly as `PLAN-executive-release.md` V5.0 and V5.1 (`CmsHospitalCostReport` 59, `CmsPbjNurseStaffing` 60, `CmsNursingHomeProviderInfo` 61; confirm the numbers are still free). Files found on 2026-10-28:
- `https://data.cms.gov/sites/default/files/2026-10/46b1f5a0-a9dd-4431-beee-2ee7194b4135/CostReport_2024_Final.csv`
- `https://data.cms.gov/sites/default/files/2026-10/80764db3-e543-4584-8d8b-a0bba30e703b/PBJ_dailynursestaffing_CY2026Q2.csv`
- `https://data.cms.gov/provider-data/sites/default/files/resources/0970c657767e40f8521187d02ba8d0ed_1792181744/NH_ProviderInfo_Oct2026.csv`

Find later releases through `https://data.cms.gov/data.json` (titles "Hospital Provider Cost Report", "Payroll Based Journal Daily Nurse Staffing") and the provider-data metastore (dataset `4pq5-n9py`), in `download-data-extra.ps1`, never by hard-coded URL alone.

Steps:
1. Profiles: `docs/profile-cms-hospital-cost-report.md`, `docs/profile-cms-pbj.md`, `docs/profile-cms-nh-provider-info.md` (fill rates, CCN match share against `Facility` and `FacilityEnrollment`, the contract-labor share distribution, the fiscal-year rule of the cost-report file).
2. Tables, importers, registry, `refresh-all` order, cadences in both `appsettings.json` files, `SourceCatalog` entries in a new group "Staffing and finances", the `lib/sources.ts` copy, About and Documentation text. PBJ: stream the daily file, write quarterly aggregates only, keep four quarters.
3. `FacilityModel` gains `CostReport` and `NursingHome` sections, null when absent.
4. Facility page, **facts only, no ranks or comparisons with other facilities:**
   - Hospitals: "Staffing and finances" with stat tiles (beds, payroll FTEs, intern and resident FTEs, contract labor for direct patient care and its share of salaries plus contract labor), fiscal-year dates and the line "Self-reported to CMS; contract labor is a CMS cost-report line and can include contracted physician groups."
   - Nursing homes: **StackedColumns** of employee vs contract nursing hours per quarter (four quarters) for RN, LPN and aides (one chart per role group, or one chart with the role picker), stat tiles for turnover, administrators who left and staffing rating, the chain name and size.

**Tests:** Import.Tests for each source on real PostgreSQL (headers, whitelist, CCN padding, one cost report per CCN with a two-report fixture, PBJ aggregate against a hand-summed fixture, four-quarter retention); Services.Core.Tests for the facility sections; website renders with and without each section. The cadence coverage test and `SourceCatalogTests` must pass.

---

## 9. G7: charts and maps on existing pages

One new read endpoint per page family, cached one day and invalidated after the recompute that feeds it:
- `GET api/v1/landing/specialty/{slug}/insights?state=` and `GET api/v1/landing/location/{state}/insights?city=`.

| Page | Visuals | Built from |
|---|---|---|
| Specialty landing (`/specialty/:slug`, `/:state`) | **County choropleth** of clinicians per 100k for the specialty (national, or zoomed to the state), using the supply ramp and the same population and quantile-cut rules as the existing Supply layer; **ColumnChart** of years since graduation (the five bands plus unknown, labeled "clinicians who bill Medicare, by years since graduation"); **LineChart** of new NPI registrations per month (36 months); **BarList** of the top 10 billing organizations; **BarList** of the top states or counties | `MarketSupply`, `AreaDemographics`, `RegistrationMonth`, `ProviderBillingOrganization` |
| Location landing (`/location/:state`, `/:city`) | **BarList** of the 15 largest specialties; **LineChart** of registrations (individuals and organizations, two series); for a state, a **county choropleth** of all clinicians per 100k | `LandingSpecialtyArea`, `RegistrationMonth`, `MarketSupply` |
| Home page | A "The registry at a glance" band under the existing hero: **LineChart** of national registrations per month (120 months, individuals and organizations); **county choropleth** of clinicians per 100k (all specialties) linking to the shortage map; **BarList** of the 10 largest specialties | `RegistrationMonth`, `MarketSupply` |
| Facility page (hospitals) | **BarList** of affiliated clinicians by specialty | `ProviderFacilityAffiliation`, `Provider` |
| Change feed (`/changes`) | **StackedColumns** of changes per week by type group (registry, Medicare, exclusions and licenses), last 26 weeks; an empty state that says the weekly feed hasn't started yet when there are no rows | `ProviderChange` |
| Shortage map county panel | **BarList** of the county's 10 largest specialties | `MarketSupply` |

Rules: every chart follows §2; every page still renders fully without the charts when the data is missing (no stub data); the existing landing-page SEO text, structured data and sitemap stay as they are; charts load after the main content (lazy), so page speed doesn't drop.

**Tests:** Services.Core.Tests for both insights endpoints (empty data, a specialty with no county supply, an unknown slug 404); Vitest for each page section (with data, empty, error); smoke renders; Playwright: open a specialty page, hover a bar, toggle Table, open the county map, follow a link.

---

## 10. G8: docs, catalog, contract and status

- `SCHEMA.md`, `Import/AGENTS.md`, `RestApi/AGENTS.md`, `Services.Core/AGENTS.md` and `Website/AGENTS.md` updated in the same commits as the code.
- `openapi.json`, `api-schema.d.ts` and the generated `ApiClient` regenerated.
- About page: the "Staffing and finances" sources, the organization and ownership pages, and the billing-is-not-employment line. Sources page picks up the new catalog entries automatically.
- `STATUS-executive-phase1.md` complete (§0 rule 5), ending with a "Left for the owner" list: run V0; run the full-scale checks listed; take the decisions that unblock the out-of-scope items (§1).

---

## 11. Principles that still apply

From the enrichment plans and `PLAN-easy-wins.md` §0: NPPES is the spine; one source owns one table set; profile first; whitelist columns; absent is not negative; every section carries its date; neutral presentation; no name matching; no addresses from license, exclusion or ownership files; source files kept by kind. Plus:
1. **Billing is not employment**, on every page and in the PDF.
2. **Area facts describe areas.** No chart or label ranks or characterizes an individual clinician.
3. **No individual-owner pages, lists or search.**
4. **No ranks of facilities** in this phase (that waits on V-D10).
5. **Removal and suppression** (W2.2) apply to organization rosters.

---

## 12. Full-scale checks (run if the full database is available; otherwise list as not verified)

- Row counts and run times of the four computed tables.
- `EXPLAIN (ANALYZE)` on: organization detail and clinicians for the largest organization; the national leaderboard for family medicine and for nurse practitioners; both insights endpoints for the national family medicine page; the ownership summary. Budget 300 ms cold for detail and insights, 1 s for national leaderboards; record results in `RestApi/AGENTS.md`. Over budget: precompute (record as a deviation), never weaken a filter.
- 10 organizations, 10 owners, 10 hospitals and 10 nursing homes checked by hand against their source rows.

---

## 13. Definition of done

- [ ] G1 to G8 built on branch `executive-phase1`, one or more commits per package, all test projects passing (one at a time), `tsc`, `eslint` and the production build passing.
- [ ] Every chart follows §2: fixed categorical order, validated tokens in both themes, one axis, direct labels where allowed, tooltips, Table toggle, source and date line, phone width without horizontal scroll; screenshots taken and checked at 1280 and 390 px in both themes.
- [ ] No production action taken, no new package added, no feature flag changed.
- [ ] Nothing in §1 "Out of scope" built.
- [ ] Docs, contract and catalog updated in the same commits.
- [ ] `STATUS-executive-phase1.md` lists what was verified, what wasn't (with the commands to verify it), the choices made, and what's left for the owner.
