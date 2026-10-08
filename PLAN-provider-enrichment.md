# Plan: provider enrichment (additional public sources)

Companion to `PLAN.md` and `PLAN-update-search-and-site.md`. Neither of those files changes. This plan adds public datasets that describe an individual provider beyond what NPPES carries: training, where they practice, Medicare status, exclusions, practice activity, shortage-area context and, later, state license status.

Read order for whoever implements this: `C:\code\standards.md`, `C:\code\jacksontherapy\src\AGENTS.md`, `PLAN.md`, then this file. Implement only after `PLAN.md` phases 1–2 are done (importer, services, API, website live against the full NPPES load). If this plan and the standard disagree, **stop and ask**.

---

## 0. Principles (apply to every phase)

1. **NPPES stays the spine.** Every new source hangs off `Provider` by NPI (or by license for state boards). No source creates providers. A record whose NPI isn't in `Provider` is counted as **Unmatched** in its `ImportRun` and skipped.
2. **One source, one table set.** Each source owns its tables and replaces them as a full snapshot on each import. A source never writes another source's tables. This keeps imports independent, re-runnable and easy to roll back.
3. **Profile first.** Each source gets a `profile` run before any schema is written, exactly like PLAN.md step 1. Max lengths, code values and row counts in this plan are **expected**, not verified. The profile wins.
4. **Whitelist columns, never pass through.** Each source has a header contract (`<Source>Columns.Expected`). Only mapped columns are read. Fields that identify a person beyond their professional identity are **never imported**: date of birth (LEIE), SSN/EIN, home addresses. The importer also rejects any free-text value matching an SSN pattern (`^\d{3}-?\d{2}-?\d{4}$`) and logs it as a row error. The CMS National Provider Directory leaked SSNs in April 2026 through exactly this kind of field misuse.
5. **Absent is not negative.** Most sources are Medicare-derived and cover roughly 2–3M clinicians, not all 7.3M individuals. The API returns `null` sections for "no data from this source", never `false`/empty. The website shows "No Medicare data" and never "Not enrolled" unless the source says so.
6. **Every section carries its own date.** Each profile section shows the source name, a link to the source, and the `as of` date of the import that produced it.
7. **Neutral presentation.** The site describes; it doesn't judge. Exclusions and industry payments follow the specific rules in their phases.

---

## 1. Decisions to confirm before phase E1

The plan is written assuming each recommendation is accepted.

| # | Decision | Recommendation |
|---|---|---|
| E-D1 | Order of sources | E2 Clinicians → E3 LEIE → E4 Medicare enrollment → E5 Practice activity → E6 Geography/HPSA → E7 Open Payments → E8 State boards. The first two change the profile page the most. |
| E-D2 | Search flags: denormalized columns on `Provider` vs `EXISTS` on child tables | **`EXISTS` first.** Add a derived column on `Provider` only where step E9's `EXPLAIN (ANALYZE)` shows a filter is too slow, and record it as a documented derived cache (standard's exception) written in the same transaction as the child table. |
| E-D3 | LEIE matching | **Exact NPI only.** LEIE rows without an NPI, or whose NPI isn't in `Provider`, are not linked to anyone. Name matching is never published against a named person. |
| E-D4 | Utilization history | Keep **the latest data year only** in `ProviderPracticeSummary`/`ProviderTopService`. History is out of scope. |
| E-D5 | Open Payments (E7) | Include as **per-year totals by category only**, on a collapsed section with a neutral explainer. Say no to skip E7 entirely. |
| E-D6 | Distance search (E6) | **Decided: ZIP → lat/lng comes from `Nullref.Geolocation.ApiGateway.ApiClient` (2026.914.1757)**, not from Census files or any other geocoder. Results are cached in `ZipGeo`; search reads that table and calls the client only for a ZIP not yet cached. **No PostGIS**: bounding-box prefilter on btree indexes, then haversine in SQL. Ask if PostGIS is acceptable instead. |
| E-D7 | State boards (E8) | Texas and California only to start. Each further state is its own small step. |
| E-D8 | Money columns | Utilization and Open Payments amounts stored as whole US dollars in `long`. Confirm against the standard's money rule. |
| E-D9 | CMS National Provider Directory | **Out of scope for now.** Revisit once CMS's data quality has settled; it would be a cross-check source, not a primary one. |
| E-D10 | Jobs (USAJOBS) | Out of scope. It isn't provider data. If wanted, it becomes a separate `Job` feature with its own plan. |

---

## 2. Sources

| Phase | Source | Publisher / where | Key | Expected size | Refresh | Kind (`ImportFileKindConstants`) |
|---|---|---|---|---|---|---|
| E2 | Doctors and Clinicians national file (`DAC_NationalDownloadableFile.csv`) | CMS Provider Data Catalog | NPI (+ PAC ID, enrollment ID) | ~2.8M clinicians, more rows (one per clinician × group × address) | ~monthly | `CmsClinicians` 4 |
| E2 | Facility affiliations (`Facility_Affiliation.csv`) | CMS Provider Data Catalog | NPI → CCN | ~2.3M | ~monthly | `CmsFacilityAffiliation` 5 |
| E2 | Hospital General Information (+ Provider of Services file for non-hospital CCNs) | CMS Provider Data Catalog / data.cms.gov | CCN | tens of thousands | quarterly | `CmsFacility` 6 |
| E3 | LEIE full database (`UPDATED.csv`) | HHS-OIG | NPI (when present) | ~80k | monthly | `OigLeie` 7 |
| E4 | Medicare FFS Public Provider Enrollment | data.cms.gov | NPI | ~3.0M | quarterly | `CmsPublicEnrollment` 8 |
| E4 | Order and Referring | data.cms.gov | NPI | ~2.0M | frequent (weekly-ish) | `CmsOrderReferring` 9 |
| E4 | Opt-Out Affidavits | data.cms.gov | NPI | ~58k | monthly | `CmsOptOut` 10 |
| E4 | Revoked Medicare Providers | data.cms.gov | NPI | ~8k | as published | `CmsRevoked` 11 |
| E5 | Medicare Physician & Other Practitioners: by Provider | data.cms.gov | NPI | ~1.3M | yearly, ~2-year lag | `CmsUtilizationByProvider` 12 |
| E5 | Medicare Physician & Other Practitioners: by Provider and Service | data.cms.gov | NPI + HCPCS | ~9.8M | yearly | `CmsUtilizationByService` 13 |
| E5 | Medicare Part D Prescribers: by Provider | data.cms.gov | NPI | ~1.1M | yearly | `CmsPartDByProvider` 14 |
| E6 | ZIP → lat/lng via `Nullref.Geolocation.ApiGateway.ApiClient` (2026.914.1757) | Nullref Geolocation API gateway | ZIP5 | ~40k distinct practice ZIPs | after each NPPES import (new ZIPs only) | `NullrefGeolocation` 15 |
| E6 | Census ZCTA-to-county relationship file (**only if** the geolocation client returns no county, see E6.0) | US Census Bureau | ZCTA5 | ~47k pairs | per census | `CensusZctaCounty` 20 |
| E6 | HPSA designations (primary care, mental health, dental) | HRSA data.hrsa.gov | HPSA ID, county FIPS | ~tens of thousands | daily | `HrsaHpsa` 16 |
| E7 | Open Payments general / research / ownership (latest program year) | CMS Open Payments | Covered recipient NPI | ~17M rows/year, aggregated to ~1M | yearly + January refresh | `CmsOpenPayments` 17 |
| E8 | Texas Medical Board license file | data.texas.gov | License state + number | ~500k | daily | `StateBoardTx` 18 |
| E8 | California DCA bulk license data (Medical Board, Osteopathic, BRN, Pharmacy…) | CA DCA | License state + number | ~millions across boards | monthly | `StateBoardCa` 19 |

`ImportFileKindConstants` is append-only; values above follow the existing `NppesFull 1, NppesWeekly 2, NuccTaxonomy 3`.

---

## 3. Phase E1: generalize the importer

The NPPES importer was built for one file. E1 turns its proven parts into a small framework so each new source is a mapping plus tests, not a new pipeline.

### Step E1.1: Source abstraction (`Nullref.NpiData.Import`)
1. Introduce `IImportSource` with:
   - `Kind` (`ImportFileKindConstants`)
   - `Columns` (header contract, aliases, required/ignored)
   - `MapRow(CsvRow) → TStageRow?` (normalize, validate, SSN guard)
   - `StageTables` and `MergeSql` (embedded SQL resource)
2. NPPES becomes the first implementation, unchanged in behavior. **Its existing tests must pass untouched.**
3. Shared pieces: header-contract check, streaming CsvHelper reader (configurable delimiter: `,` or `|`), binary `COPY` into `stage.<source>_*`, chunked transactions, `ImportRun` lifecycle, error capping, `--limit`, `--dry-run`, `profile`.
4. Command line: `import --source <kind> --file <path>` and `profile --source <kind> --file <path>`. The existing `import --file` keeps meaning NPPES.

### Step E1.2: Snapshot-replace merge for enrichment sources
For every source except NPPES: stage the whole file, then in **one transaction** delete the source's rows and insert from stage joined to `provider.id` (or `facility.id` / license). Rows with no matching provider go to the Unmatched count. Tables of ~10M rows are replaced in one transaction; if E9 timing shows this locks the site too long, switch that source to the NPPES hash-merge pattern and record why.

### Step E1.3: `ImportRun` additions
Migration `AddImportRunSourceFields`:
- `Unmatched` (int, required)
- `SourceAsOfDate` (`DateTime?`): the date the publisher states for the file (e.g. LEIE month, utilization data year end)
- `SourceDataYear` (`int?`): for yearly datasets
- `SourceUrl` (string 500): where the file came from

`IImportRunService` gains `[QueryMethod("LatestBySource")] Get(ImportFileKindConstants)` and `[QueryMethod("Sources")]` returning the latest succeeded run per kind. The website uses this for per-section dates and the About page sources table.

**Done when:** NPPES imports exactly as before through the new abstraction, all existing tests green, and `profile --source` works for a source with a stub mapping.

---

## 4. Phase E2: training, groups and affiliations (Doctors and Clinicians)

### Step E2.0: Profile
Profile `DAC_NationalDownloadableFile.csv` and `Facility_Affiliation.csv` (full scan, committed as `docs/profile-cms-clinicians.md`). Confirm the header, rows per NPI, fill rates for medical school / graduation year / telehealth / assignment, and distinct values of every code column. Adjust §E2.1 to the results.

### Step E2.1: Tables

**`ProviderClinicianProfile`**: 1:1 with `Provider` (`AuditableEntityBase`), one row per NPI (fields collapsed from the per-row file)

| Property | Type | Source (expected) | Notes |
|---|---|---|---|
| `ProviderId` | Guid | | FK, Cascade, `[Indexed(isUnique:true)]` |
| `PacId` | string 10 | `Ind_PAC_ID` | Medicare PECOS associate ID |
| `MedicalSchool` | string? 100 | `Med_sch` | As written; `OTHER` → null |
| `GraduationYear` | int? | `Grd_yr` | `[Indexed]`. Basis of the "years in practice" filter |
| `PrimarySpecialty` | string? 100 | `pri_spec` | CMS specialty text (different vocabulary from NUCC) |
| `SecondarySpecialties` | string? 400 | `sec_spec_1..4` / `sec_spec_all` | Joined with `; `. Display only |
| `OffersTelehealth` | bool? | `Telehlth` | |
| `AcceptsMedicareAssignment` | enum `MedicareAssignmentConstants` | `ind_assgn` | Unknown 0, Yes 1, Maybe/varies 2 |

**`ProviderGroupAffiliation`**: one row per clinician × group (`AuditableEntityBase`)

| Property | Type | Notes |
|---|---|---|
| `ProviderId` | Guid | FK, Cascade, `[Indexed]` |
| `GroupPacId` | string? 10 | `[Indexed]` (enables "others in this group") |
| `GroupName` | string? 200 | Facility/group legal name |
| `GroupMemberCount` | int? | |
| `AddressLine1` / `Line2`, `City`, `State`, `PostalCode`, `Phone` | as `Provider` practice fields | The address CMS lists for this group |
| `AcceptsMedicareAssignment` | enum | Group-level `grp_assgn` |

**`ProviderFacilityAffiliation`**: from `Facility_Affiliation.csv`

| Property | Type | Notes |
|---|---|---|
| `ProviderId` | Guid | FK, Cascade, `[Indexed]` |
| `FacilityType` | enum `FacilityTypeConstants` | Hospital, InpatientRehab, LongTermCare, Hospice, HomeHealth, Dialysis, SkilledNursing, Other (confirm list in profile) |
| `FacilityCcn` | string 6 | `[Indexed]`. Named composite `FacilityLink(FacilityCcn, FacilityType)` |
| `ParentCcn` | string? 6 | |

**`Facility`**: lookup (from Hospital General Information + Provider of Services), no FK from affiliations (same reasoning as NUCC `Taxonomy`: a CCN can be missing from a given lookup version)

| Property | Type | Notes |
|---|---|---|
| `Ccn` | string 6 | `[Indexed(isUnique:true)]` |
| `Name` | string 200 | Trigram index (Scripts/Always) |
| `FacilityType` | enum | |
| `HospitalType` | string? 100 | e.g. Acute Care, Critical Access |
| `Ownership` | string? 100 | |
| `AddressLine1`, `City`, `State`, `PostalCode`, `Phone` | | |
| `OverallStarRating` | int? | Hospitals only, when published |

### Step E2.2: Importers
Three sources (`CmsClinicians`, `CmsFacilityAffiliation`, `CmsFacility`), all snapshot-replace. The clinicians mapper collapses multiple rows per NPI: profile fields from the first non-empty value (log conflicts as counts in the profile, not as errors), group rows de-duplicated on `(NPI, GroupPacId, address)`.

### Step E2.3: Services and API
- `ProviderModel` gains `TrainingModel? Training` (school, graduation year, years since graduation computed from `IDateService`), `List<GroupAffiliationModel> Groups`, `List<FacilityAffiliationModel> Facilities` (joined to `Facility` for name/type/city), `bool? OffersTelehealth`, `AcceptsMedicareAssignment`.
- `ProviderListQueryModel` gains (all `EXISTS` on child tables):

| Filter | Property | Matches |
|---|---|---|
| Graduated between | `GraduationYearFrom` / `To` | inclusive |
| Medical school | `MedicalSchool` | contains, case-insensitive |
| Affiliated facility | `FacilityCcnFilter` (List ≤100) | any affiliation |
| Group | `GroupPacId` | exact |
| Telehealth | `OffersTelehealth` (bool?) | |
| Accepts Medicare assignment | `AcceptsMedicareAssignment` (bool?) | Yes only |

- New feature slice `Features/Facility`: `Get(FacilityListQueryModel)` (paged, name contains, state, type) and `[QueryMethod("Find")] Get(string ccn)`.
- New controller `FacilityController`: `GET api/v1/facility`, `GET api/v1/facility/{ccn:regex(^[[0-9A-Z]]{{6}}$)}`. Providers at a facility come from the existing `GET api/v1/provider?facilityCcnFilter=…`.

### Step E2.4: Website
- Provider page: **Training & experience** section (school, graduation year, "about N years since graduation") and **Where they practice** section (groups with addresses and phones, facility affiliations linking to `/facility/:ccn`, telehealth badge, Medicare assignment).
- New `/facility/:ccn` page: facility details plus an embedded provider search filtered to that CCN (reuses `SearchPage` results component and `Pager`).
- Search filter panel: graduation-year range, medical school, facility (type-ahead over `GET facility`), telehealth, accepts assignment.

**Done when:** a sampled individual shows school, year, groups and hospitals that match Care Compare for the same NPI, and the new filters combine with every existing one.

---

## 5. Phase E3: OIG exclusions (LEIE)

### Step E3.0: Profile
Confirm the record layout (`LASTNAME, FIRSTNAME, MIDNAME, BUSNAME, GENERAL, SPECIALTY, UPIN, NPI, DOB, ADDRESS, CITY, STATE, ZIP, EXCLTYPE, EXCLDATE, REINDATE, WAIVERDATE, WVRSTATE` expected), the share of rows with a real NPI (`0000000000` = none), and the exclusion-type codes.

### Step E3.1: Table `ProviderExclusion`

| Property | Type | Source | Notes |
|---|---|---|---|
| `ProviderId` | Guid | | FK, Cascade, `[Indexed]` |
| `ExclusionTypeCode` | string 10 | `EXCLTYPE` | e.g. `1128a1`. Display text from a static map in Domain.Types (`ExclusionTypeDisplay`), not a DB lookup |
| `ExclusionDate` | DateTime | `EXCLDATE` | |
| `ReinstatementDate` | DateTime? | `REINDATE` | The full file lists exclusions in effect, so normally null |
| `WaiverDate` / `WaiverState` | DateTime? / string? 2 | | |
| `ListedGeneral` / `ListedSpecialty` | string? 50 | `GENERAL` / `SPECIALTY` | As OIG lists them |

**Never imported:** `DOB`, `ADDRESS`, `UPIN`. Linking is **exact NPI only** (E-D3). Rows without an NPI are counted as Unmatched.

### Step E3.2: API and website
- `ProviderModel.Exclusions` (list, normally empty) and `ProviderListModel.IsExcluded`.
- `ProviderVerifyResultModel` gains `IsExcluded` (Locumfy sign-up and credentialing).
- Filter `ExclusionStatus` (`ExclusionFilterConstants`: Unknown 0, Any 1 (default, no filter), ExcludedOnly 2, NotExcluded 3).
- Provider page: a clear banner at the top ("Listed on the HHS-OIG exclusion list since 12 Mar 2024, type 1128(b)(4)") with the as-of month and a link to OIG's own search for verification. Wording is factual only. List and card views show the `StatusBadge` variant "Excluded".

**Done when:** every NPI-bearing LEIE row that exists in NPPES shows the banner, a reinstated test fixture doesn't, and the About page explains the source and matching rule.

---

## 6. Phase E4: Medicare enrollment status

### Step E4.0: Profile
Profile all four files. Confirm keys, the order/refer flag columns (`PARTB, DME, HHA, PMD, HOSPICE` expected), opt-out date formats and the revoked-file fields (reason codes, re-enrollment bar dates).

### Step E4.1: Tables (one per source, per principle 2)

| Table | Key fields |
|---|---|
| `ProviderMedicareEnrollment` | `ProviderId`, `EnrollmentId` 15, `ProviderTypeCode` / `ProviderTypeDescription`, `EnrollmentState` 2. One row per enrollment |
| `ProviderOrderReferring` | 1:1. `CanOrderPartB`, `CanOrderDme`, `CanOrderHomeHealth`, `CanOrderPowerMobility`, `CanOrderHospice` (bool) |
| `ProviderOptOut` | `OptOutEffectiveDate`, `OptOutEndDate`, `Specialty` 100. **Address columns not imported** |
| `ProviderRevocation` | `RevocationDate`, `ReasonCode` / `ReasonDescription`, `ReenrollmentBarEndDate?` (confirm in profile) |

### Step E4.2: Services, API, website
- Computed `MedicareStatusModel` on `ProviderModel`: `Enrolled` (any enrollment row), `EnrollmentStates`, `CanOrderAndRefer` (+ categories), `OptedOut` (current period, computed from dates and `IDateService`), `OptOutUntil`, `Revoked` (+ date and reason). **`null` when no source has the NPI** (principle 5).
- Filters: `MedicareEnrolled` (bool?), `MedicareOptedOut` (bool?), `CanOrderAndRefer` (bool?).
- Provider page: **Medicare** section with plain-language lines ("Enrolled in Medicare in GA and FL", "Can order and refer Medicare services", "Opted out of Medicare until 31 Jan 2028: sees patients privately"). Revocation shown factually with date and reason, like exclusions.

**Done when:** sampled NPIs match the CMS lookup tools, and an NPI absent from all four files shows "No Medicare enrollment data", not "Not enrolled".

---

## 7. Phase E5: practice activity (utilization and prescribing)

### Step E5.0: Profile
Profile the latest data year of all three files. Record the data year, column names (`Rndrng_NPI`, `Tot_Benes`, `Tot_Srvcs`, `Tot_Mdcr_Pymt_Amt`, `HCPCS_Cd`, `HCPCS_Desc`, `Prscrbr_NPI`, `Tot_Clms` … expected) and CMS's small-cell suppression (counts under 11 are suppressed).

### Step E5.1: Tables (latest data year only, E-D4)

**`ProviderPracticeSummary`**: 1:1

| Property | Type | Notes |
|---|---|---|
| `ProviderId` | Guid | FK, Cascade, unique |
| `DataYear` | int | |
| `MedicareBeneficiaries` | int? | Suppressed → null |
| `MedicareServices` | long? | |
| `MedicarePaymentDollars` | long? | E-D8 |
| `PartDClaims` | int? | From Part D file; null if the NPI isn't a prescriber |
| `PartDBeneficiaries` | int? | |
| `PartDBrandSharePercent` | int? | Optional, confirm in profile |

**`ProviderTopService`**: top 10 by services per provider, computed in the importer from the by-service file

| Property | Type |
|---|---|
| `ProviderId` | Guid (FK, Cascade, `[Indexed]`) |
| `DataYear`, `Rank` (1–10) | int |
| `HcpcsCode` | string 5 (`[Indexed]`) |
| `Description` | string 300 |
| `Services`, `Beneficiaries` | long?, int? |

The importer reduces 9.8M service rows to ≤10 per NPI before staging, so the stage table stays small.

**Not published in the first release:** opioid prescribing rates and per-drug cost. They are public but easy to misread on a person's page. Revisit later as a separate decision.

### Step E5.2: API and website
- `ProviderModel.PracticeActivity` (summary + top services), `null` when absent.
- Filters: `PerformsHcpcsFilter` (List ≤20, `EXISTS` on `ProviderTopService`; "providers who frequently perform 27447"), `PrescribesInPartD` (bool?).
- Provider page: **Practice activity (Medicare, {DataYear})** with a short caveat line: Medicare fee-for-service only, small counts suppressed by CMS, not a measure of quality.

**Done when:** a sampled orthopedic surgeon shows the expected procedures, suppressed values render as "fewer than 11", and the section is absent for non-Medicare providers.

---

## 8. Phase E6: geography and shortage areas

### Step E6.0: Geolocation client
All ZIP → lat/lng lookups go through **`Nullref.Geolocation.ApiGateway.ApiClient`**, version **2026.914.1757**, from the `nullref-local` feed (`C:\code\nullref-nuget`). No other geocoder, gazetteer file or hard-coded coordinates.
1. Add the pin to `Directory.Packages.props` (exact version, upgraded on purpose later, like D6 in PLAN.md).
2. Before writing code, open the package and record in `Import/AGENTS.md`: the client interface and methods, its DI registration helper (if any), its settings, whether it supports batch lookups, and **whether it returns county FIPS**. The rest of E6 adapts to what it actually exposes.
3. Config section `Geolocation` (base URL and whatever else the client requires) in `appsettings.json`, values in `appsettings.development.json` / environment, never committed secrets.
4. Wrap it behind `IZipGeolocationService` in Infrastructure (`Resolve(IReadOnlyCollection<string> zip5s) → IReadOnlyList<ZipLocation>`), so only one class knows the client. Tests mock this seam.

### Step E6.1: ZIP geography cache
**`ZipGeo`** lookup: `Zip5` 5 (unique), `Latitude` / `Longitude` (double), `CountyFips` 5?, `CountyName`?, `StateCode` 2?, `ResolvedTimestamp`, `IsResolved` (bool; false = the API had no answer, so it isn't retried every run). Joined on `Provider.PracticePostalCode5`; no FK.

Filled by the importer command `import --source NullrefGeolocation`, which runs after each NPPES import:
1. Select distinct `practice_postal_code5` values (and `mailing` ones only if E6.2 later needs them) not already in `ZipGeo`, plus unresolved ZIPs older than 90 days.
2. Resolve them through `IZipGeolocationService` in batches (batch size and rate per the client's limits), with retries and backoff. A failed batch is logged as `ImportRunError` rows and the run continues.
3. Upsert into `ZipGeo` through EF (tens of thousands of rows, so no `COPY` needed). Counts land on the `ImportRun` (Inserted = new ZIPs, Rejected = unresolved).
4. Full refresh (`--refresh-all`) re-resolves every ZIP, for when the gateway's data changes.

If the client doesn't return a county (E6.0 step 2), `CountyFips`/`CountyName` come from the Census ZCTA-to-county relationship file (`CensusZctaCounty`), used **for county only**, never for coordinates.

### Step E6.2: Distance search (E-D6)
- Filter `NearPostalCode` + `RadiusMiles` (≤100). The service resolves the center from `ZipGeo`. A ZIP not in the cache is resolved once through `IZipGeolocationService` and stored, so the search path calls the gateway at most once per new ZIP. If the gateway is unreachable, the API returns **503** with a clear message (not an empty result); an unknown ZIP returns **422** on `NearPostalCode`.
- Then: compute a lat/lng bounding box, prefilter on btree indexes on `ZipGeo(Latitude)`/`(Longitude)` joined through `PracticePostalCode5`, then apply haversine.
- New sortable `DistanceMiles` on `ProviderListModel`, populated only when a distance filter is set, and the default sort in that case.
- `NearPostalCode` without `RadiusMiles` defaults to 25.
- Providers whose practice ZIP is unresolved are simply not in distance results; the coverage share (resolved providers / providers with a US ZIP) is recorded on the About page.

### Step E6.3: HPSA
**`ShortageArea`**: `HpsaId` 20 (unique), `Discipline` (`HpsaDisciplineConstants`: PrimaryCare 1, MentalHealth 2, Dental 3), `DesignationType` (Geographic, Population, Facility), `Status`, `Score` int?, `IsRural` bool?, `CountyFips` 5 (`[Indexed]`), `Name`.

The provider link is **county-level and approximate**: practice ZIP → `ZipGeo.CountyFips` → designated geographic or population HPSAs in that county. Many HPSAs are tract-level, so the UI says "practices in a county with a primary care shortage designation", never "in a shortage area". Facility HPSAs are not linked (no reliable provider→facility key).

- `ProviderModel.ShortageAreas` (list of discipline + designation names), filter `InShortageCountyFilter` (List of `HpsaDisciplineConstants`).
- Useful to Locumfy for demand analysis; expose via the API only, no Locumfy changes in this plan.

**Done when:** every lat/lng in `ZipGeo` came from the Nullref Geolocation client, resolved coverage of practice ZIPs is recorded, a radius search around a sampled ZIP matches a manual haversine check, and HPSA labels match HRSA's own address lookup for a sample of counties where the whole county is designated.

---

## 9. Phase E7: industry payments (Open Payments): only if E-D5 is yes

### Step E7.1: Aggregate on import
Read the general, research and ownership files for the latest program year. Group by `Covered_Recipient_NPI` × category in the importer (streaming, constant memory via a sorted external pass or a stage table + `GROUP BY` in SQL). Never store individual payment rows.

**`ProviderIndustryPayment`**: `ProviderId`, `ProgramYear`, `Category` (`IndustryPaymentCategoryConstants`: General 1, Research 2, Ownership 3), `TotalDollars` (long), `PaymentCount` (int), `TopNatureOfPayment` string? 100 (largest by amount, e.g. "Consulting Fee"). Only the latest program year is kept.

### Step E7.2: Website
A **collapsed** "Industry payments ({year})" section at the bottom of the provider page, with totals by category, one neutral sentence on what Open Payments is (reporting is required by law and payments are not evidence of wrongdoing), and a link to the provider's page on openpaymentsdata.cms.gov. **No search filter and no sort on amounts.**

**Done when:** totals for sampled NPIs match the Open Payments search tool for the same year.

---

## 10. Phase E8: state license boards (TX, CA)

### Step E8.1: Table `StateLicense`
Keyed by license, **not** by NPI (boards don't collect NPIs).

| Property | Type | Notes |
|---|---|---|
| `StateCode` | string 2 | Named composite `StateLicenseKey(StateCode, LicenseNumberNormalized)`, unique per board + type |
| `LicenseNumber` | string 30 | As written |
| `LicenseNumberNormalized` | string 30 | Uppercase, no spaces, leading zeros stripped per a documented per-state rule |
| `Board` | string 100 | e.g. Medical Board of California |
| `LicenseType` | string 100 | Physician, PA, RN… |
| `Status` | string 50 | As the board reports it |
| `IsCurrent` | bool? | Board's own flag where published |
| `IssueDate` / `ExpirationDate` | DateTime? | |
| `HasPublicDiscipline` | bool? | Where the board publishes it |
| `DisciplineSummary` | string? 500 | Board's text only, never paraphrased |

The link to providers is a join from `ProviderTaxonomy.License(LicenseStateCode, LicenseNumber)` using the same normalization, done in the service. A license number NPPES lists that the board doesn't recognize shows as "not found in {state} board data as of {date}", not as invalid.

### Step E8.2: Website
Licenses in the provider page's taxonomy section gain board status, expiry and a discipline flag with the board's own link. Each further state is a new `StateBoardXx` kind plus a mapper; record each state's normalization rule in `Import/AGENTS.md`.

**Done when:** sampled TX and CA physicians show status and expiry matching the boards' own verification sites.

---

## 11. Phase E9: cross-cutting finish

1. **Provider page order:** header (name, credential, status badges incl. Excluded) → exclusion/revocation banner if any → Overview (NPPES) → Training & experience → Where they practice → Specialties & licenses (with board status) → Medicare → Practice activity → Area context (HPSA) → Industry payments (collapsed) → **Sources** footer listing every section's source, link and as-of date.
2. **About page:** a sources table from `GET api/v1/import-run/sources` (name, publisher, refresh cadence, as-of date, coverage note), and the matching rules (exact NPI for LEIE, county-level HPSA, license normalization).
3. **JSON-LD:** add `alumniOf` (medical school), `hospitalAffiliation`, `memberOf` (group), built from API data only.
4. **Performance:** `EXPLAIN (ANALYZE)` against the fully loaded database for each new filter alone and combined with name + state, plus a radius search. Target under ~300 ms as in PLAN.md step 11. Apply E-D2 only where needed and record each derived column in `SCHEMA.md` with "do not fix back".
5. **Contract:** regenerate `Website/openapi.json` and `api-schema.d.ts`. Update `ApiClient` (PLAN.md step 16) so Locumfy gets `IsExcluded` and the Medicare status.
6. **Scheduling:** a `refresh-all` importer command (or a documented monthly job in the deploy compose) that runs each source on its cadence. NPPES monthly + weekly, LEIE monthly, CMS enrollment and clinicians monthly, geolocation of new ZIPs after every NPPES import, HPSA weekly, utilization and Open Payments yearly.

---

## 12. Tests (per phase)

- **Import.Tests:** a checked-in sample per source (`Samples/<source>-sample.csv`, real header, ~20 synthetic rows) covering: unmatched NPI, duplicate rows per NPI (clinicians), suppressed values (utilization), `0000000000` NPI (LEIE), a value matching the SSN pattern (must be rejected), blank and malformed dates, pipe-delimited input (CA). Header-contract tests (missing / unknown / aliased column) and mapper tests per source.
- **Services.Core.Tests:** `MockData` gains enrichment for a subset of its ~25 providers, deliberately leaving some with **no** enrichment. One test per new filter and combination; `null` sections for providers absent from a source; opt-out current-period logic around the boundary dates; top-service ranking; distance calculation (with a mocked `IZipGeolocationService`, including cache hit, cache miss and gateway-down → 503); license normalization per state.
- **Import.Tests (geolocation):** the `NullrefGeolocation` source against a mocked `IZipGeolocationService`: only uncached ZIPs are requested, batching respects the size limit, unresolved ZIPs are stored as `IsResolved = false` and not retried before 90 days, a failed batch doesn't stop the run.
- **RestApi.Tests:** query-string binding for every new filter; `FacilityController` IT with the anonymous-access test; `ImportRun` sources endpoint.
- **Website:** `searchParams` round-trips for the new filters; component tests for each new profile section including the "no data" state; smoke render of provider pages with full enrichment, no enrichment, and an excluded provider; Playwright: search by facility, radius search, open an excluded provider.
- Relational paths (snapshot replace, `EXISTS` filters, haversine) checked by hand against PostgreSQL 16 and recorded under "Known gaps", as in PLAN.md.

---

## 13. Definition of done

- [ ] E1: NPPES runs through the generalized importer unchanged; `ImportRun` has Unmatched, as-of date, data year and source URL.
- [ ] Each implemented source: profile committed in `docs/`, full file imported, Unmatched count recorded, re-import is idempotent.
- [ ] No DOB, SSN, EIN or home address from any source is stored; the SSN-pattern guard has a test.
- [ ] Provider page shows each section with its source and as-of date; providers without a source's data show "no data", never a negative.
- [ ] All ZIP → lat/lng comes from `Nullref.Geolocation.ApiGateway.ApiClient` 2026.914.1757 through `IZipGeolocationService`, cached in `ZipGeo`; no other geocoding source in the codebase.
- [ ] Exclusions link on exact NPI only; HPSA labeled county-level; Open Payments collapsed and neutral (if built).
- [ ] Every new filter combines with every existing one; timings recorded in `RestApi/AGENTS.md`.
- [ ] `SCHEMA.md`, every affected `AGENTS.md`, `openapi.json` and `api-schema.d.ts` updated in the same commits as the changes.
- [ ] Deliberate deviations listed with "do not fix back": snapshot-replace merges, no FK to `Facility`/`ZipGeo`/`StateLicense`, county-level HPSA link, ZIP coordinates cached from the Nullref Geolocation gateway (search never calls it except for an uncached ZIP), top-10 service reduction, latest-year-only utilization, any E-D2 derived columns.
