# Plan: easy wins and remaining public sources

Companion to `PLAN.md`, `PLAN-update-search-and-site.md`, `PLAN-update-deploy.md`, `PLAN-provider-enrichment.md`, `PLAN-provider-enrichment-2.md`, `PLAN-payer-networks.md`, `PLAN-price-transparency.md` and `PLAN-research-grants.md`. None of those files changes, except where §10 **amends** `PLAN-payer-networks.md` P1. Where this file and that plan disagree on P1, this file wins for P1 only.

Read order: `C:\code\standards.md`, `C:\code\jacksontherapy\src\AGENTS.md`, `PLAN.md`, `PLAN-provider-enrichment.md`, `PLAN-provider-enrichment-2.md`, then this file. If this plan and the standard disagree, **stop and ask**.

**Prerequisite:** `PLAN.md` phases 1–2 and `PLAN-provider-enrichment.md` E1 (generalized importer) are done. Each phase names any other phase it depends on. A feature that depends on a source not yet loaded (e.g. exclusion events before E3) ships with that part switched off and turns on when the source lands.

This plan covers two kinds of work:
- **Product and ops (W1–W4, W9):** operating the platform safely, plus the features credentialing teams and Locumfy need most. These are worth more than any further dataset.
- **Public sources (W5–W8, W10–W13):** the remaining free, bulk, republishable data found in the gap review. Each is small next to what's already planned.

---

## 0. Principles

All principles in `PLAN-provider-enrichment.md` §0 and `PLAN-provider-enrichment-2.md` §0 apply unchanged:
- NPPES is the spine.
- One source owns one table set.
- Profile first. Sizes and layouts here are **expected**.
- Whitelist columns.
- Absent is not negative.
- Every section carries its date.
- Neutral presentation.
- No name matching except under `PLAN-research-grants.md` rules.
- No addresses from license, exclusion or ownership files.
- Source files are kept in `D:\npi\sources\<kind>\`.

Additions:

1. **Still no accounts.** Nothing here adds login, user records or stored user data. Watch lists and bulk verification take their NPI lists in the request and keep nothing afterwards.
2. **Uploaded files are never stored.** A bulk-verify upload is processed in the request and discarded. The NPI list doesn't go into logs either: the log shows the row count, never the contents.
3. **Area data describes places, never people.** Census, wage and supply figures go on area and city pages, and in a provider's "Area context" section. They are never turned into a judgment about the provider.
4. **Expensive endpoints get their own rate-limit bucket.** Export and batch endpoints are limited separately from normal search, so one bulk user can't use up the per-IP budget meant for browsing.

---

## 1. Decisions to confirm

| # | Decision | Recommendation |
|---|---|---|
| W-D1 | Order | W1 ops → W2 legal → W3 change history + feed → W4 bulk verify + export → W5 small Medicare lists → W6 fee schedule → W7 area data → W8 facilities (340B, VA) → W9 SEO pages → W10 payer languages → W11 hospital price files (gated) → W12 ACO (gated) → W13 ClinicalTrials.gov (optional). |
| W-D2 | Change feed paging | **Cursor paging** on a monotonically increasing `Sequence` (`?afterSequence=…`), not `PageNumber`. Offset paging over a feed that grows during reads skips or repeats rows. This is a deviation from `PaginatedResponseModel` for this one endpoint. **Ask before implementing** if the standard has a cursor pattern already. |
| W-D3 | Change history retention | 24 months of `ProviderChange` rows, pruned by the importer after each NPPES run. |
| W-D4 | Watch-list size | `POST api/v1/provider/changes/query` with a body of up to **5,000 NPIs**. This covers a credentialing roster without accounts. Larger rosters page through it in batches. |
| W-D5 | Bulk verify size | Up to **5,000 rows** per upload, rate-limited at 10 uploads per hour per IP (bucket `bulk`). |
| W-D6 | Search export | CSV only, capped at the same 10,000 rows as the deep-paging cap. Bucket `bulk`. |
| W-D7 | Full dataset downloads | **No** for now. Bandwidth on the single host is the constraint. Revisit with object storage. |
| W-D8 | Legal review before launch | Bulk verify (W4) and the public exclusion banner (E3/X4) **do not go live** until a lawyer has reviewed the consumer-reporting (FCRA) question and the terms of use. Everything else may ship first. |
| W-D9 | Removal requests | The site mirrors public registries. Corrections go to the source (NPPES, the board, OIG). The **only** in-house action is suppressing **display** of a practice or mailing address when a provider documents a safety reason. The NPI, name, licenses and exclusions stay. Suppressions are kept in `ProviderDisplaySuppression` and survive re-imports. |
| W-D10 | SEO pages and rendering | Client-rendered SPA first, with real `<title>`/meta set per route, a database-generated sitemap and `noindex` on thin pages. Measure indexing in Search Console for 8 weeks, then decide on prerendering. |
| W-D11 | Fee-schedule descriptions | Same rule as `PLAN-price-transparency.md`: descriptions only from CMS public utilization files (E5) or HCPCS Level II. Never AMA CPT descriptors. Codes without an allowed description show the code alone. |
| W-D12 | Money | `decimal(12,2)` for fee-schedule amounts, hospital charges and wages, as in the TiC plan. Confirm against the standard's money rule together with E-D8. |
| W-D13 | Kinds | Append to `ImportFileKindConstants` after `NihReporter 38`: see §2. Confirm nothing has claimed them when implementing. |

---

## 2. Sources

| Phase | Source | Publisher | Key | Kind |
|---|---|---|---|---|
| W5 | Medical Equipment Suppliers (DMEPOS supplier directory) | data.cms.gov | NPI | `CmsDmeSuppliers` 39 |
| W5 | Pending Initial Logging and Tracking: Physicians and Non-Physicians | data.cms.gov | NPI | `CmsPendingEnrollment` 40 |
| W5 | Revalidation Due Date List (+ reassignment variants if useful) | data.cms.gov | Enrollment ID, NPI | `CmsRevalidationDue` 41 |
| W6 | Physician Fee Schedule: RVU file, GPCI file, locality-county crosswalk, conversion factor | CMS PFS relative value files | HCPCS + locality | `CmsPhysicianFeeSchedule` 42 |
| W7 | American Community Survey 5-year: ZCTA and county tables | US Census Bureau (API) | ZCTA5, county FIPS | `CensusAcs` 43 |
| W7 | CBSA delineation file (county → metro area) | US Census Bureau / OMB | County FIPS | `CensusCbsaDelineation` 44 |
| W7 | Occupational Employment and Wage Statistics (May, by metro) | BLS | CBSA + SOC code | `BlsOews` 45 |
| W8 | 340B OPAIS covered entities export | HRSA | 340B ID, Medicare provider number (CCN) | `Hrsa340B` 46 |
| W8 | VA facilities | VA Lighthouse Facilities API | VA facility ID | `VaFacilities` 47 |
| W11 | Hospital standard-charge files (CMS template), found through each hospital's `cms-hpt.txt` | Each hospital | CCN / hospital NPI | `HospitalStandardCharges` 48 |
| W12 | ACO participant lists (MSSP; CMMI models where published) | data.cms.gov / CMS Innovation Center | TIN or NPI, by program | `CmsAcoParticipants` 49 |
| W13 | ClinicalTrials.gov studies and sites | NLM (API v2) | NCT ID | `ClinicalTrialsGov` 50 |

Each source's phase starts with a profile run committed to `docs/profile-<kind>.md`. Each source also gets a row in the About page sources table via `GET api/v1/import-run/sources`.

---

## 3. Phase W1: operations baseline

Do this first. With 20+ scheduled sources, a silent import failure or a lost database is the most likely way the site goes wrong.

### Step W1.1: Backups
- Nightly `pg_dump -Fc` of `npidata`, with 7 daily and 4 weekly dumps kept on a disk other than the database volume. Plus one copy off the host (any storage the deploy target offers).
- **Leave the `stage` schema out of the dump.** Everything in it is rebuilt by the importer.
- **Restore test:** a monthly scripted restore into a scratch database, which then runs the migration runner and a row-count check. Record the last successful restore date in `deploy/AGENTS.md`.
- Raw source files in `D:\npi\sources` are not backed up. They can be downloaded again, and their SHA-256 is on `ImportRun`.

### Step W1.2: Health and staleness
- `GET api/health` (anonymous, exempt from rate limiting). Returns database reachability and, per source kind, the latest succeeded run date. Status is `Healthy`, `Degraded` (some source past its cadence) or `Unhealthy` (database down).
- `SourceCadence` lives in config, per kind, e.g. `NppesFull: 35d`, `OigLeie: 35d`, `HrsaHpsa: 8d`. A source is **stale** when its last success is older than its cadence. It's **missing** when it is configured as enabled but has never run.
- The website footer's "data current as of" stays the NPPES date. The About page sources table shows a "stale" marker per row.

### Step W1.3: Alerts
- An `IOpsNotifier` seam in Infrastructure. Its first implementation posts to a webhook URL from config (`Ops:WebhookUrl`, e.g. a Slack or email relay). With no URL configured it only logs.
- Alerts fire on:
  - a failed import run
  - a source becoming stale
  - a run whose Unmatched count jumps more than 3× above its previous run (usually a sign that the format changed)
  - a backup or restore-test failure
  - free disk on `D:\npi` or the database volume below 15%
- An external uptime check on `https://<host>/api/health`. Note which service is used in `deploy/AGENTS.md`.

### Step W1.4: Logs
Serilog to rolling files with 30-day retention. Client IP appears only in the rate-limiter and request logs (needed for abuse handling), never in import logs. Keep it to 30 days, and state this in the privacy policy (W2).

**Done when:** a deliberately broken import produces an alert, `api/health` reports the broken source as Degraded, and a restore test has passed once.

---

## 4. Phase W2: legal pages and review

### Step W2.1: Pages (website)
| Route | Content |
|---|---|
| `/terms` | Terms of use. The data is mirrored from public sources and provided as-is. It is not a credentialing verification service, and primary-source verification is the user's responsibility. Rate limits and acceptable use apply. |
| `/privacy` | No accounts and no tracking cookies. What is logged (IP for rate limiting, 30 days). Uploaded files are not stored. Analytics, if any are added, are named here. |
| `/data-disclaimer` | Per source: what it is, how it's matched (exact NPI, exact license, county-level area links, name matching only for research), and how to get a record corrected at its source. |
| `/removal` | The W-D9 policy: corrections go to the source, address display suppression is available for documented safety reasons, and a contact address is given. |

Every page footer links all four.

### Step W2.2: Display suppression
- Table **`ProviderDisplaySuppression`**:
  - `ProviderId` (FK, Cascade, unique)
  - `SuppressPracticeAddress` and `SuppressMailingAddress` (bool)
  - `Reason` (string 500, internal)
  - `RequestedDate` and `ReviewedBy` (string 100)
- It's applied in the service mapping layer (`Utilities/Extensions.cs`). A suppressed address returns `null` and adds a `"AddressSuppressed": true` flag. Distance and ZIP search **still match** the suppressed location: the provider can be found, but the address isn't shown. Record that choice in `SCHEMA.md`.
- Rows are added by hand through a small importer command, `suppress --npi … --practice --mailing --reason …`, run by the operator. There's no public endpoint for it.

### Step W2.3: Review (W-D8)
Write `docs/legal-review-brief.md` for counsel:
- what the site shows
- the exclusion banner wording
- the bulk-verify output columns
- the Locumfy use
- the open question of whether this is a consumer report under FCRA

Record the outcome in `AGENTS.md`. W4.1 (bulk verify) and the exclusion banner stay behind a config flag, `Features:BulkVerify` / `Features:ExclusionBanner`, defaulting off until then. This is the one allowed config gate. It doesn't conflict with `PLAN-update-deploy.md`, which covers access to the site, not unreleased features.

**Done when:** the four pages are live and linked, a suppression fixture hides an address but keeps the provider findable, and the review brief is sent.

---

## 5. Phase W3: change history and change feed

The killer feature for credentialing. OIG expects monthly exclusion screening, and today the only way to do it is to re-query everyone.

### Step W3.1: Table `ProviderChange`

| Property | Type | Notes |
|---|---|---|
| `Sequence` | long | Identity, `[Indexed(isUnique:true)]`. The feed cursor. |
| `ProviderId` | Guid | FK, Cascade, `[Indexed]` |
| `Npi` | string 10 | `[Indexed]`. Copied so the feed needs no join. |
| `ChangeType` | `ProviderChangeTypeConstants` | `[Indexed]`, see below |
| `ImportRunId` | Guid | FK, Restrict |
| `DetectedTimestamp` | DateTime | `[Indexed]` |
| `Summary` | string 300 | Human-readable, built from the new values only, e.g. "Practice address changed to Atlanta, GA 30342" |
| `OldValue` / `NewValue` | string? 500 | Compact JSON of only the changed fields |

`ProviderChangeTypeConstants`: Unknown 0, NewProvider 1, Deactivated 2, Reactivated 3, NameChanged 4, PracticeAddressChanged 5, MailingAddressChanged 6, TaxonomyChanged 7, CredentialChanged 8, ExclusionAdded 9, ExclusionRemoved 10, MedicareRevoked 11, MedicareOptOutStarted 12, MedicareOptOutEnded 13, LicenseStatusChanged 14, PendingEnrollmentAdded 15, PendingEnrollmentCleared 16. Append-only.

A `NewProvider` event is written only for weekly runs and later monthly runs. The **first full load writes no events**, otherwise the table would start with 9.5M rows.

### Step W3.2: Detection in the importers
- **NPPES (hash-merge, PLAN.md §5):** for providers whose `source_hash` changed, compare the old row with the staged row field by field in SQL, inside the same chunk transaction. Write one `ProviderChange` per changed field group. Rows with an unchanged hash are skipped, so the cost scales with what actually changed.
- **Snapshot-replace sources (E1.2):** before deleting, compute the set difference between the current table and stage for each source's "flag" key:
  - LEIE / SAM / state Medicaid: the provider is listed or not
  - revocation
  - opt-out period
  - board license status
  - pending enrollment

  Write the add and remove events in the same transaction as the replace.
- A source whose run touches more than 5% of its providers with change events is treated as a suspected format change. The run **fails before commit** unless `--accept-mass-change` is passed. This stops a broken file from flooding the feed and every subscriber.
- Pruning (W-D3) runs after each successful NPPES import.

### Step W3.3: API
| Route | Request | Notes |
|---|---|---|
| `GET api/v1/provider/changes?afterSequence=&changeTypeFilter=&stateFilter=&limit=` | `GetProviderChangesQuery` | Cursor feed (W-D2). Returns `{ items, nextAfterSequence }`. `limit` defaults to 100, max 1,000. |
| `POST api/v1/provider/changes/query` | `QueryProviderChangesQuery` | Body `{ npis: [...≤5000], afterSequence?, since?, changeTypeFilter? }`: the "watch list" call (W-D4). Bucket `bulk`. |
| `GET api/v1/provider/{npi}/history` | `GetProviderHistoryQuery` | One provider's changes, newest first, paged with the standard pattern |

All are anonymous with `[HasPermissionSkipValidate]`. Update `ApiClient` so Locumfy can poll the feed nightly with its candidate NPIs.

### Step W3.4: Website
- A "Record history" section on the provider page (the last 24 months, collapsed when there are more than 5 entries). Entries are neutral, dated and linked to the source.
- `/changes`: a public "recent changes" page with filters for type and state. For example, "new exclusions this month in GA". It reuses `Pager` (cursor variant with Next/Previous).

**Done when:** applying a weekly NPPES file produces the expected events for a fixture set, a second apply produces none, and a doctored LEIE file that drops 10% of rows is refused without `--accept-mass-change`.

---

## 6. Phase W4: bulk verify and export

### Step W4.1: Bulk verify (behind `Features:BulkVerify`, W2.3)
- Endpoint `POST api/v1/provider/verify-batch`, `multipart/form-data` CSV or a JSON body. Columns: `npi` (required), plus optional `last_name`, `license_state` and `license_number`. Up to 5,000 rows (W-D5), in bucket `bulk`.
- It is processed in chunks of 500 through the same queries as `FindMany`, and streams a CSV back with:

| Column | Meaning |
|---|---|
| `row` | Input row number |
| `npi`, `npi_valid` | Check digit valid |
| `found`, `status` | Active / Deactivated / NotFound |
| `deactivation_date` | |
| `last_name_match` | Yes / No / NotProvided |
| `name`, `credential`, `primary_taxonomy` | |
| `excluded`, `exclusion_sources` | e.g. `LEIE;SAM;NY-Medicaid` (once E3/X4 are loaded) |
| `medicare_status` | Enrolled / OptedOut / Revoked / Pending / NoData |
| `license_found`, `license_status`, `license_expiration` | When a license was provided and the state is loaded (E8/X5), else `NotLoaded` |
| `as_of_*` | One column per source used |

- **Nothing is stored or logged except the row count** (principle 2).
- Website `/verify`: upload or paste, show a summary (found, deactivated, excluded, mismatched names), a preview of the first 50 rows, and a download of the full CSV. A short notice at the top links to `/terms` and states that this is not primary-source verification.

### Step W4.2: Search export
- `GET api/v1/provider/export?<same query as search>` streams CSV in bucket `bulk`, capped at 10,000 rows (W-D6). Output columns are the list-model fields plus as-of dates.
- An "Export CSV" button on the search page, disabled when the result count is over 10,000. In that case the button explains why and suggests narrowing the search.

### Step W4.3: Rate-limit buckets
`RateLimiterInstaller` gets named policies:
- `standard` (existing, 120 requests/min)
- `bulk` (10 requests/hour per IP for verify-batch, changes/query and export)

Both come from config. Static files, Swagger UI assets and `api/health` are exempt.

**Done when:** a 5,000-row upload returns in under 30 s against the full database, a fixture covering every status renders the right columns, and the export matches the on-screen search for the same URL.

---

## 7. Phase W5: small Medicare lists (extends E4/X2)

### Step W5.0: Profile
Profile all three sources. Confirm:
- DMEPOS: supplier columns (supplies list, specialties, accepts-assignment flag, location fields) and rows per NPI
- the pending lists: the expected layout is NPI plus name only. Confirm whether there is a "pending since" date.
- the revalidation list: due date and adjusted due date fields, the meaning of "TBD", and the enrollment ID format against X2

### Step W5.1: Tables

**`ProviderDmeSupplier`**: one row per supplier location

| Property | Type | Notes |
|---|---|---|
| `ProviderId` | Guid | FK, Cascade, `[Indexed]` |
| `BusinessName` / `PracticeName` | string 200 / string? 200 | As published |
| `AddressLine1`, `City`, `State`, `Zip5`, `Phone` | | Business location as published. Organizations only, so allowed. |
| `AcceptsAssignment` | bool? | |
| `SupplyCategories` | string? 1000 | Joined with `; `, display |
| `SupplyCategoryCodes` | child table `ProviderDmeSupplyCategory(ProviderDmeSupplierId, CategoryCode 20 [Indexed])` | For filtering. The code list is confirmed in the profile. |

**`ProviderMedicarePending`**: 1:1. `ProviderId` (unique), `Category` (`PendingEnrollmentCategoryConstants`: Unknown 0, Physician 1, NonPhysician 2), `PendingSince` (DateTime?, only if published).

**`MedicareRevalidationDue`**: `EnrollmentId` 15 (`[Indexed(isUnique:true)]`), `ProviderId` Guid?, `DueDate` (DateTime?), `AdjustedDueDate` (DateTime?), `IsDueDateTbd` (bool). "TBD" becomes null plus the flag.

### Step W5.2: API and website
- `MedicareStatusModel` (E4) gains `EnrollmentPending` (category and as-of date) and `RevalidationDueDate` (adjusted date first, then due date; "Not yet set by CMS" when TBD).
- Filters: `IsDmeSupplier` (bool?), `DmeSupplyCategoryFilter` (List ≤20), `MedicareEnrollmentPending` (bool?).
- Provider page: a "Medical equipment supplier" section for DMEPOS organizations (categories, assignment, locations). The Medicare section gets the plain-language lines "Medicare enrollment pending as of {date}" and "Medicare revalidation due by {date}".
- Change events (W3): `PendingEnrollmentAdded` and `PendingEnrollmentCleared`.

**Done when:** sampled NPIs match the CMS files, and a provider absent from the pending list shows nothing (not "not pending").

---

## 8. Phase W6: Medicare Physician Fee Schedule

The cheapest pricing anchor on the site: every code in every locality, with no TiC-scale processing.

### Step W6.0: Profile
- Profile the current year's RVU file (work, practice-expense facility and non-facility, malpractice RVUs, status indicators, global days, modifiers).
- Profile the GPCI file and the locality-county crosswalk.
- Record the conversion factor and its source document.
- Record which codes are status `A`/`R`/`T` (payable) and leave out the rest.

### Step W6.1: Tables
- **`FeeScheduleLocality`**: `Year`, `CarrierNumber` 5, `LocalityCode` 2 (named composite unique `(Year, CarrierNumber, LocalityCode)`), `Name` 200, `State` 2.
- **`FeeScheduleLocalityCounty`**: `Year`, `CarrierNumber`, `LocalityCode`, `CountyFips` 5 (`[Indexed]`). The county comes from the crosswalk. Where the crosswalk names counties by text, resolve them through the Census county list loaded in W7, and record any that don't resolve in the profile.
- **`FeeScheduleRate`**: `Year`, `HcpcsCode` 5 (`[Indexed]`), `Modifier` 2?, `CarrierNumber`, `LocalityCode`, `NonFacilityAmount` / `FacilityAmount` (decimal 12,2), `GlobalDays` 3?. Computed in the importer as `[(wRVU × wGPCI) + (peRVU × peGPCI) + (mpRVU × mpGPCI)] × CF`. The formula and CF go in `Import/AGENTS.md`. Expected size is about 10k codes × about 110 localities, roughly 1M rows. Snapshot replace per year.

Only the current year is kept, plus the previous year so a year-over-year change can be shown.

### Step W6.2: API and website
- `GET api/v1/fee-schedule?hcpcsCode=&state=&countyFips=` returns the rate per locality (paged, anonymous).
- `ProviderModel.PracticeActivity.TopServices` (E5) items gain `MedicareRateHere`, the non-facility or facility amount for the provider's practice-ZIP locality. Labeled "Medicare fee schedule amount in this area" and stated as approximate, because ZIP → county is approximate.
- `/price/{hcpcsCode}` page: the Medicare amount by locality as a table and state map, the year-over-year change, and the TiC regional benchmark (`PLAN-price-transparency.md` T3) when that exists. The description follows W-D11.
- No sort or filter of **providers** by price.

**Done when:** sampled code × locality amounts match the CMS PFS look-up tool for the same year to the cent.

---

## 9. Phase W7: area data (extends E6, X7)

For Locumfy demand analysis and for the city pages in W9. Depends on E6 (`ZipGeo` with county FIPS).

### Step W7.1: Census
- **ACS 5-year** through the Census API (key in config, never committed), at ZCTA and county levels. About 10 variables, chosen in the profile:
  - total population
  - median age
  - share 65+
  - median household income
  - share uninsured
  - share with a disability
  - share speaking a language other than English at home

  Table **`AreaDemographics`**: `GeographyType` (`AreaGeographyConstants`: Unknown 0, Zcta 1, County 2, Cbsa 3), `GeographyCode` 10 (composite unique with type and `SurveyYear`), the metric columns (all nullable), and `MarginsJson` (string?, for later). Values Census marks unreliable are stored as null.
- **CBSA delineation:** table `CountyCbsa` (`CountyFips` unique, `CbsaCode` 5 `[Indexed]`, `CbsaTitle` 200, `MetroType` Metro/Micro). A small file, loaded through EF.

### Step W7.2: Supply computed from our own data
- No AHRF. Supply is **computed** from NPPES after each NPPES import: active individual providers per county by taxonomy group, against the ACS county population.
- Table **`AreaProviderSupply`**: `CountyFips`, `TaxonomyGroup` (string 50, from a checked-in grouping map of NUCC classification → group: Primary care, Psychiatry & mental health, Nursing (NP), PT/OT, Dental…), `ProviderCount`, `Per100k` (decimal 8,2), `ComputedFromRunId`.
- This avoids AHRF's third-party data terms, and the figure is consistent with what the search returns.

### Step W7.3: BLS wages
- **OEWS** May data, metro and nonmetro areas, SOC major groups 29 and 31 only. Table **`OccupationWage`**: `Year`, `AreaCode` 7 (CBSA or BLS nonmetro area), `SocCode` 7 (`[Indexed]`), `Employment` int?, `HourlyMedian`, `AnnualP10` / `P25` / `Median` / `P75` / `P90` (decimal 12,2, nullable when BLS suppresses).
- **Taxonomy → SOC map:** a checked-in, hand-maintained CSV (`Import/Data/taxonomy-soc-map.csv`) covering about 40 common clinician taxonomies. For example, NP → 29-1171, PT → 29-1123, RN → 29-1141, PA → 29-1071, the physician groups → 29-12xx. Taxonomies not in the map show no wage line.

### Step W7.4: API and website
- `ProviderModel.AreaContext` (X7) gains, for the practice county:
  - population
  - a "providers in this field per 100k (county)" line comparing the county with the state figure
  - the metro median wage for the matched occupation, labeled "BLS median wage for {occupation} in {metro}, {year}: not this provider's pay"
- `GET api/v1/area/{countyFips}`: demographics, supply by group, HPSA/MUA lines and wages for the metro (anonymous). The W9 city pages and Locumfy use it.
- Locumfy: no changes in this plan. The API is enough.

**Done when:** sampled counties match Census and BLS published tables, and supply counts for a county equal a search filtered to that county and taxonomy group.

---

## 10. Phase W8: facilities (extends E2)

### Step W8.1: 340B covered entities
- Profile the OPAIS export: entity ID, entity type (DSH, CAH, FQHC, Ryan White…), name, address, Medicare provider number, grant number, participation start and termination dates, and contract pharmacy count.
- Table **`Facility340BEntity`**:
  - `Entity340BId` 20 (unique)
  - `EntityType` 50
  - `Name` 200
  - `City` / `State` / `Zip5`
  - `Ccn` 6? (`[Indexed]`)
  - `ParticipatingSince`, `TerminatedDate?`
  - `ContractPharmacyCount` int?

  It links to `Facility` by CCN when present. Contract pharmacy details aren't imported (a count only).
- Facility page: a "340B program participant since {date}" line. Facility search: filter `Is340B` (bool?).

### Step W8.2: VA facilities
- VA Lighthouse Facilities API (free key, in config). Facilities of type health, with name, classification, address, lat/lng, phone and services list.
- Table **`VaFacility`**: `VaFacilityId` 20 (unique), `Name` 200, `Classification` 100, address fields, `Zip5` `[Indexed]`, `Latitude` / `Longitude` (taken from the API, since VA publishes them), `Phone`, `Services` string? 1000.
- No link to individual providers (VA clinicians often have no public facility tie). Shown in:
  - facility search as a separate "VA" type
  - a provider's Area context as "VA medical facilities within 25 miles: N"
  - city pages (W9)

**Done when:** sampled 340B entities and VA facilities match HRSA's and VA's own lookups.

---

## 11. Phase W9: search-engine landing pages

Depends on W7 for the area figures. It works without W7, just with less on each page.

### Step W9.1: Pages
| Route | Content |
|---|---|
| `/specialty/{taxonomySlug}` | What the specialty is (NUCC definition), active count nationally, top states, link to search |
| `/specialty/{taxonomySlug}/{state}` | Count, top cities, supply per 100k vs national, sample providers (first page of the search), link to the full search |
| `/specialty/{taxonomySlug}/{state}/{citySlug}` | Same at city level, plus area context (W7) |
| `/location/{state}` and `/location/{state}/{citySlug}` | All specialties in a place, with counts |
| `/price/{hcpcsCode}` | From W6 |

- Slugs come from the database. City slugs are `lowercase-hyphenated` with a disambiguating county suffix where two cities share a name in one state.
- Each page is a search with fixed filters plus a summary block. There are no hand-written pages.

### Step W9.2: Indexing rules (W-D10)
- A page is indexable only when its search returns **at least 5 active providers**. Otherwise it renders with `noindex` and doesn't appear in the sitemap.
- `GET /sitemap.xml` is a sitemap index generated by the RestApi from the database:
  - provider pages, in chunks of 50,000
  - specialty × state and specialty × city pages that pass the threshold
  - price pages

  It is regenerated after each NPPES import and cached on disk.
- Canonical URLs on every page. Search pages (`/search?...`) are `noindex`.
- Structured data: `ItemList` on the list pages, and the existing `Physician` / `MedicalOrganization` JSON-LD on provider pages.

### Step W9.3: Measure
Register Search Console. After 8 weeks, record indexed and submitted counts per sitemap section in `Website/AGENTS.md`, then decide on prerendering.

**Done when:** the sitemap validates, threshold pages are excluded, and every landing page renders correctly in the smoke test (`smoke/smoke.tsx` adds the new routes).

---

## 12. Phase W10: languages and accessibility (amends `PLAN-payer-networks.md` P1)

### Step W10.1: Mapping
`PlanNetMapper` also reads:
- `Practitioner.communication` (and `PractitionerRole` language extensions where a payer uses them), as BCP-47 language codes
- `Location` accessibility (Plan-Net accessibility extension) and `HealthcareService` languages where published

### Step W10.2: Tables
- **`ProviderLanguage`**: `ProviderId` (FK, Cascade, `[Indexed]`), `LanguageCode` 10 (`[Indexed]`), `SourcePayerId`, `SourceRunId`. De-duplicated per provider × language × payer.
- **`ProviderNetworkListing`** gains `Accessibility` (string? 300, the published codes joined with `; `).

### Step W10.3: API and website
- Filter `LanguageFilter` (List ≤10).
- Provider page: "Languages (listed in {payer}'s directory as of {date})". When payers disagree, show the union with each language's sources. Never shown without the payer attribution.
- Search filter panel: a language picker over the languages present in the data.

**Done when:** a sampled provider's languages match the payer's own directory.

---

## 13. Phase W11: hospital standard-charge files (gated)

Smaller than TiC, but discovery and format variety make it the riskiest phase here. Start with a feasibility gate.

### Step W11.0: Feasibility
1. Pick the hospitals (CCN from `Facility`) in **three states**. Find each hospital's website, read `/cms-hpt.txt` and record the listed file URL, format (CSV tall, CSV wide or JSON), template version and size in `docs/hospital-price-survey.md`.
2. Parse 10 files with a throwaway tool under `tools/hpt-spike/`. Record:
   - template conformance
   - share of rows with dollar amounts versus percentages/algorithms
   - payer naming
   - how well the codes match the W-D11 service list
3. **Stop and report** if fewer than 60% of surveyed hospitals publish a parseable template file, or if the median parse needs per-hospital code.

### Step W11.1: Tables (only after go)
- **`HospitalPriceSource`**: `Ccn` (unique), `WebsiteUrl`, `IndexFileUrl`, `MrfUrl`, `Format`, `TemplateVersion`, `LastFetched`, `LastStatus`.
- **`FacilityStandardCharge`**:
  - `Ccn` `[Indexed]`
  - `ServiceCode` 10 `[Indexed]` and `CodeType`
  - `Setting` (inpatient/outpatient)
  - `GrossCharge`, `DiscountedCash`, `DeidentifiedMin`, `DeidentifiedMax`
  - `PayerCount`
  - `NegotiatedMedian` (all decimal 12,2, nullable)
  - `SourceUpdatedDate`

  Aggregated per hospital × code × setting. Payer-level rows are not stored.

### Step W11.2: Use
- Facility page: a "Published prices" section (cash price, range across payers) for the shoppable list.
- `/price/{code}` adds hospitals in the state.
- Same caveats as TiC: not a patient's cost. Show only dollar amounts.

**Done when:** sampled hospitals' figures match their own published files.

---

## 14. Phase W12: ACO participation (gated)

### Step W12.0: Profile and decide
Profile the MSSP participant file and any CMMI model lists. MSSP is expected to list participants by TIN and legal name, **with no NPI**. Record per program whether an NPI or a CCN is present.

### Step W12.1: Rules
- **Link to a provider or facility only by a published NPI or CCN.** Participants listed only by TIN or name are **not** linked (principle: no name matching). They appear on the ACO page, unlinked.
- Tables:
  - **`Aco`**: `AcoId` 20 (unique), `Name`, `Program` (`AcoProgramConstants`: Unknown 0, Mssp 1, Reach 2, Other 3), `Track` 50?, `StartDate`, `ServiceAreaStates` 200?
  - **`AcoParticipant`**: `AcoId`, `ParticipantName` 200, `Npi` 10? `[Indexed]`, `Ccn` 6? `[Indexed]`, `ProviderId` Guid?

### Step W12.2: Use
- `/aco/{acoId}` page listing participants (linked where possible).
- Provider and facility pages: "Participates in {ACO} (Medicare Shared Savings Program)" only when linked.
- Filter `AcoProgramFilter`.
- **Stop and report** if linked participants are under 10% of rows across programs. In that case, ship only the ACO pages.

**Done when:** linked participants match the CMS file, and no participant is linked by name.

---

## 15. Phase W13: ClinicalTrials.gov (optional)

Depends on `PLAN-research-grants.md` R2 (the matcher) for any person link. The site-level part has no dependency.

### Step W13.1: Import
- API v2, paged and rate-limited per NLM guidance. Keep studies that are `RECRUITING`, `NOT_YET_RECRUITING` or `ACTIVE_NOT_RECRUITING`, plus those completed in the last 5 years.
- **`ClinicalStudy`**: `NctId` 11 (unique), `Title` 300, `Conditions` string? 1000, `Phase` 20?, `Status` 30, `StartDate` / `CompletionDate`, `LeadSponsor` 200.
- **`ClinicalStudySite`**: `ClinicalStudyId`, `FacilityName` 200, `City`, `State`, `Zip5` `[Indexed]`, `Status` 30.
- Site contact names, emails and phones are **not imported**.
- `Overall officials` names are kept only in a matcher-input table (`ClinicalStudyOfficial`). They feed the R2 matcher under its threshold and override rules.

### Step W13.2: Use
- Facility page: "Recruiting studies at this site" when the site ZIP and a normalized facility name match a `Facility` in the same ZIP. This is an **exact** match after normalization, done with the R2 normalizer. Unmatched sites appear only on area pages.
- Area context and city pages: "Recruiting studies within 25 miles: N", with a link to a filtered list.
- Provider page: a "Clinical trials" sub-section under "Research funding" (R3), only through matcher links above the threshold, with the same match wording and report link.

**Done when:** sampled site counts match ClinicalTrials.gov searches for the same ZIP and radius, and the matcher's precision test (R7) covers trial officials.

---

## 16. Cross-cutting

1. **Provider page order** (extends X §11):
   - header
   - exclusion banner
   - Overview
   - Other locations
   - Training & experience
   - Where they practice
   - Specialties & licenses
   - Languages
   - Medicare (incl. pending, revalidation, ACO)
   - Medical equipment supplier
   - Practice activity (with Medicare rate here)
   - Area context (HPSA, MUA/P, supply, wages, VA, trials nearby)
   - Electronic contact
   - Research funding and trials
   - MIPS (collapsed)
   - Industry payments (collapsed)
   - Record history (collapsed)
   - Sources
2. **About page:** every new source gets a row in the sources table, with its stale marker (W1.2). Link the four legal pages.
3. **Provider PDF:** add pending and revalidation, DME categories, languages with payer attribution, and the last 5 history entries. Each item carries its as-of date.
4. **Scheduling** (extends E9 step 6 and X §11.4):

   | Source | Cadence |
   |---|---|
   | DMEPOS suppliers | monthly |
   | Pending lists | weekly |
   | Revalidation | monthly |
   | Fee schedule | yearly + quarterly corrections |
   | ACS | yearly |
   | CBSA | when OMB revises |
   | OEWS | yearly |
   | 340B | weekly |
   | VA | monthly |
   | Hospital files | quarterly |
   | ACO | yearly |
   | ClinicalTrials.gov | weekly |
   | Supply recompute and sitemap | after every NPPES import |

   Cadences go into `SourceCadence` config (W1.2).
5. **Performance:** EXPLAIN (ANALYZE) on:
   - the change feed at depth
   - `changes/query` with 5,000 NPIs
   - verify-batch chunks
   - export at 10,000 rows
   - each new filter combined with name + state
   - landing-page queries

   Record the results in `RestApi/AGENTS.md`.
6. **Contract:** regenerate `openapi.json` / `api-schema.d.ts`. Update `ApiClient` with the change feed, `changes/query`, verify-batch and the area endpoint for Locumfy.

---

## 17. Tests

- **Import.Tests:**
  - a sample per source (real header, about 20 synthetic rows)
  - NPPES change detection per field group
  - no events on a first full load
  - the mass-change guard refusing and then accepting with the flag
  - snapshot-replace add/remove events
  - history pruning
  - revalidation "TBD"
  - fee-schedule formula against hand-computed amounts
  - ACS unreliable values becoming null
  - supply recompute
  - taxonomy → SOC map coverage
  - 340B CCN link
  - ACO rows without NPI staying unlinked
  - trial site contacts not stored
  - the SSN-pattern guard on every new free-text field
- **Services.Core.Tests:**
  - change feed cursor (no skips or repeats while rows are inserted between pages)
  - `changes/query` limits
  - display suppression (address hidden, provider still found by ZIP)
  - verify-batch statuses for every combination
  - export cap
  - each new filter alone and combined
  - `null` sections when a source has no data
- **RestApi.Tests:**
  - `bulk` bucket returns 429 independently of `standard`
  - `api/health` exempt from the limiter and reporting a stale source as Degraded
  - feature flags hiding verify-batch and the banner
  - multipart CSV binding
  - anonymous-access test on every new endpoint
- **Website:**
  - `/verify` upload, summary and download
  - export button disabled over 10,000
  - history section
  - `/changes` cursor pager
  - every landing route in the smoke test, including below-threshold `noindex`
  - legal pages linked from the footer
  - Playwright: verify a 100-row file, then open an excluded provider from the result
- Relational paths (change detection SQL, cursor feed, sitemap queries) are checked by hand against PostgreSQL 16 and recorded under "Known gaps".

---

## 18. Definition of done

- [ ] Backups run nightly. A restore test has passed. `api/health`, staleness and alerts work.
- [ ] Legal pages are live. The review brief is sent. Bulk verify and the exclusion banner are enabled only after the review outcome is recorded.
- [ ] The change feed, watch-list query and per-provider history work. The mass-change guard is tested.
- [ ] Bulk verify (5,000 rows) and CSV export work within their bucket, and nothing uploaded is stored or logged.
- [ ] DMEPOS, pending and revalidation data show on profiles, and absence never reads as a negative.
- [ ] Fee-schedule amounts match CMS to the cent, with no AMA descriptors.
- [ ] Area context shows population, computed supply and labeled metro wages.
- [ ] 340B and VA facilities are in facility search.
- [ ] Landing pages and the sitemap are live, with the threshold applied and Search Console measured.
- [ ] Languages come from payer directories, with attribution.
- [ ] W11 and W12 each have a recorded go / no-go. W13 is recorded as built or deferred.
- [ ] `SCHEMA.md`, the affected `AGENTS.md` files, `openapi.json`, `api-schema.d.ts` and `ApiClient` are updated with the changes.
- [ ] Deviations recorded with "do not fix back":
  - cursor paging on the change feed
  - no events on the first full load
  - the mass-change guard
  - the `bulk` rate-limit bucket
  - feature flags for verify-batch and the exclusion banner
  - display suppression keeping search matches
  - supply computed from NPPES instead of AHRF
  - the hand-maintained taxonomy → SOC map
  - landing-page threshold and `noindex`
  - ACO and trial links only on a published NPI/CCN or the R2 matcher
