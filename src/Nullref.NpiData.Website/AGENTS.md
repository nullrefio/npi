# AGENTS.md

## What this is

The public React 18 + TypeScript + Vite site for the NPI registry: look up a provider by NPI, or search across every dimension the API supports. No login, no accounts. Not part of `NpiData.slnx`.

Master rules: [`../AGENTS.md`](../AGENTS.md). Stack and config copied from `C:\code\jacksontherapy\src\Nullref.JacksonTherapy.Website`.

## Layout

- `src/lib/api.ts`: the only code that calls `fetch`. Wire types come from `src/lib/api-schema.d.ts` (generated, do not edit).
- `src/lib/queries.ts`: TanStack Query hooks and the single `queryKeys` factory.
- `src/lib/searchParams.ts`: search state <-> URL. Every filter, page, page size and sort is a query parameter, named like the API's.
- `src/pages/` lazy-loaded routes, `src/components/` shared UI, `src/index.css` design tokens (light on `:root`, dark on `[data-theme='dark']`; the dark palette is the HireHub look: indigo `#5B4CF0`, mint `#36E6A0`, plus amber, pink, sky and violet brights on a near-black `#0A0A11` canvas; the light palette keeps the hues, darkened where text sits on pale; Inter Tight display, Inter body, JetBrains Mono kickers). `src/lib/theme.ts` is the one place that sets `data-theme` (`localStorage` key `npi-theme`, else the system setting, else light); `index.html` has an inline script that sets it before first paint, so keep the two in step. `ThemeToggle` sits in the header. Colours only through `var(--color-*)`; a new token goes in both themes (`theme.test.ts` checks both, WCAG AA). `public/favicon.svg` is the tab icon.
- `src/lib/providerView.ts`: turns the API record into everything the detail page and the PDF show (one source, so they cannot disagree). `src/lib/providerPdf.ts`: builds the downloadable profile PDF with jsPDF; loaded on demand by a dynamic import from the Download PDF button. `src/lib/display.ts`: initials, stable avatar tones, years-since.
- Search filters are collapsible `<details>` sections (`FilterPanel`) with a live count of set filters; results are two-row cards (`ResultsList`) with sort pills instead of table headers.
- Practice activity (plan E5.2): a **Practice activity (Medicare, year)** panel (`activityView`; `view.practice` is the practice *address*, `view.activity` is this): totals and Part D as rows, the ten most frequent services as a table with a link per code to "providers with this among their top services", one `SourceNote` per file, and the caveat "Medicare fee-for-service only. CMS hides counts under 11. This is not a measure of quality." A null count prints "fewer than 11"; an NPI in none of the files shows "No Medicare practice activity data". The filter panel's Training and affiliations section has a free-text HCPCS box (`HcpcsInput` keeps the typed text locally and sends only whole five character codes) and "Prescribes in Medicare Part D".
- Medicare enrolment (plan E4.2): a **Medicare** panel on every provider page. `medicareView` turns the four CMS files into neutral lines ("Enrolled in Medicare in GA and FL", "Can order and refer Medicare services: Part B and equipment (DME)", "Opted out of Medicare until Jan 31, 2028: sees patients privately", revocations as the file states them, with date, reason and re-enrolment bar) and one `SourceNote` per contributing file. A provider in none of the files shows "No Medicare enrollment data", never "not enrolled". The filter panel's Training and affiliations section has Enrolled in Medicare, Can order and refer and Opted out of Medicare (only `true` is sent).
- State licence boards (plan E8): under a licence in the taxonomy cards, `boardView` prints the board's own words ("Texas Medical Board: Physician and Surgeon, Active, expires Jun 30, 2027"), a discipline line **only when the board's flag is true** (with the board's text verbatim and a link to the board's own look-up; a null flag shows nothing, never "clean"), and "Not found in TX board data ... does not mean the licence is invalid" for a number the file lacks; a `SourceNote` per board (`StateBoardTx`, `StateBoardCa`). A state with no board file shows nothing. The board look-up URLs (`BOARDS` in `providerView.ts`) are unverified. The About page has a "State licence boards" section.
- Industry payments (plan E7): a **collapsed** `<details>` "Industry payments (year)" at the bottom of the provider page, only when `industryPayments` is non-empty (`paymentsView`: "$1,121 in 3 payments; largest: Consulting Fee" per category, a negative total keeps its sign), a neutral explainer ("Reporting is required by law, and a payment is not evidence of wrongdoing"), a link to the Open Payments search home (**deviation:** the plan wanted the provider's own page, whose URL is keyed by a profile id we do not have) and a `SourceNote` for `CmsOpenPayments`. No filter and no sort on amounts, anywhere. The About page has an "Industry payments" section.
- Shortage designations (plan E6.3): the Location section has a "County has a HRSA shortage designation" checkbox group (`inShortageCountyFilter`: PrimaryCare, MentalHealth, Dental; repeated keys, one chip each). The provider page shows a **Health professional shortage areas** panel only when `shortageAreas` is non-empty (`shortageView`: "Practises in a county with a primary care shortage designation", one headline per discipline, details per designation, `SourceNote` for `HrsaHpsa`); otherwise nothing is shown, because no data and no designation both say nothing about the area. Never reword it to "in a shortage area". The About page has a "Shortage designations" section.
- Distance search (plan E6.2): the Location section has "Near ZIP code" (`nearPostalCode`) and a "Within" radius select (`radiusMiles`: 5, 10, 25 = the API default and sent as nothing, 50, 100; disabled without a ZIP and dropped on submit/`withFilters` when the ZIP is empty). Results show the distance after the place (`formatMiles`: "same ZIP", "9.0 mi", "25 mi"). The "Distance" sort pill only appears for a distance search and is the active default there (the API orders by distance unless told otherwise). A removable chip reads "Within N miles of ZIP" and clears both. `api.ts` reads `errorMessage` too, so a 503 shows the API's own sentence; a 422 on `nearPostalCode` lands under the field. The About page says distances are ZIP centre to ZIP centre and approximate.
- HHS-OIG exclusions (plan E3.2): `ExclusionBanner` at the top of the provider page for an exclusion **in effect only** (factual wording: date, authority, how OIG lists it, a link to OIG's own search, `SourceNote` for `OigLeie`); a reinstated entry shows nothing. `StatusBadge` takes `isExcluded` and adds an "Excluded" badge beside the registry status (results and provider page). The filter panel's Status section has an "HHS-OIG exclusion list" select (`exclusionStatus`: Any, ExcludedOnly, NotExcluded). The About page explains the exact-NPI rule. Never reword the banner to say why someone is listed.
- CMS clinician data (plan E2.4): the provider page has **Training and experience** and **Where they practise** panels (individuals only), the `/facility/:ccn` page shows a hospital with its affiliated providers (the normal results list and pager, facility fixed), and the filter panel has a **Training and affiliations** section (school, graduation years, facility type-ahead, telehealth, Medicare assignment; the group PAC ID filter is URL-only, reached from a group's link). `SourceNote` prints "Source: ..., as of <date>" for any section from `GET import-run/by-source/{kind}` (the source's as-of date, else the load date; no date, never a guess, when the source never loaded). Absence is never shown as a negative: an NPI CMS does not list says "CMS has no clinician record for this NPI".
- County boundaries (shortage map plan M1): `public/geo/us-counties.geojson` (3,221 counties, properties only `GEOID`, `NAME`, `STUSPS`), `us-states.geojson` (outlines) and `us-counties.meta.json` (sources, vintages, SHA-256) are **generated** by `tools/build-county-geojson` (`npm ci && npm run build` there; `npm test` for its tests). Census cartographic boundary 1:20m, 2024 vintage, with Connecticut taken from the 2020 vintage (HRSA still uses the old CT counties; the 2022+ planning regions have no designations). Alaska is shifted in longitude so it is contiguous across the antimeridian. Simplified with mapshaper visvalingam keep-shapes at 25% (0.25% dropped the Aleutians), coordinate precision 0.001; about 940 KB, 158 KB gzipped. Puerto Rico is drawn; other territories are table-only. Never hand-edit these files. The source zips belong in `D:\npi\sources\CensusCountyBoundaries\` (SHA-256 in the meta file). `src/lib/geoData.test.ts` guards counts, IDs, CT and size.
- Shortage map data access (plan M3): `fetchCountySummary` / `fetchCountyDetail` in `api.ts`, `useCountySummary` (kept for an hour) / `useCountyDetail` in `queries.ts`. `SearchState.countyFipsFilter` (five digit codes, at most 20, URL-only, shown as a removable chip "County FIPS: 13121") is what the map's "Find providers in this county" link uses.
- Shortage map logic (plan M3): `src/lib/shortageMap.ts` is the pure part (layers, score steps, county index, table rows, URL state `discipline`/`lng`/`lat`/`zoom`, the county in the path). HPSA steps: 1-5, 6-10, 11-15, 16-20, 21 or more (a missing score is the lowest step); MUA/P steps use the lowest Index of Medical Underservice (lower is worse) cut at 45, 52, 57 and 60, the quartiles of the HRSA file. The ramp is `--color-shortage-none` and `--color-shortage-1` to `-5` in both themes (dark = more severe in light mode; lighter = more severe in dark mode), `--color-shortage-selected` for the outline; `shortageMap.test.ts` checks the order by lightness, neighbour contrast, and the outline against the page.
- `openapi.json`: the committed API contract, written by `RestApi.Tests/ApiSpecTest`.

## Commands

```
npm run dev          # Vite on :5173, proxies /api to http://localhost:6240 (VITE_API_TARGET overrides)
npm run verify       # typecheck, lint, test, build, smoke
npm run api:types    # regenerate src/lib/api-schema.d.ts from openapi.json
```

## Conventions

- Components never call `fetch`; they use hooks from `queries.ts`.
- Colours only through `var(--color-*)`.
- The API requires `addressType`, `primaryTaxonomyOnly`, `status`, `includeOtherNames`, `pageNumber`, `pageSize` on every search; `toApiQuery` always sends them.
- Never show stub data on error.

## Tests

- `npm test`: 100 Vitest tests (adds display helpers, providerView, PDF build, extra theme contrast pairs) (searchParams round-trips, format helpers, Pager, StatusBadge, FilterPanel, NPI box routing, JSON-LD).
- `npm run smoke`: server-renders every route with 20 URL permutations in loading, results and empty states (71 renders); fails on a throw, `undefined`/`NaN` or a too-short render. It bundles with esbuild to `smoke/smoke.cjs` (`--packages=external`).
- `e2e/`: Playwright specs; need a running API and a loaded database (see `e2e/README.md`).

## Known gaps / verification status

- The Windows `node_modules` has no Linux native binaries, so the agent VM runs Vitest, the smoke script and typecheck with the Linux `rollup` / `esbuild` binaries on `NODE_PATH` (a 12 MB overlay outside the repo: `npm pack @rollup/rollup-linux-x64-gnu@4.64.0 @esbuild/linux-x64@0.21.5`, unpacked under `node_modules/@rollup/` and `node_modules/@esbuild/`). That is how E2.4 was tested; jsdom start-up is about 40 s per component test file on the VM's mounted disk.

- The redesign (theme, collapsible filters, two-row results, full detail page, PDF) was verified with typecheck, lint, 100 Vitest tests, smoke renders and headless-Chromium screenshots against a mock API, in a Linux copy. Run `npm install` once (new dependency: `jspdf`). The PDF was checked page by page as images; it uses the built-in Helvetica, so characters outside Latin-1 print as plain approximations.
- The PDF and detail page show what the API returns. Fields the importer reads but the database does not keep (fax numbers, EIN, name prefixes, sole-proprietor flag, parent organization, other identifiers) are not available to show.

- The search page runs an empty search on load (all active providers); first-load speed of the exact unfiltered count is not measured on the full 9.55M-row database.

- The Playwright e2e specs were written but **not run**: the agent VM has no browser installed for them and no running full stack.
- `npm run build` was verified once in the VM before the tests were added; `verify` as a whole was not run end to end (the Windows-installed `node_modules` shims broke `.bin` scripts in the VM).

- Built and tested in the agent VM only against the in-memory API tests and a 300k-row database; not verified against the full 9.55M-row database.

## Provider page and sources (plan E9)

- Block order on the provider page: identity, exclusion banner, taxonomy and licences (with the board licence status), training and affiliations, Medicare, practice activity, shortage areas, industry payments (collapsed), then a "Sources" footer (`page-sources`) listing each section's source name and as-of date.
- Absent is not negative: a section with no data is not drawn; nothing says "Not enrolled".
- `lib/sources.ts` holds the source names, descriptions and cadence; the About page shows an "Every source" table from it plus the live import runs (`useImportSources`).
- JSON-LD (`structuredData.ts`) adds `alumniOf`, `hospitalAffiliation` and `memberOf` for individual providers only.
