# Plan: shortage-area map

Companion to `PLAN.md`, `PLAN-provider-enrichment.md` (E6, HPSA) and `PLAN-provider-enrichment-2.md` (X7, MUA/P). None of those files changes. Read order: `C:\code\standards.md`, `C:\code\jacksontherapy\src\AGENTS.md`, `PLAN.md`, `PLAN-provider-enrichment.md`, `PLAN-provider-enrichment-2.md`, then this file. If this plan and the standard disagree, **stop and ask**.

**Prerequisite:** E1 (generalised importer), E6 (`ZipGeo`, `ShortageArea`) and X7 (`UnderservedArea`, `HealthCenterSite`) are done and loaded. The website (`PLAN.md` step 12–14) is live. The map reads data those phases already import; it adds no new person-level data.

---

## 1. What it is and the value it adds

A public page, `/shortage-areas`, showing a US map coloured by shortage designation, so anyone can see where primary care, mental health and dental shortages are, and jump from a county to the providers who practise there.

- **Patients and researchers:** see designations at a glance instead of reading HRSA tables.
- **Locumfy:** demand view for placement. Shows where clinicians are most needed, and links straight to the clinicians already practising there.
- **The site:** a distinctive, shareable page (each county has its own URL), good for search traffic and the marketing story.

### Honest limits (shown on the page)
- Many HPSAs and MUA/Ps are tract-level or population-level. A county colour means "has at least one designation in this county", not "the whole county is a shortage area". The legend and the county panel say so.
- Designations change; every view shows the HRSA as-of date.
- A designation describes an area, never a provider. The map never ranks or labels individual clinicians.

---

## 2. Decisions to confirm

| # | Decision | Recommendation |
|---|---|---|
| M-D1 | Map library | **MapLibre GL JS** (open source, no key, no billing, works with GeoJSON and vector tiles). Leaflet is the lighter fallback. **Not Google Maps** (needs a public API key and billing; this site is open and keyless). |
| M-D2 | Base tiles | The public `tile.openstreetmap.org` servers forbid heavy use. Use **self-hosted PMTiles** (one static file served by the same Kestrel app, no tile server) or a free-tier provider with attribution. Decide in step M0. Record the licence and attribution text. |
| M-D3 | Boundary geometry | **Phase 1: Census county cartographic boundary file** (simplified GeoJSON, keyed by FIPS), matching the county-level link already used by E6.3/X7. **Phase 2 (only if M0 confirms HRSA boundary files exist and are usable): real designation polygons**, so tract-level designations draw accurately. |
| M-D4 | What is coloured | One discipline at a time (toggle: Primary care / Mental health / Dental / Medically underserved), colour by the **highest HPSA score** in the county (0–25 buckets) or by MUA/P presence. No composite score. |
| M-D5 | Provider counts per county | Shown in the county panel as "{n} active providers practise here" from `GROUP BY practice county` on the existing data. Not used to colour the map. No "providers per capita" metric (needs population data this project doesn't hold). |
| M-D6 | Static vs live data | Boundaries are a **static versioned file** in the website's `public/` folder. Designation data comes from the API. The map never calls a third-party service for data. |
| M-D7 | Kinds | `CensusCountyBoundaries` 39 and (phase 2) `HrsaDesignationBoundaries` 40. Confirm both are free when implementing. |

---

## 3. Phases

### Step M0: Feasibility and profile
1. Check what HRSA publishes for boundaries (HPSA and MUA/P shapefiles or GeoJSON), their size, update cadence, geometry level (county / tract / minor civil division) and terms. Record in `docs/profile-hrsa-boundaries.md`.
2. Profile the Census county cartographic boundary file (current vintage, 20m resolution): feature count, FIPS key, territories included, projection. Record in `docs/profile-census-county-boundaries.md`.
3. Count how many designations are county-level vs sub-county in the loaded `ShortageArea` / `UnderservedArea` data. This decides whether phase 2 (real polygons) is worth doing.
4. Pick the base-tile option (M-D2) and record licence and attribution.
5. **Stop and report** if tiles can't be served within the open, keyless model.

### Step M1: Boundary file and build tool
1. `tools/build-county-geojson/`: a small script (or `Import` command `build-county-geojson`) that reads the Census file, drops properties other than FIPS, name and state, simplifies geometry to a size target (≤ 2 MB gzipped), and writes `Website/public/geo/us-counties.geojson`.
2. The source file lives in `D:\npi\sources\CensusCountyBoundaries\` with its original name, SHA-256 recorded (same rule as the other sources).
3. Record the vintage and simplification tolerance in `Website/AGENTS.md`.

### Step M2: API
New feature slice `Features/ShortageArea` (reads `ShortageArea` and `UnderservedArea`; both are lookup tables, no FK to providers).

| Method | Route | Notes |
|---|---|---|
| `[QueryMethod("CountySummary")] Get(ShortageCountySummaryQueryModel)` | `GET api/v1/shortage-area/county-summary?discipline=` | One row per county that has a designation: `CountyFips`, `CountyName`, `StateCode`, `HighestScore`, `DesignationCount`, `HasGeographic`, `HasPopulation`, `IsRural`. About 3,000 rows. Cached (`_localCache`) for 1 hour; invalidated after an HRSA import. |
| `[QueryMethod("County")] Get(string fips)` | `GET api/v1/shortage-area/county/{fips:regex(^\d{{5}}$)}` | Every designation in that county (name, discipline, type, status, score, as-of date) plus `ActiveProviderCount` and the top 10 NUCC taxonomies by provider count. |

- Models follow the standard (`AbstractValidatableModel, IModel`, `[ReadOnly(true)]` outputs). `discipline` is an enum (`ShortageMapLayerConstants`: Unknown 0, PrimaryCare 1, MentalHealth 2, Dental 3, MedicallyUnderserved 4).
- `ActiveProviderCount` uses the same practice-county join as `InShortageCountyFilter` (practice ZIP → `ZipGeo.CountyFips`). It is computed per request for one county; the summary endpoint does **not** count providers.
- Provider search gains `CountyFipsFilter` (List of 5-digit FIPS ≤ 20) so the map can link to "providers in this county". It uses the same `ZipGeo` join as the shortage filters.
- Controller `ShortageAreaController` (`shortage-area`). Every action `[HasPermissionSkipValidate]`, anonymous, rate-limited like the rest.

### Step M3: Website (`/shortage-areas`)
1. Lazy-loaded `ShortageMapPage`, route `/shortage-areas` and `/shortage-areas/:fips` (county selected, shareable).
2. MapLibre map: base tiles (M-D2), county polygons from the static GeoJSON, fill colour driven by the county-summary response joined on FIPS, five score buckets plus "no designation". Legend always visible.
3. Controls: discipline toggle (URL param `discipline`), state zoom selector, "reset view".
4. County panel (side panel; bottom sheet on mobile): county name, each designation with discipline, type, score, status and as-of date, active provider count, and two buttons: **Find providers in this county** (`/search?countyFipsFilter=…`) and **Open HRSA shortage lookup** (HRSA's own page, for verification).
5. Optional layer: health centre sites as markers (`HealthCenterSite`, from X7) behind a toggle, loaded only when switched on.
6. **State in the URL:** `discipline`, `fips`, and the map's `lng`/`lat`/`zoom`, parsed in `src/lib/searchParams.ts`-style helper with its own test.
7. **Accessibility:** a colour-blind-safe sequential palette (WCAG AA against the dark background `#0B0B1A`); every county is also reachable as a sortable **table view** (toggle "Map / Table"), so the data isn't map-only; keyboard-operable panel; `aria-live` for the selected county; reduced motion respected (no fly-to animation).
8. Dark only, indigo/mint palette from `PLAN-update-search-and-site.md`; the colour ramp uses mint → indigo, not red/green.
9. No stub data on error; loading skeleton; a 429 shows the same "too many requests" message as search.
10. SEO: `/shortage-areas/:fips` sets title and meta description from API data ("Primary care shortage designations in Fulton County, GA"). Add the page to the sitemap. Links from the home page, the About page and the footer.

### Step M4 (optional, only if M0 step 3 justifies it): real designation polygons
1. `import --source HrsaDesignationBoundaries` loads the HRSA boundary files, simplified, into a **static** per-discipline GeoJSON/PMTiles file (built by the tool, not stored in Postgres). No PostGIS.
2. The map draws real boundaries over the county layer. The county wording in the panel becomes more specific where the polygon level is known.
3. Provider-to-designation linking stays county-level (E6.3 principle); the polygons are for display only.

**Done when:** every county that has a designation in `ShortageArea` appears on the map with the right bucket, a sampled set of counties matches HRSA's own lookup (discipline, score, status), the table view and the map list the same counties, and `/shortage-areas/:fips` opens directly to the right county from a pasted URL.

---

## 4. Cross-cutting

- **About page:** add a "Shortage areas" paragraph and row (source HRSA, county-level approximation, as-of date, boundary vintage and attribution for Census and tiles).
- **Scheduling:** HRSA data weekly (existing). Boundary file yearly, only when the vintage changes.
- **Performance:** county-summary under ~100 ms from cache, ~300 ms cold; county panel query under ~300 ms (`EXPLAIN (ANALYZE)` on the provider-count query against the full database, recorded in `RestApi/AGENTS.md`). GeoJSON ≤ 2 MB gzipped, map interactive in under 2 s on a mid-range phone.
- **Contract:** regenerate `openapi.json` / `api-schema.d.ts`; update `ApiClient` only if Locumfy wants the summary endpoints.

## 5. Tests

- **Services.Core.Tests:** county summary per discipline (max score, counts, geographic vs population flags); county detail with and without designations; `null`/empty for an unknown FIPS (404 for a malformed one, 422 on bad `discipline`); `CountyFipsFilter` alone and combined with name + state; `ActiveProviderCount` counts only active providers.
- **RestApi.Tests:** query binding, route constraint on `{fips}`, anonymous-access test, 404 for unknown route.
- **Website:** Vitest for the URL-state helper, legend buckets, county panel (with data / no designations / error), table view parity with the map data; smoke render of `/shortage-areas` and `/shortage-areas/13121` with and without data; Playwright: open the page, switch discipline, click a county, follow "Find providers in this county".
- Relational paths (`ZipGeo` join) checked by hand against PostgreSQL 16 and recorded under "Known gaps".

## 6. Definition of done

- [ ] M0 profiles committed; tile option and licences recorded.
- [ ] County GeoJSON ≤ 2 MB gzipped, vintage recorded, built by a checked-in tool.
- [ ] Map, table view and county pages work anonymously with no key and no third-party data calls.
- [ ] Every view shows the HRSA as-of date and the county-level wording.
- [ ] Colour palette passes WCAG AA; reduced motion respected.
- [ ] `SCHEMA.md` (if any column is added), affected `AGENTS.md`, `openapi.json`, `api-schema.d.ts` updated in the same commits.
- [ ] Deviations recorded with "do not fix back": static boundary files outside Postgres; no PostGIS; no Google Maps; county colour = highest score, not a composite; no per-capita metric.
