# Plan: insurance network participation (payer provider directories)

A separate project, companion to `PLAN.md` and the two enrichment plans. Read order: `C:\code\standards.md`, `C:\code\jacksontherapy\src\AGENTS.md`, `PLAN.md`, `PLAN-provider-enrichment.md`, `PLAN-provider-enrichment-2.md`, then this file. If this plan and the standard disagree, **stop and ask**.

**Prerequisite:** `PLAN-provider-enrichment.md` E1 (generalised importer) and E6 (ZIP geolocation) are done. X1 (secondary practice locations) is recommended first, because directory listings are per location.

---

## 1. What it is and the value it adds

### The question it answers
"Is this provider in my insurance network?" is the question patients ask most when choosing a provider, and nothing in NPPES or the CMS files answers it. Today people call the office or trust each insurer's own directory, one insurer at a time.

### Where the data comes from
Under the 2020 CMS Interoperability and Patient Access rule (CMS-9115-F), **Medicare Advantage organisations, Medicaid and CHIP fee-for-service programs and Medicaid/CHIP managed care plans** must publish their provider directory through a public FHIR API that **requires no authentication or registration**. Most follow the HL7 **Da Vinci PDex Plan-Net** implementation guide (FHIR R4). Qualified Health Plan issuers on the federal Marketplace are not required to offer the API; instead they publish provider data as **machine-readable JSON files**. Both are public by regulation.

### Value
- **Patients:** search "in-network for my plan near my ZIP", and see a provider's networks on the profile page.
- **Locumfy:** know which networks a clinician or facility is already credentialed into, a large part of placement value for locum work.
- **The site:** a cross-insurer view no single insurer offers, built on the same open, no-login model. This is a strong differentiator for npidata.cc and a natural marketing headline.
- **Data quality signal:** cross-checking directories against NPPES (deactivated NPIs, wrong addresses) is itself useful and publishable in aggregate.

### Honest limits (shown on the site)
- Insurer directories are known to contain stale and wrong entries. The site says "**listed in {payer}'s directory as of {date}**", never "accepts" or "in network".
- Coverage is partial: only payers whose endpoints are found and work, and commercial employer plans aren't covered by this rule (see `PLAN-price-transparency.md` for that market).
- "Accepting new patients" is shown only when the payer publishes it, with the same as-of wording.

---

## 2. What it involves

| Area | Work |
|---|---|
| Discovery | There is no single official list of endpoints. Build and maintain a curated registry of payers and their FHIR base URLs (and QHP JSON index URLs). |
| Crawling | A FHIR client that pages through large result sets (hundreds of thousands to millions of `PractitionerRole` records for big payers), politely, resumably, with retries. |
| Variation | Endpoints vary in IG version, search parameters supported, paging behaviour, extension use and data quality. Each payer needs a small adapter profile. |
| Normalisation | Map Plan-Net resources to a small relational model keyed by NPI. |
| Storage | Raw NDJSON snapshots on disk for reproducibility; normalised rows in Postgres (likely tens of millions of participation rows at full scale). |
| Operations | Scheduled re-crawls, per-payer health and change tracking, endpoint breakage alerts in the run log. |

Effort estimate: medium-large. The framework and the first payer are the hard part; each further payer is mostly configuration plus a fix or two.

---

## 3. Decisions to confirm

| # | Decision | Recommendation |
|---|---|---|
| P-D1 | Payers to start with | The 5 largest Medicare Advantage organisations by enrollment plus 2 state Medicaid programs whose endpoints work. Pick in step P0 from the survey. |
| P-D2 | QHP Marketplace JSON | Phase P4, after FHIR works. |
| P-D3 | "Accepting new patients" | Show only when published, with as-of date. No filter until P5 shows it's populated for most listings. |
| P-D4 | Raw snapshots | Keep the last 2 crawls per payer as gzipped NDJSON under `D:\npi\sources\PayerDirectory\<payer>\<date>\`. |
| P-D5 | Listings with no NPI | Count as Unmatched; never matched by name (E-D3). |
| P-D6 | Kinds | `PayerDirectoryFhir` 35, `QhpProviderJson` 36 (after X-plan kinds; confirm free). One `ImportRun` per payer per crawl, with `SourceKey` = payer slug. |
| P-D7 | Crawl rate | Default 2 requests/second per payer, configurable per payer; never parallel against one payer. |

---

## 4. Data model

All `AuditableEntityBase`, in the DataStorage project, listed in `SCHEMA.md`.

| Table | Key fields | Notes |
|---|---|---|
| `Payer` | `Slug` 50 (unique), `Name` 200, `PayerType` (`PayerTypeConstants`: Unknown 0, MedicareAdvantage 1, Medicaid 2, Chip 3, QhpMarketplace 4, Other 5), `States` (string 200, comma list), `DirectoryBaseUrl` 500, `IgVersion` 20?, `IsEnabled` bool, `LastCrawlStatus`, `LastSuccessfulCrawl` | The registry. Seeded from `docs/payer-endpoint-survey.md`. |
| `PayerNetwork` | `PayerId`, `ExternalId` 200, `Name` 200 | Plan-Net `Organization` with network type |
| `PayerPlan` | `PayerId`, `ExternalId` 200, `Name` 200, `PlanType` 50?, `CoverageAreaStates` 200? | Plan-Net `InsurancePlan` |
| `PayerPlanNetwork` | `PayerPlanId`, `PayerNetworkId` | Plan ↔ network |
| `ProviderNetworkListing` | `ProviderId` (FK, Cascade, `[Indexed]`), `PayerNetworkId` `[Indexed]`, `SpecialtyCode` 10?, `AddressLine1`, `City`, `State`, `Zip5` `[Indexed]`, `Phone`, `AcceptingNewPatients` bool?, `SourceResourceId` 200 | One row per NPI × network × location, de-duplicated. Named composite `NetworkByZip(PayerNetworkId, Zip5)`. |

Snapshot replace per payer: a successful crawl replaces that payer's networks, plans and listings in one transaction. A failed or partial crawl changes nothing.

---

## 5. Phases

### Phase P0: Survey and feasibility (no code in the product)
1. Write `docs/payer-endpoint-survey.md`: candidate payers, published developer pages, base URLs, `metadata` (CapabilityStatement) results, IG version, supported search parameters, paging, rate limits, terms of use, and whether a test query returns `PractitionerRole` with an NPI identifier.
2. For 2 payers, crawl a small sample by hand (a script under `tools/`) and record: records per resource, NPI fill rate, network extension use, page size limits, time per 1,000 records.
3. Estimate full-crawl time and row counts per payer. **Stop and report** before P1 if any of: NPI fill rate below 80%, terms forbid republication, or full crawl of the largest payer exceeds 48 hours.

### Phase P1: Framework and first payer
1. `Nullref.NpiData.Import/Sources/PayerDirectory/`:
   - `FhirDirectoryClient`: `HttpClient` with Polly retry/backoff, rate limiter, `Bundle.link[next]` paging, checkpoint file per resource type so a crash resumes.
   - `PlanNetMapper`: Plan-Net resources → stage rows. NPI from identifier system `http://hl7.org/fhir/sid/us-npi`; network from the Plan-Net network-reference extension; accepting-new-patients from the newpatients extension.
   - `PayerAdapterProfile` (JSON per payer in config): overrides for search parameters, page size, `_include` support, known quirks.
2. Command: `import --source PayerDirectoryFhir --payer <slug>` (crawl + stage + merge), plus `--from-snapshot <dir>` to re-import without re-crawling.
3. Header contract equivalent: the mapper rejects a resource profile it doesn't recognise and records a run error, so an endpoint change is visible.
4. SSN-pattern guard on all text fields (enrichment principle 4).

### Phase P2: Services, API, website
- `ProviderListQueryModel`: `PayerFilter` (List of slugs ≤10), `NetworkFilter` (List of IDs ≤20), `PlanFilter` (List ≤20, resolved to networks), all `EXISTS` on `ProviderNetworkListing`. Combined with ZIP/radius they use the listing's own location, so "in network **at this location**" is exact.
- `ProviderModel.NetworkListings` grouped by payer → network, with listed location, accepting-new-patients and as-of date. `null` when no crawled payer lists the NPI.
- Controllers: `GET api/v1/payer`, `GET api/v1/payer/{slug}`, `GET api/v1/payer/{slug}/plan?search=` (paged). All anonymous, `[HasPermissionSkipValidate]`.
- Website: "Insurance directories" profile section; plan picker (payer → plan type-ahead) in the filter panel; About page list of covered payers with last crawl date; banner text per §1 limits.

### Phase P3: Scale to the P-D1 set
Add payers one at a time, each with its survey row, adapter profile, a recorded crawl time and match rate. Run the EXPLAIN checks for plan + ZIP + specialty searches and add indexes until under ~300 ms.

### Phase P4: Marketplace (QHP) JSON
Locate issuer index files (provider and plan JSON), stream-parse them with the same mapper output shape, `QhpProviderJson` kind. Same tables.

### Phase P5: Quality reporting
- Per payer: listings, distinct NPIs, unmatched, listings for NPIs deactivated in NPPES, listings whose ZIP differs from every NPPES/PPEF location of that NPI.
- Publish these aggregates on the About page as "directory consistency" figures, per payer, with neutral wording. No per-provider accusation of error.

---

## 6. Tests
- Recorded FHIR responses (fixtures) for paging, `_include`, missing NPI, unknown extension, 429 and 5xx retries, resume from checkpoint.
- Mapper tests per adapter profile quirk.
- Merge: a failed crawl leaves the previous snapshot intact; a successful one replaces it.
- Service tests: payer/network/plan filters alone and combined with ZIP radius and specialty; `null` section when unlisted.
- RestApi binding + anonymous-access tests; website component tests for the section and plan picker; Playwright "find in-network cardiologists near ZIP".

## 7. Definition of done
- [ ] Survey committed; P-D1 payers crawled fully, with run time, listing counts and NPI match rate recorded.
- [ ] Re-crawl is idempotent and a broken endpoint never wipes good data.
- [ ] Plan + location + specialty searches meet the ~300 ms target or the reason is recorded.
- [ ] Every listing on the site carries payer, as-of date and the "listed in directory" wording.
- [ ] About page lists covered payers and consistency figures; marketing copy explains the source and its limits.
- [ ] Deviations recorded with "do not fix back": per-payer snapshot replace; raw snapshots kept on disk; no name matching; payer adapter profiles in config.
