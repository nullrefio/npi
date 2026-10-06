# Plan: provider enrichment, part 2 (more public sources)

Companion to `PLAN.md`, `PLAN-update-search-and-site.md`, `PLAN-update-deploy.md` and `PLAN-provider-enrichment.md`. None of those files changes, except where §1 below says this plan **widens** an existing phase (E2, E3, E4, E6, E8). Where this file and those disagree on a widened phase, this file wins for that phase only.

Read order: `C:\code\standards.md`, `C:\code\jacksontherapy\src\AGENTS.md`, `PLAN.md`, `PLAN-provider-enrichment.md`, then this file. If this plan and the standard disagree, **stop and ask**.

**Prerequisite:** `PLAN-provider-enrichment.md` phase E1 (generalised importer, `IImportSource`, snapshot-replace merge, `ImportRun` source fields) is done. Each phase below names any other E-phase it depends on.

The three larger projects found in the same research are separate plans: `PLAN-payer-networks.md`, `PLAN-price-transparency.md`, `PLAN-research-grants.md`.

---

## 0. Principles

All seven principles in `PLAN-provider-enrichment.md` §0 apply unchanged: NPPES is the spine, one source owns one table set, profile first, whitelist columns, absent is not negative, every section carries its date, neutral presentation. Additions:

1. **Addresses from licence and exclusion lists are never imported.** State board files, SAM and state Medicaid lists carry mailing addresses that are often home addresses. Only licence, status, date and action fields are read. The practice address shown on the site always comes from NPPES or CMS.
2. **State-by-state sources are a framework, not one-offs.** Each state is a mapper class plus a sample file plus tests, behind one shared import path. Coverage (which states are loaded, which have no list, which lists lack NPIs) is data, shown on the About page.
3. **Exact NPI or exact licence only.** No name matching anywhere in this plan (E-D3 stands).
4. **Source files live in `D:\npi\sources\<kind>\`** with the original file name, so any run can be reproduced. The importer records the path and SHA-256 of the file on the `ImportRun`.

---

## 1. Decisions to confirm

| # | Decision | Recommendation |
|---|---|---|
| X-D1 | Order | X1 NPPES side files → X2 full PPEF → X3 taxonomy crosswalk → X4 SAM + state Medicaid exclusions → X5 state boards FL, WA → X6 OTP + facility enrollment/owners → X7 HRSA MUA/P + health centre sites → X8 MIPS (optional). X1 and X4 change search and the profile page the most. |
| X-D2 | Secondary practice locations in search | Location filters (state, city, ZIP, radius) match the primary **or** any secondary NPPES practice location, controlled by `IncludeSecondaryLocations` (bool, **default true**). The list view still shows the primary address and a "+N locations" hint. |
| X-D3 | NPPES endpoints (Direct / FHIR addresses) | Show on the profile page under "Electronic contact"; filter only by type (`EndpointTypeFilter`). No search on the address text. |
| X-D4 | PPEF: one source or five | **One source** (`CmsPublicEnrollment`, kind 8 from E4) that reads all five files from one folder in one transaction, so enrollment IDs always agree across the tables. No new kinds. |
| X-D5 | State Medicaid lists | One kind (`StateMedicaidExclusion`) with `--state XX`, because there are 40+ lists. State **boards** keep one kind per state as E8 decided. Lists published only as PDF are out of scope; record them as "no machine-readable list". |
| X-D6 | Facility owners | Organisation owners: name, role, percentage, date. Individual owners: name and role as CMS publishes them, **never** their address. Say no to show organisation owners only. |
| X-D7 | MIPS scores (X8) | Build it, collapsed, with a neutral explainer, **no filter and no sort** (same treatment as Open Payments). Say no to skip X8. |
| X-D8 | Kind numbers | Append to `ImportFileKindConstants` after `CensusZctaCounty 20`: see §2. Confirm nothing else has claimed them when implementing. |

---

## 2. Sources

| Phase | Source | Publisher | Key | Kind |
|---|---|---|---|---|
| X1 | Practice Location Reference File (`pl_pfile_*.csv`) | CMS NPPES monthly bundle | NPI | `NppesPracticeLocation` 21 |
| X1 | Other Name Reference File (`othername_pfile_*.csv`) | CMS NPPES | NPI (type 2) | `NppesOtherName` 22 |
| X1 | Endpoint Reference File (`endpoint_pfile_*.csv`) | CMS NPPES | NPI | `NppesEndpoint` 23 |
| X2 | Public Provider Enrollment Files: ENROLLMENT, REASSIGNMENT, PRACTICE_LOCATION, SECONDARY_SPECIALTY, ADDITIONAL_NPIS | data.cms.gov (PECOS) | Enrollment ID → NPI | `CmsPublicEnrollment` 8 (existing, widened) |
| X3 | Medicare Provider and Supplier Taxonomy Crosswalk | data.cms.gov | Medicare specialty code ↔ NUCC code | `CmsTaxonomyCrosswalk` 24 |
| X4 | SAM Exclusions Public Extract (daily) | GSA SAM.gov | NPI (column 28, when present) | `GsaSamExclusions` 25 |
| X4 | State Medicaid exclusion / termination lists | Each state Medicaid agency / OIG | NPI where published | `StateMedicaidExclusion` 26 (+ state) |
| X5 | Florida MQA licensee data download (pipe-delimited) | Florida DOH MQA | Licence (profession prefix + number) | `StateBoardFl` 27 |
| X5 | Washington Health Care Provider Credential Data | data.wa.gov (DOH) | Credential number (NPI if present) | `StateBoardWa` 28 |
| X6 | Opioid Treatment Program Providers | data.cms.gov | NPI | `CmsOtpProviders` 29 |
| X6 | Facility enrollment files (Hospital, FQHC, RHC, HHA, Hospice, SNF) | data.cms.gov (PECOS) | Enrollment ID, NPI, CCN | `CmsFacilityEnrollment` 30 (+ facility type) |
| X6 | Facility All Owners files (same set) | data.cms.gov | Enrollment ID, owner PAC ID | `CmsFacilityOwners` 31 (+ facility type) |
| X7 | Medically Underserved Areas / Populations | HRSA data.hrsa.gov | MUA/P ID, county FIPS / tract | `HrsaMuaP` 32 |
| X7 | Health Center Service Delivery and Look-Alike Sites | HRSA data.hrsa.gov | Site ID | `HrsaHealthCenterSites` 33 |
| X8 | Clinician Public Reporting: Overall MIPS Performance | CMS Provider Data Catalog | NPI (+ org PAC) | `CmsMipsClinician` 34 |

Sizes and layouts are **expected**; each phase starts with a profile run committed to `docs/profile-<kind>.md`.

---

## 3. Phase X1: NPPES side files

### Step X1.0: Profile
Profile all three files from the same monthly bundle as the main file. Record: rows, rows per NPI (max and distribution), fill rates, max lengths, endpoint type and use codes, other-name type codes. Confirm whether **weekly** bundles also carry these files and whether they hold full rows for changed NPIs only.

### Step X1.1: Tables

**`ProviderPracticeLocation`**: NPPES secondary practice locations (`AuditableEntityBase`)

| Property | Type | Notes |
|---|---|---|
| `ProviderId` | Guid | FK, Cascade, `[Indexed]` |
| `Ordinal` | int | Order in file per NPI |
| `AddressLine1` / `Line2` | string? 55 | |
| `City` | string? 40 | Named composite `SecondaryLocation(State, City)` |
| `State` | string? 40 | |
| `PostalCode` | string? 20 | raw |
| `PostalCode5` | string? 5 | Derived, `[Indexed]`, same rule as `Provider.PracticePostalCode5` |
| `CountryCode` | string? 2 | |
| `Phone` / `PhoneExtension` | string? 20 / 10 | digits |

Fax is not imported (same reason as PLAN.md §3.1).

**`ProviderOtherName`**: additional organisation names

| Property | Type | Notes |
|---|---|---|
| `ProviderId` | Guid | FK, Cascade, `[Indexed]` |
| `Name` | string 100 | Trigram index (Scripts/Always) |
| `NameType` | `ProviderOtherNameTypeConstants` | Existing enum (DoingBusinessAs 3, FormerLegalBusinessName 4, Other 5) |

**`ProviderEndpoint`**

| Property | Type | Notes |
|---|---|---|
| `ProviderId` | Guid | FK, Cascade, `[Indexed]` |
| `EndpointType` | string 20 | e.g. `DIRECT`, `FHIR`. `[Indexed]` |
| `EndpointTypeDescription` | string? 100 | |
| `Endpoint` | string 500 | The address or URL as published |
| `Description` | string? 500 | |
| `UseCode` / `UseDescription` | string? 30 / 100 | |
| `IsAffiliated` | bool? | |
| `AffiliationName` | string? 100 | Affiliated organisation's legal name. Its address columns are not imported. |

### Step X1.2: Import
- Monthly full bundle: snapshot replace per source (E1.2), joined to `provider.id` by NPI.
- Weekly bundle (if X1.0 confirms it carries these files): replace rows **only for NPIs present in the weekly file**.
- Run order after an NPPES import: main file → side files → geolocation (E6), which now also resolves `ProviderPracticeLocation.PostalCode5`.

### Step X1.3: Search and API
- `ProviderListQueryModel.IncludeSecondaryLocations` (bool, default true, X-D2). When true, state / city / ZIP / radius filters are `primary OR EXISTS(secondary)`. `AddressType = Mailing` ignores secondary locations.
- `OrganizationName` filter and free text also match `ProviderOtherName.Name` when `IncludeOtherNames` is true (existing flag, now covers organisations too).
- `EndpointTypeFilter` (List ≤10).
- `ProviderModel` gains `SecondaryLocations`, `OtherOrganizationNames`, `Endpoints`. `ProviderListModel` gains `SecondaryLocationCount`.
- Radius search: distance is to the **nearest** matching location; `ProviderListModel.MatchedLocation` says which.

### Step X1.4: Website
- Profile page: "Other practice locations" (each with phone and map link), "Also known as" for organisations, "Electronic contact" (Direct and FHIR endpoints, copy button).
- Filter panel: "Include other practice locations" toggle (on), endpoint type.
- PDF export includes other locations.

**Done when:** a sampled multi-site provider is found by a ZIP that is only on a secondary location, an organisation is found by its DBA name, and EXPLAIN timings for location search with secondary locations on stay within PLAN.md's ~300 ms target (or a derived column is added and recorded, E-D2).

---

## 4. Phase X2: the full Public Provider Enrollment Files (widens E4)

E4 reads only the ENROLLMENT file. X2 reads all five files of the same release.

### Step X2.0: Profile
Profile all five files. Confirm counts, enrollment-ID prefix meanings (`I` individual, `O` organisation), reassignment pairs per individual, secondary specialties per enrollment, and how many ADDITIONAL_NPIS rows point at NPIs in `Provider`.

### Step X2.1: Tables
Keep E4's `ProviderMedicareEnrollment` (it now also stores `PacId` 10 and `EnrollmentId` 15 `[Indexed(isUnique:true)]`). Add:

| Table | Fields | Notes |
|---|---|---|
| `MedicareReassignment` | `IndividualEnrollmentId` 15, `ReceivingEnrollmentId` 15 (both `[Indexed]`), `IndividualProviderId` Guid?, `ReceivingProviderId` Guid? | Resolved to providers in the importer through the enrollment file. Either side may be unresolved (counted, kept). |
| `MedicareEnrollmentLocation` | `EnrollmentId` 15 `[Indexed]`, `City` 30, `State` 2, `Zip5` 5 | City/state/ZIP only, as CMS publishes |
| `MedicareEnrollmentSpecialty` | `EnrollmentId` 15 `[Indexed]`, `ProviderTypeCode` 5 `[Indexed]`, `ProviderTypeDescription` 220, `IsPrimary` bool | Primary row copied from ENROLLMENT, secondary rows from SECONDARY_SPECIALTY |
| `MedicareAdditionalNpi` | `EnrollmentId` 15, `Npi` 10 `[Indexed]`, `ProviderId` Guid? | |

No FK between these tables (all keyed by enrollment ID strings, replaced together in one transaction). FK to `Provider` where resolved, Cascade.

### Step X2.2: Import
`import --source CmsPublicEnrollment --dir D:\npi\sources\CmsPublicEnrollment\<release>` stages all five files, then replaces all five tables in **one** transaction. A missing file fails the run before staging.

### Step X2.3: API and website
- `MedicareStatusModel` (E4) gains:
  - `BillsThrough`: organisations this clinician reassigns benefits to (name, NPI, link)
  - `MedicareSpecialties`: primary + secondary, with crosswalked NUCC names (X3)
  - `EnrollmentLocations`: city/state/ZIP per enrollment
- Organisation profile: **"Clinicians billing through this organisation"**, a provider search filtered with the new `ReassignsToNpi` filter (reuses search results and `Pager`).
- Filters: `ReassignsToNpi` (string), `MedicareSpecialtyFilter` (List of provider type codes, ≤20).

**Done when:** a sampled group's clinician list matches the Care Compare group page within reason (differences recorded), and the five tables always come from the same release (`ImportRun.SourceAsOfDate` shared).

---

## 5. Phase X3: Medicare specialty ↔ NUCC taxonomy crosswalk

### Step X3.1: Table `MedicareSpecialtyTaxonomy` (lookup)
`MedicareSpecialtyCode` 2, `ProviderSupplierTypeDescription` 220, `TaxonomyCode` 10 `[Indexed]`, `TaxonomyDescription` 300. Composite unique `(MedicareSpecialtyCode, TaxonomyCode)`. No FK (same reasoning as NUCC `Taxonomy`). Loaded through EF (small file).

### Step X3.2: Use
- `ITaxonomyService.Resolve(text)` also returns matching Medicare specialty codes, so a "cardiology" search matches NPPES taxonomies, DAC primary specialty (E2) and PPEF specialties (X2) consistently.
- E2's `PrimarySpecialty` text is mapped to a code on import where the description matches exactly; unmapped values are counted in the profile, not guessed.
- Profile page shows one harmonised specialty list with the source of each line.

**Done when:** every PPEF provider type code in use maps to at least one NUCC code or is listed as unmapped in `docs/profile-cms-taxonomy-crosswalk.md`.

---

## 6. Phase X4: more exclusions (widens E3)

### Step X4.0: Profile and survey
1. Profile the SAM extract: share of rows with an NPI, classification and exclusion-type values, agencies.
2. Write `docs/state-medicaid-survey.md`: for every state + DC, the list URL, format (CSV, XLSX, HTML table, PDF), whether it has an NPI column, refresh cadence and terms. Include states with **no list** and **email-only** lists explicitly. This file drives which mappers get built.

### Step X4.1: Tables

**`ProviderSamExclusion`**

| Property | Type | Source | Notes |
|---|---|---|---|
| `ProviderId` | Guid | | FK, Cascade, `[Indexed]` |
| `SamNumber` | string 20 | SAM Number | |
| `Classification` | string 50 | Classification | Individual, Firm… |
| `ExclusionProgram` / `ExclusionType` | string? 100 | | As listed |
| `ExcludingAgency` | string? 100 | | e.g. HHS, OPM |
| `ActiveDate` | DateTime? | | |
| `TerminationDate` | DateTime? | | Null or "Indefinite" → null + `IsIndefinite` bool |
| `CreatedInSamDate` | DateTime? | | |

**Never imported:** address columns, UEI/CAGE, cross-reference text.

**`ProviderStateMedicaidExclusion`**

| Property | Type | Notes |
|---|---|---|
| `ProviderId` | Guid | FK, Cascade, `[Indexed]` |
| `StateCode` | string 2 | `[Indexed]` |
| `ListName` | string 100 | As the state names it |
| `ActionText` | string? 200 | Exclusion / suspension / termination, **as listed**, never paraphrased |
| `EffectiveDate` | DateTime? | |
| `ReinstatementDate` | DateTime? | |

Snapshot replace is **per state**: a run for `--state NY` deletes and reinserts NY rows only.

### Step X4.2: Mappers
`Import/Sources/StateMedicaid/<XX>Mapper.cs`, one per state, each with its own header contract and sample. HTML-table lists are saved to `D:\npi\sources\StateMedicaidExclusion\<XX>\` as files first (download by hand or a documented script), then imported like any CSV. Lists without an NPI column are imported only to count rows (all Unmatched), which records coverage honestly.

### Step X4.3: API and website
- `ProviderModel.Exclusions` becomes an `ExclusionSummaryModel`: `Federal` (LEIE from E3, SAM), `State` (list per state), `IsExcluded` (any current entry), each item with source name, link and as-of date.
- The existing `ExclusionStatus` filter and `IsExcluded` flag (list model, `Verify` result) cover all sources.
- Banner wording stays factual: one line per listing, e.g. "Listed on the New York Medicaid exclusion list (as of Sep 2026)". Each line links to that list for verification.
- When an HHS exclusion appears in both LEIE and SAM, show both lines; do not merge them.
- About page: an exclusion coverage table generated from the survey and `ImportRun` data (state, list name, loaded?, has NPI?, rows, matched, as-of).

**Done when:** every loaded list shows its matched/unmatched counts, a fixture listed only in SAM and one listed only in a state list each raise `IsExcluded`, and the About coverage table matches the survey.

---

## 7. Phase X5: state boards for Florida and Washington (widens E8)

E8 built `StateLicense` and TX/CA. X5 adds two states chosen because they publish free bulk files covering **nurses, therapists and allied professions**, where federal data is thinnest.

### Step X5.0: Profile and checks
- **Florida:** download the MQA licensee files for each profession; record profession/rank codes, status values, date fields, and whether discipline is flagged. Mailing addresses in the file are **not** imported.
- **Washington:** check the current state of the dataset's privacy notice before importing. If it is still flagged, stop and ask. Record whether the file carries an NPI column.
- Record each state's licence-number normalisation rule in `Import/AGENTS.md` (FL licences are a profession prefix plus a number, e.g. `ME12345`; confirm how NPPES writes them).

### Step X5.1: Changes to `StateLicense`
- Add `Profession` string 100 (board's profession name) and `ProfessionCode` string 20.
- Add `Npi` string? 10 `[Indexed]`, filled only when the board publishes it (possibly WA). When present, it is a second, exact link path alongside the NPPES licence join.

### Step X5.2: Website and API
- Licences on the profile page show board status and expiry for FL and WA as they already do for TX/CA.
- `LicenseStatus` filter (`LicenseStatusFilterConstants`: Unknown 0, Any 1, Current 2, NotCurrent 3) applies only to licences in loaded states; the filter's help text lists them.
- About page lists loaded states, with board names and as-of dates.

### Step X5.3: Adding further states
Each new state is a `StateBoardXx` kind + mapper + sample + normalisation rule. Criteria to accept a state: free bulk download, licence number and status present, terms allow republication. Keep a running `docs/state-board-survey.md` with every state's status.

**Done when:** sampled FL and WA nurses, PTs and counsellors show status and expiry matching each board's own verification page.

---

## 8. Phase X6: OTP providers, facility enrollment and ownership (extends E2)

### Step X6.1: Tables

**`ProviderOtpEnrollment`**: `ProviderId` (FK, unique), `EffectiveDate`. Address/phone not imported (NPPES has them).

**`FacilityEnrollment`**: `EnrollmentId` 15 (unique), `FacilityType` (`FacilityTypeConstants` from E2, extend append-only for FQHC, RHC if missing), `Ccn` 6? `[Indexed]`, `Npi` 10 `[Indexed]`, `ProviderId` Guid?, `PacId` 10 `[Indexed]`, `OrganizationName` 70, `DoingBusinessAs` 70?, `OrganizationStructure` 100?, `EnrollmentState` 2. Joins `Facility` (E2) on CCN and `Provider` on NPI, which links the facility page and the organisation's NPI record for the first time.

**`FacilityOwner`**: `EnrollmentId` 15 `[Indexed]`, `OwnerPacId` 10 `[Indexed]`, `OwnerType` (`OwnerTypeConstants`: Unknown 0, Individual 1, Organization 2), `OwnerName` 150, `Role` 100 (as published, e.g. 5% or greater direct ownership, operational/managerial control), `OwnershipPercent` int?, `AssociationDate` DateTime?, plus the published yes/no flags (e.g. holding company, private equity) as nullable bools, confirmed in the profile. **Owner addresses are never imported** (X-D6).

Snapshot replace is per facility type, since each type is its own CMS file.

### Step X6.2: API and website
- Provider filter `IsOpioidTreatmentProgram` (bool?); profile badge "Medicare-enrolled Opioid Treatment Program since …".
- Facility page: "Enrollment and ownership" section (owners, roles, percentages, dates) and a link to the organisation's NPI profile.
- New query `GET api/v1/facility?ownerPacId=…`: facilities sharing an owner ("other facilities with this owner"). Owner pages are not created; this is a filter only.

**Done when:** a sampled hospital's owners match the CMS file, and an OTP fixture shows the badge.

---

## 9. Phase X7: HRSA area context (extends E6)

### Step X7.1: Tables
- **`UnderservedArea`**: `MuaId` 20 (unique), `DesignationType` (`MuaDesignationConstants`: Unknown 0, Mua 1, Mup 2, ExceptionalMup 3, GovernorsMup 4), `Status` 30, `Score` decimal(5,2)? (IMU), `IsRural` bool?, `CountyFips` 5 `[Indexed]`, `GeographyLevel` 30 (county / tract / minor civil division), `Name` 200.
- **`HealthCenterSite`**: `SiteId` 30 (unique), `Name` 200, `GranteeName` 200, `SiteType` 100, `AddressLine1`, `City`, `State`, `Zip5` `[Indexed]`, `Phone`, `Latitude`/`Longitude` (use the file's own coordinates if present; otherwise resolve through `IZipGeolocationService` as E6 requires). Sites whose address HRSA suppresses keep city/state only.

### Step X7.2: Use
- Same county-level, approximate linking as HPSA, with the same wording rule: "practises in a county with a medically underserved area designation".
- `ProviderModel.AreaContext` groups HPSA and MUA/P lines.
- Provider filter `InUnderservedCounty` (bool?).
- Profile page: "Health centre sites within 10 miles" (count + link), using ZipGeo distance. No person-level link to sites.

**Done when:** MUA/P labels match HRSA's own lookup for sampled counties where the whole county is designated.

---

## 10. Phase X8 (optional, X-D7): MIPS performance

### Step X8.1: Table `ProviderMipsScore`
`ProviderId` (FK, Cascade), `PerformanceYear` int, `FinalScore` decimal(5,2)?, `QualityScore` / `PromotingInteroperabilityScore` / `ImprovementActivitiesScore` / `CostScore` decimal(5,2)?, `ReportingSource` string 30 (individual, group, APM entity, as published). Latest performance year only.

### Step X8.2: Website
A collapsed "Medicare quality program (MIPS, {year})" section with one neutral sentence on what MIPS is, that many clinicians are exempt or report as a group, and that a score is not a full measure of quality. Link to the clinician's Care Compare page. **No filter, no sort.** Absent → "No MIPS data", never a zero.

**Done when:** sampled scores match Care Compare for the same year.

---

## 11. Cross-cutting

1. **Profile page order** (extends E9): header → exclusion banner (all sources) → Overview → Other locations → Training & experience → Where they practise → Specialties & licences → Medicare (incl. billing-through, specialties, OTP) → Practice activity → Area context (HPSA, MUA/P, health centres) → Electronic contact → MIPS (collapsed) → Industry payments (collapsed) → Sources.
2. **About page and marketing copy:** every new source gets a row in the sources table (name, publisher, what it adds, refresh cadence, as-of date, coverage note), generated from `GET api/v1/import-run/sources`. The exclusion and state-board coverage tables from X4 and X5 sit below it.
3. **Provider PDF:** add other locations, exclusion summary (all sources), board licence status, Medicare billing-through and OTP status, each with its as-of date. The footer keeps the "generated by nullref.io" line.
4. **Scheduling** (extends E9 step 6): NPPES side files with each NPPES load; PPEF quarterly (or as published); crosswalk on publication; SAM daily or weekly (choose by run time); state Medicaid lists monthly; FL and WA boards monthly; OTP weekly; facility enrollment and owners quarterly; HRSA weekly; MIPS yearly.
5. **Performance:** EXPLAIN (ANALYZE) for location search with secondary locations, `ReassignsToNpi`, exclusion status across three sources, and every new filter combined with name + state. Record in `RestApi/AGENTS.md`.
6. **Contract:** regenerate `openapi.json` / `api-schema.d.ts`; update `ApiClient` so Locumfy gets the full `ExclusionSummaryModel` in `Verify`.

---

## 12. Tests

- **Import.Tests:** a sample per source (real header, ~20 synthetic rows). Cover: an NPI with 0 / 1 / many secondary locations; a weekly side file replacing only its NPIs; a PPEF release with a reassignment whose receiver isn't in `Provider`; a missing PPEF file failing the run; a crosswalk code with several taxonomies; SAM "Indefinite" termination; a SAM row with no NPI; two state Medicaid mappers with different layouts; a state run replacing only its own rows; FL licence normalisation; a facility owner row with an address (address must not be stored); an SSN-pattern value in any free-text field (rejected).
- **Services.Core.Tests:** one test per new filter and combination; `IncludeSecondaryLocations` on/off; nearest-location distance; organisation DBA search; `ReassignsToNpi`; `IsExcluded` from each of the three sources alone; licence status only in loaded states; `null` sections when a source has no data.
- **RestApi.Tests:** query binding for each new filter; facility `ownerPacId`; anonymous-access test on every new endpoint.
- **Website:** `searchParams` round-trips for new filters; component tests for each new profile section and its "no data" state; smoke renders for a multi-location provider, an organisation with DBAs and owners, a provider excluded only by a state list; Playwright: find a provider by a secondary-location ZIP.
- Relational paths checked by hand against PostgreSQL 16 and recorded under "Known gaps".

---

## 13. Definition of done

- [ ] Each phase: profile committed, full file imported, Unmatched counts recorded, re-import idempotent.
- [ ] No address from SAM, state Medicaid lists, state boards or facility owners is stored; a test proves it for each.
- [ ] Location search covers secondary NPPES practice locations by default.
- [ ] All five PPEF files load from one release in one transaction.
- [ ] Specialty search works the same across NUCC, Care Compare and PPEF vocabularies.
- [ ] `IsExcluded` reflects LEIE, SAM and every loaded state list; the About page shows coverage per state.
- [ ] FL and WA licence status shows for nurses and therapists.
- [ ] About page, marketing source descriptions and the provider PDF list every new source with refresh cadence and as-of date.
- [ ] `SCHEMA.md`, affected `AGENTS.md`, `openapi.json`, `api-schema.d.ts` updated with the changes.
- [ ] Deviations recorded with "do not fix back": PPEF as one five-file source; enrollment-ID string joins without FKs; one kind for all state Medicaid lists; per-state snapshot replace; county-level MUA/P link; addresses never imported from licence, exclusion or ownership files.
