# Database Schema

Authoritative EF Core schema for **Nullref.NpiData**, the NPI provider registry loaded from the public
CMS NPPES file. Every table below is defined by an entity in `Entity/` and mapped in `Configuration/`;
`DataContext.cs` exposes each `DbSet`. Target engine is **PostgreSQL 17** (via Npgsql; the schema was first verified on 16.15, the local and server databases run 17).

> **Names below are CLR / model names.** `DataContext.OnConfiguring` calls
> `UseSnakeCaseNamingConvention()`, so every physical table and column name is snake_case
> (`provider.practice_postal_code5`, key `pk_provider`, index `ix_provider_npi`). Hand-written SQL
> (the importer, `Scripts/Always/*.sql`) uses the physical names.

The data is public, so nothing is treated as sensitive. Columns were kept or ignored purely on whether
someone looking up a provider would use them: **94 of the 330 NPPES columns are kept** and 236 are
ignored (200 of those are the 50 "Other Provider Identifier" slots). The full reasoning, with fill
rates and maximum lengths from a scan of all 9,551,447 rows, is in `docs/npi-profile.md` at the repo root.

## Tables

| Table | Entity file | Rows (full file) | Purpose |
|---|---|---|---|
| `Provider` | `Entity/Provider.cs` | about 9.55 M | One row per NPI: a person or an organization |
| `ProviderTaxonomy` | `Entity/ProviderTaxonomy.cs` | about 11.95 M | One row per non-empty taxonomy slot (specialty code, license, primary flag) |
| `Taxonomy` | `Entity/Taxonomy.cs` | under 1,000 | NUCC lookup: taxonomy code to specialty name |
| `ImportRun` | `Entity/ImportRun.cs` | a few | One importer run over one file, with counters |
| `ImportRunError` | `Entity/ImportRunError.cs` | at most 1,000 per run | A row the importer rejected |
| `ProviderClinicianProfile` | `Entity/ProviderClinicianProfile.cs` | about 2.8 M | CMS Doctors and Clinicians: training, CMS specialty, telehealth, Medicare assignment (enrichment E2) |
| `ProviderGroupAffiliation` | `Entity/ProviderGroupAffiliation.cs` | a few million | A clinician's group practice and the address CMS lists for it (E2) |
| `ProviderFacilityAffiliation` | `Entity/ProviderFacilityAffiliation.cs` | about 2.3 M | A clinician's hospital or other facility affiliation, by CCN (E2) |
| `Facility` | `Entity/Facility.cs` | tens of thousands | Lookup: CCN to facility name, type, address (E2) |
| `ProviderExclusion` | `Entity/ProviderExclusion.cs` | under 100 k | HHS-OIG exclusion list entries, matched by exact NPI only (E3) |
| `ProviderSamExclusion` | `Entity/ProviderSamExclusion.cs` | about 8 k | SAM.gov exclusion extract entries that carry a usable NPI, matched by exact NPI only (X4.1) |
| `ProviderStateMedicaidExclusion` | `Entity/ProviderStateMedicaidExclusion.cs` | a few thousand | State Medicaid exclusion list entries that carry a 10-digit NPI, exact NPI only, five states (X4.2) |
| `ProviderMedicareEnrollment` | `Entity/ProviderMedicareEnrollment.cs` | about 3 M | One Medicare FFS enrollment per provider and enrollment ID (E4) |
| `ProviderOrderReferring` | `Entity/ProviderOrderReferring.cs` | about 2 M | What a provider may order or refer for Medicare patients, 1:1 (E4) |
| `ProviderOptOut` | `Entity/ProviderOptOut.cs` | under 100 k | Medicare opt-out affidavits: dates and specialty only (E4) |
| `ProviderPracticeLocation` | `Entity/ProviderPracticeLocation.cs` | about 1.26 M | Secondary practice locations from the NPPES Practice Location file, 1:n (X1) |
| `ProviderOtherName` | `Entity/ProviderOtherName.cs` | about 0.86 M | Additional organization names (doing business as, former legal business name), 1:n (X1) |
| `ProviderEndpoint` | `Entity/ProviderEndpoint.cs` | about 0.6 M | Electronic endpoints from the NPPES Endpoint file, 1:n (X1) |
| `ProviderOtpEnrollment` | `Entity/ProviderOtpEnrollment.cs` | about 1.4 k | Medicare-enrolled opioid treatment programs, 1:1, earliest effective date (X6) |
| `ProviderMipsScore` | `Entity/ProviderMipsScore.cs` | about 520 k | CMS MIPS final and category scores of the latest performance year, per clinician and reporting source (X8) |
| `FacilityEnrollment` | `Entity/FacilityEnrollment.cs` | about 58 k | CMS facility enrollment (hospital, SNF, home health, hospice, RHC, FQHC): organization, NPI, PAC ID, CCN, no foreign key (X6.2) |
| `FacilityOwner` | `Entity/FacilityOwner.cs` | about 890 k | Owners, officers, directors and managers of a facility enrollment, with role, percentage and date; owner addresses never imported; no foreign key (X6.2) |
| `MedicareReassignment` | `Entity/MedicareReassignment.cs` | about 3.9 M | PPEF reassignments: individual enrollment ID to receiving enrollment ID. No FK. Written only by `CmsPpefReassignment` (kind 55), replaced as a whole. |
| `MedicareEnrollmentLocation` | `Entity/MedicareEnrollmentLocation.cs` | about 0.9 M | PPEF practice locations: enrollment ID, city, state, ZIP5. No street address. Written only by `CmsPpefPracticeLocation` (kind 56). |
| `MedicareEnrollmentSpecialty` | `Entity/MedicareEnrollmentSpecialty.cs` | about 0.5 M | PPEF secondary specialties: enrollment ID, provider type code and description (the primary type stays on `ProviderMedicareEnrollment`). Written only by `CmsPpefSecondarySpecialty` (kind 57). |
| `MedicareAdditionalNpi` | `Entity/MedicareAdditionalNpi.cs` | about 0.13 M | PPEF additional NPIs of an enrollment: enrollment ID, NPI. Written only by `CmsPpefAdditionalNpi` (kind 58). |
| `HospitalCostReport` | `Entity/HospitalCostReport.cs` | about 6 k | One cost report per hospital CCN from the CMS Hospital Provider Cost Report file (G6): file year, fiscal year dates, beds, FTEs, salaries, contract labor, revenue, costs, net income. Written only by `CmsHospitalCostReport`; no foreign keys |
| `NursingHomeStaffing` | `Entity/NursingHomeStaffing.cs` | about 58 k (four quarters) | PBJ nurse hours per CCN and calendar quarter, summed from the daily file (daily rows are never stored): days reported, mean census, RN, LPN and aide employee and contract hours. Written only by `CmsPbjNurseStaffing`; the latest four quarters are kept |
| `NursingHomeProfile` | `Entity/NursingHomeProfile.cs` | about 15 k | Care Compare nursing home provider information per CCN: ownership type, certified beds, chain, overall and staffing ratings, nurse hours per resident per day, turnover, administrators who left. Written only by `CmsNursingHomeProviderInfo` |
| `MedicareSpecialtyTaxonomy` | `Entity/MedicareSpecialtyTaxonomy.cs` | about 560 | CMS crosswalk of Medicare specialty codes to NUCC taxonomy codes, no foreign key (X3) |
| `ProviderRevocation` | `Entity/ProviderRevocation.cs` | under 20 k | Medicare revocations as the file states them (E4) |
| `ProviderMedicarePending` | `Entity/ProviderMedicarePending.cs` | about 12 k | Providers listed in a CMS pending initial enrollment file, one row per file (W5) |
| `ProviderRevalidationDue` | `Entity/ProviderRevalidationDue.cs` | about 280 k | Revalidation due dates, only enrollments that have one (W5) |
| `MedicalEquipmentSupplier` | `Entity/MedicalEquipmentSupplier.cs` | about 57 k | CMS Medical Equipment Suppliers by location, no NPI (W5) |
| `MedicalEquipmentSupplierCategory` | `Entity/MedicalEquipmentSupplierCategory.cs` | about 705 k | The kinds of equipment each supplier location carries (W5) |
| `ProviderPracticeSummary` | `Entity/ProviderPracticeSummary.cs` | about 1.3 M | Medicare fee-for-service totals, latest data year, 1:1 (E5) |
| `ProviderDisplaySuppression` | `Entity/ProviderDisplaySuppression.cs` | a handful | Operator-entered request to hide a provider's street address from display, 1:1, never touched by a source import (W2) |
| `ProviderChange` | `Entity/ProviderChange.cs` | hundreds of thousands (24 months, pruned) | Append-only change history behind the change feed: one row per detected change to a provider's public record, written only by the importers (W3) |
| `ProviderPartDSummary` | `Entity/ProviderPartDSummary.cs` | about 1.1 M | Medicare Part D prescribing totals, latest data year, 1:1 (E5) |
| `ProviderTopService` | `Entity/ProviderTopService.cs` | up to 13 M | A provider's ten most frequent Medicare services (E5) |
| `ZipGeo` | `Entity/ZipGeo.cs` | about 40 k | ZIP5 to latitude/longitude, a cache filled from the Nullref Geolocation gateway (E6.1) |
| `ZipCounty` | `Entity/ZipCounty.cs` | about 33 k | ZIP5 to the county holding most of the ZCTA, from the Census relationship file (E6.1) |
| `ProviderIndustryPayment` | `Entity/ProviderIndustryPayment.cs` | up to 1.5 M | Open Payments totals per provider and category (E7) |
| `StateLicense` | `Entity/StateLicense.cs` | up to 1 M | State board licenses, keyed by state and license number, TX and CA (E8) |
| `ShortageArea` | `Entity/ShortageArea.cs` | about 70 k | HRSA shortage designations, one row per HPSA and county (E6.3) |
| `UnderservedArea` | `Entity/UnderservedArea.cs` | tens of thousands | HRSA Medically Underserved Areas and Populations, one row per MUA/P and county (X7.1) |
| `AreaDemographics` | `Entity/AreaDemographics.cs` | about 3.2 k counties (ZCTAs too when loaded) | Census ACS 5-year data profile per county or ZCTA (W7.1) |
| `CountyCbsa` | `Entity/CountyCbsa.cs` | about 1.9 k | County to metropolitan or micropolitan area, Census / OMB delineation (W7.1) |
| `AreaProviderSupply` | `Entity/AreaProviderSupply.cs` | up to about 40 k | Computed: active providers per county and taxonomy group, and per 100,000 people (W7.2) |
| `ProviderBillingOrganization` | `Entity/ProviderBillingOrganization.cs` | expected about 3.5 to 3.9 M; not measured (no full database yet) | Computed: the organization(s) each individual provider bills Medicare through, from the PPEF reassignments (executive phase 1, G1) |
| `MarketSupply` | `Entity/MarketSupply.cs` | expected a few hundred thousand; not measured | Computed: active individual providers per county and primary taxonomy code, with graduation-year bands, new-registration windows and billing counts (G1) |
| `ProviderSignal` | `Entity/ProviderSignal.cs` | expected up to about 3 M; not measured | Computed: per-provider recruiter signals, license states, billing organizations, group size, volume percentile (R1) |
| `RegistrationMonth` | `Entity/RegistrationMonth.cs` | expected up to about 2 M; not measured | Computed: NPI registrations per month for 120 months by taxonomy, state and entity type (G1) |
| `OccupationWage` | `Entity/OccupationWage.cs` | up to about 150 k | BLS OEWS wages per metro or nonmetro area and SOC occupation (W7.3) |
| `HealthCenterSite` | `Entity/HealthCenterSite.cs` | about 15 k | HRSA health center service delivery and look-alike sites, a lookup never linked to a person (X7.1) |

Nine tables so far (the first five are the NPPES spine); the enrichment tables are listed in **Enrichment tables** below. There is no user or API-client table: the API is open.

Five of the nine tables, five of the entities, three configurations are the original set. There is no user or API-client table: the API is open.

## Relationships and delete behavior

| Child | Parent | Intended | Generated | Why |
|---|---|---|---|---|
| `Provider.LastImportRunId` | `ImportRun` | Restrict | Restrict | An import run is the history of what loaded a provider |
| `ProviderTaxonomy.ProviderId` | `Provider` | Cascade | Restrict | Owned child. `ContextBase` forces `Restrict`, so the importer deletes a provider's taxonomy rows itself |
| `ImportRunError.ImportRunId` | `ImportRun` | Cascade | Restrict | Owned child, same reason |

| `ProviderClinicianProfile.ProviderId` | `Provider` | Cascade | Restrict | 1:1 owned child; the importer replaces the table as a snapshot |
| `ProviderGroupAffiliation.ProviderId` | `Provider` | Cascade | Restrict | Owned child, same reason |
| `ProviderFacilityAffiliation.ProviderId` | `Provider` | Cascade | Restrict | Owned child, same reason |
| `ProviderExclusion.ProviderId` | `Provider` | Cascade | Restrict | Owned child, same reason |
| `ProviderSamExclusion.ProviderId` | `Provider` | Cascade | Restrict | Owned child, same reason |
| `ProviderStateMedicaidExclusion.ProviderId` | `Provider` | Cascade | Restrict | Owned child, same reason |
| `ProviderMedicareEnrollment.ProviderId`, `ProviderOptOut.ProviderId`, `ProviderRevocation.ProviderId`, `ProviderMedicarePending.ProviderId`, `ProviderRevalidationDue.ProviderId` | `Provider` | Cascade | Restrict | Owned children, same reason |
| `ProviderOrderReferring.ProviderId` | `Provider` | Cascade | Restrict | 1:1 owned child (unique index), same reason |
| `ProviderOtpEnrollment.ProviderId` | `Provider` | Cascade | Restrict | 1:1 owned child (unique index), same reason |
| `ProviderPracticeLocation.ProviderId`, `ProviderOtherName.ProviderId`, `ProviderEndpoint.ProviderId` | `Provider` | Cascade | Restrict | 1:n owned children, same reason |
| `ProviderMipsScore.ProviderId` | `Provider` | Cascade | Restrict | owned child (index), same reason |
| `FacilityEnrollment`, `FacilityOwner` | none | none | none | lookups with no foreign keys: `FacilityOwner.EnrollmentId` joins `FacilityEnrollment.EnrollmentId` by value, `FacilityEnrollment.Ccn` joins `Facility.Ccn` and `FacilityEnrollment.Npi` joins `Provider.Npi` at read time |
| `ProviderPracticeSummary.ProviderId`, `ProviderPartDSummary.ProviderId` | `Provider` | Cascade | Restrict | 1:1 owned children (unique index), same reason |
| `ProviderChange.ProviderId` | `Provider` | Cascade | Restrict | Owned child, same reason. `ProviderChange.ImportRunId` is a Restrict FK to `ImportRun` (an event keeps the run that found it) |
| `MedicalEquipmentSupplierCategory.SupplierId` | `MedicalEquipmentSupplier` | Cascade | Restrict | Owned child, same reason: the importer deletes the categories first |
| `ProviderDisplaySuppression.ProviderId` | `Provider` | Cascade | Restrict | 1:1 (unique index). No import deletes it; the NPPES merge updates providers in place, so the `provider.id` it points at is stable |
| `ProviderTopService.ProviderId` | `Provider` | Cascade | Restrict | Owned child, same reason |

`ProviderFacilityAffiliation.FacilityCcn` has **no** foreign key to `Facility` on purpose (a CCN can be missing from a given lookup version), the same way `ProviderTaxonomy.TaxonomyCode` has none to `Taxonomy`.

`ProviderTaxonomy.TaxonomyCode` has **no** foreign key to `Taxonomy` on purpose: an NPPES code can be
missing from a given NUCC version, and the provider data must load regardless.

## `Provider`

| Column | Type | Source NPPES column | Index |
|---|---|---|---|
| `Id` | uuid PK | | `pk_provider` |
| `Npi` | varchar(10) | `NPI` | unique |
| `EntityType` | int enum | `Entity Type Code` | yes |
| `LastName` | varchar(35)? | `Provider Last Name (Legal Name)` | composite `ProviderName(LastName, FirstName)`; trigram (script) |
| `FirstName` | varchar(35)? | `Provider First Name` | composite `ProviderName`; trigram (script) |
| `MiddleName` | varchar(20)? | `Provider Middle Name` | |
| `NameSuffix` | varchar(5)? | `Provider Name Suffix Text` | |
| `OrganizationName` | varchar(100)? | `Provider Organization Name (Legal Business Name)` | yes; trigram (script) |
| `Credential` | varchar(20)? | `Provider Credential Text` (as written, `M.D.`) | |
| `CredentialNormalized` | varchar(20)? | **derived** (`M.D.` becomes `MD`) | yes |
| `Sex` | int enum | `Provider Sex Code` | |
| `OtherLastName` | varchar(35)? | `Provider Other Last Name` | trigram (script) |
| `OtherFirstName` | varchar(35)? | `Provider Other First Name` | |
| `OtherNameType` | int enum? | `Provider Other Last Name Type Code` | |
| `PracticeAddressLine1` / `Line2` | varchar(55)? | practice location lines | |
| `PracticeCity` | varchar(40)? | practice city | composite `PracticeLocation(PracticeState, PracticeCity)` |
| `PracticeState` | varchar(40)? | practice state (2-letter code in the US, free text abroad) | composite `PracticeLocation` |
| `PracticePostalCode` | varchar(20)? | practice postal code, raw | |
| `PracticePostalCode5` | varchar(5)? | **derived** (first 5 digits, US) | yes |
| `PracticeCountryCode` | varchar(2)? | practice country | |
| `PracticePhone` | varchar(20)? | practice phone, digits only | |
| `MailingAddressLine1` / `Line2` | varchar(55)? | mailing address lines | |
| `MailingCity` | varchar(40)? | mailing city | composite `MailingLocation(MailingState, MailingCity)` |
| `MailingState` | varchar(40)? | mailing state | composite `MailingLocation` |
| `MailingPostalCode` | varchar(20)? | mailing postal code | |
| `MailingPhone` | varchar(20)? | mailing phone, digits only | |
| `AuthorizedOfficialFirstName` / `LastName` | varchar(35)? | authorized official (organizations) | |
| `AuthorizedOfficialTitle` | varchar(35)? | `Authorized Official Title or Position` | |
| `AuthorizedOfficialPhone` | varchar(20)? | authorized official phone, digits only | |
| `PrimaryTaxonomyCode` | varchar(10)? | **derived** (the slot flagged `Y`) | yes |
| `EnumerationDate` | timestamptz? | `Provider Enumeration Date` | |
| `LastUpdateDate` | timestamptz? | `Last Update Date` | yes |
| `CertificationDate` | timestamptz? | `Certification Date` | |
| `DeactivationDate` | timestamptz? | `NPI Deactivation Date` | yes |
| `ReactivationDate` | timestamptz? | `NPI Reactivation Date` | |
| `SourceHash` | varchar(44) | **derived** (Base64 SHA-256 of the normalized row) | |
| `LastImportRunId` | uuid FK | | yes |
| audit columns | | `created_by`, `created_timestamp`, `modified_by`, `modified_timestamp` | |

`IsActive` is `[NotMapped]`: `DeactivationDate == null || ReactivationDate > DeactivationDate`.

### Derived columns

`CredentialNormalized`, `PracticePostalCode5`, `PrimaryTaxonomyCode` and `SourceHash` are a documented
denormalized cache, the exception the standard allows for derived values. The importer computes them
while parsing and writes them **in the same statement** as the values they come from. Do not compute
them anywhere else, and do not "fix" them into computed properties: the point is an index.

## `ProviderTaxonomy`

| Column | Type | Source | Index |
|---|---|---|---|
| `Id` | uuid PK | | |
| `ProviderId` | uuid FK | | yes |
| `Slot` | int | `n` in `..._n`, 1 to 15 | |
| `TaxonomyCode` | varchar(10) | `Healthcare Provider Taxonomy Code_n` | yes |
| `LicenseNumber` | varchar(20)? | `Provider License Number_n` | composite `License(LicenseStateCode, LicenseNumber)` |
| `LicenseStateCode` | varchar(2)? | `Provider License Number State Code_n` | composite `License` |
| `IsPrimary` | bool | `Healthcare Provider Primary Taxonomy Switch_n` = `Y` | |

## `Taxonomy` (NUCC)

`Code` varchar(10) unique, `Grouping` varchar(150)?, `Classification` varchar(150), `Specialization`
varchar(150)?, `DisplayName` varchar(300), `Section` varchar(20)? (`Individual` / `Non-Individual`).

## `ImportRun` and `ImportRunError`

`ImportRun`: `FileName` varchar(260), `FileKind` enum, `FileSizeBytes` bigint, `StartedTimestamp`,
`FinishedTimestamp?`, `Status` enum (indexed), `RowsRead`, `Inserted`, `Updated`, `Unchanged`,
`Rejected`, `TotalProviders`, `IndividualCount`, `OrganizationCount` (all int, required; the three provider counts default to 0, are written by the importer when a run succeeds and back-filled for the latest finished NPPES run by script `040_import_run_counts.sql`; they feed the home-page stats), `Unmatched` int (required, default 0: enrichment runs only, rows whose NPI is not in `provider`, skipped), `SourceAsOfDate` timestamptz? (the date the publisher states for the file), `SourceDataYear` int? (yearly datasets), `SourceUrl` varchar(500)? (where the file came from), `Message` text?.
`ImportRunError`: `ImportRunId` FK (indexed), `RowNumber` int, `Npi` varchar(10)?, `Message` varchar(2000).

## Enrichment tables

Public datasets beyond NPPES (PLAN-provider-enrichment.md). **One source, one table set**: each source owns its tables and replaces
them as a whole snapshot in one transaction on every import (`Import/AGENTS.md`, **Enrichment sources**). A source never writes another
source's tables and never creates a provider; a row whose NPI is not in `provider` is counted as `import_run.unmatched` and skipped. A provider
with no row in a source's table has **no data from that source**, which the API returns as `null`, never as `false` or empty.

### `ProviderClinicianProfile` (source `CmsClinicians`)

| Column | Type | Source (expected, see profile) | Index |
|---|---|---|---|
| `ProviderId` | uuid FK | NPI joined to `provider.npi` | unique |
| `PacId` | varchar(10) | `Ind_PAC_ID` | |
| `MedicalSchool` | varchar(100)? | `Med_sch` (`OTHER` becomes null) | trigram (script) |
| `GraduationYear` | int? | `Grd_yr` | yes (the "years in practice" filter) |
| `PrimarySpecialty` | varchar(100)? | `pri_spec` (CMS vocabulary, not NUCC) | |
| `SecondarySpecialties` | varchar(400)? | `sec_spec_1..4`, joined with `; ` | |
| `OffersTelehealth` | bool? | `Telehlth` | |
| `AcceptsMedicareAssignment` | int enum | `ind_assgn` (`MedicareAssignmentConstants`) | |

### `ProviderGroupAffiliation` (source `CmsClinicians`)

`ProviderId` FK (indexed), `GroupPacId` varchar(10)? (indexed: "others in this group"), `GroupName` varchar(200)?, `GroupMemberCount` int?, `AddressLine1`/`AddressLine2` varchar(55)?,
`City` varchar(40)?, `State` varchar(40)?, `PostalCode` varchar(20)?, `Phone` varchar(20)? (digits), `AcceptsMedicareAssignment` enum (`grp_assgn`).

### `ProviderFacilityAffiliation` (source `CmsFacilityAffiliation`)

`ProviderId` FK (indexed), `FacilityType` enum (`FacilityTypeConstants`), `FacilityCcn` varchar(6), `ParentCcn` varchar(6)?. Composite index `FacilityLink(FacilityCcn, FacilityType)`:
`FacilityCcn` leads it, so a CCN-only lookup (providers at a facility) uses it too, and no separate single-column index is kept.

### `ProviderExclusion` (source `OigLeie`)

`ProviderId` FK (indexed), `ExclusionTypeCode` varchar(10) (OIG authority, lower case, e.g. `1128b4`; display text from `ExclusionTypeDisplay`, not a lookup table), `ExclusionDate` timestamptz,
`ReinstatementDate` timestamptz? (set means no longer in effect), `WaiverDate` timestamptz?, `WaiverState` varchar(2)?, `ListedGeneral` / `ListedSpecialty` varchar(50)? (as OIG lists them).
Linked by **exact NPI only**. Never imported: names, UPIN, date of birth, address. Unique per provider x type x exclusion date.

### `ProviderSamExclusion` (source `GsaSamExclusions`, kind 25)

`ProviderId` FK (indexed), `SamNumber` varchar(40) (a GUID in the V2 extract; the plan said 20), `Classification` varchar(50), `ExclusionProgram` / `ExclusionType` / `ExcludingAgency` varchar(100)? (as SAM lists them),
`ActiveDate` timestamptz?, `TerminationDate` timestamptz? (null when `Indefinite` or empty), `IsIndefinite` bool, `CreatedInSamDate` timestamptz?.
Linked by **exact NPI only**: of 169,033 rows of the real extract 19,997 carry an NPI and 12,454 of those are `0000000000`, so 7,543 rows (5,066 NPIs) can ever link; rows without a usable NPI are counted (`no_npi`), never staged.
One row per provider x SAM number: a listing the extract repeats under several SAM numbers (170 rows) is stored as published and shown once by the API. Never imported: names, addresses, UEI, CAGE, CT code, comments, cross-references.
A provider is excluded by SAM when it has a row with no termination date or one that has not passed.

### `ProviderStateMedicaidExclusion` (source `StateMedicaid*`, shared kind 26)

`ProviderId` FK (indexed), `StateCode` varchar(2) (indexed), `ListName` varchar(100), `ActionText` varchar(200)?, `EffectiveDate` / `EndDate` / `ReinstatementDate` date?.
One row per provider x state x list. Each state importer deletes and reloads only its own `StateCode`. A null `EndDate` is open ended (Permanent, Indefinite, N/A or empty). Only 10-digit NPI tokens are kept; other tokens in a state's NPI cell are counted, never stored. Loaded states: NY, AZ, IA, MA, MD.
A provider is excluded by a state when it has a row with no reinstatement date and an end date that is empty or has not passed.

### `ProviderMedicareEnrollment` (source `CmsPublicEnrollment`)

`ProviderId` FK (indexed), `EnrollmentId` varchar(15), `ProviderTypeCode` varchar(10)?, `ProviderTypeDescription` varchar(100)?, `EnrollmentState` varchar(2)?. One row per provider x enrollment ID. A provider with no row has **no data**, not "not enrolled".

### `ProviderOrderReferring` (source `CmsOrderReferring`)

`ProviderId` FK (unique), `CanOrderPartB`, `CanOrderDme`, `CanOrderHomeHealth`, `CanOrderPowerMobility`, `CanOrderHospice` (bool, a blank file value is stored false and counted). The file lists only eligible providers.

### `ProviderOptOut` (source `CmsOptOut`)

`ProviderId` FK (indexed), `OptOutEffectiveDate` timestamptz, `OptOutEndDate` timestamptz?, `Specialty` varchar(100)?. Names and addresses in the file are never imported. Whether an opt-out is current is computed from the dates at read time.

### `ProviderPracticeLocation` (source `NppesPracticeLocation`, kind 21), `ProviderOtherName` (`NppesOtherName`, kind 22), `ProviderEndpoint` (`NppesEndpoint`, kind 23)

The NPPES side files (plan X1, `docs/profile-nppes-side-files.md`). Rows only for NPIs in `provider`; written by the `update` command after the main file (not by `refresh-all`). A monthly file replaces every row of the table; a weekly file replaces the rows of the NPIs it lists (`@partial`), so a removal of a provider's last row is only seen at the next monthly file.

- `ProviderPracticeLocation`: `ProviderId`, `Ordinal` (file order, from 1), `AddressLine1/2` varchar(55), `City` varchar(40), `State` varchar(40) (two letters for US, free text abroad), `PostalCode` varchar(20) as written, `PostalCode5` varchar(5) (derived, indexed), `CountryCode` varchar(2), `Phone` varchar(20) digits, `PhoneExtension` varchar(10). Composite index `SecondaryLocation (State, City)`. The fax column is never read.
- `ProviderOtherName`: `Name` varchar(100), `NameType` (`ProviderOtherNameTypeConstants`: DoingBusinessAs 3, FormerLegalBusinessName 4, Other 5), `CreatedDate`. Trigram index `ix_provider_other_name_name_trgm` (`Scripts/Always/020_trigram_indexes.sql`). Exact repeats are kept once.
- `ProviderEndpoint`: `EndpointType` varchar(20) (indexed: DIRECT, CONNECT, SOAP, FHIR, REST, OTHERS), `EndpointTypeDescription` 100, `Endpoint` varchar(1000), `Description` 1000, `UseCode` 30, `UseDescription` 100, `IsAffiliated`, `AffiliationName` 100. The affiliation's address, content type and "other use" columns are never read. Exact repeats are kept once.

### `ProviderOtpEnrollment` (source `CmsOtpProviders`)

`ProviderId` FK (unique), `EffectiveDate` timestamptz (the file's Medicare ID effective date; the earliest when the file lists the NPI on several rows or sites). Name, address and phone in the file are never imported. A provider with no row has **no data**, not "not a program".

### `ProviderMipsScore` (source `CmsMipsClinician`)

`ProviderId` FK (indexed), `PerformanceYear` int (the run's `--DataYear`), `ReportingSource` varchar(20) as published (individual, group, apm, subgroup, virtual group), `OrgPacId` varchar(10)?, `FinalScore`, `QualityScore`, `PromotingInteroperabilityScore`, `ImprovementActivitiesScore`, `CostScore` numeric(18,4)?. A missing score is null, never zero. No names.


### `FacilityEnrollment` (source `CmsFacilityEnrollment`, kind 30) and `FacilityOwner` (source `CmsFacilityOwners`, kind 31)

`FacilityEnrollment`: `EnrollmentId` varchar(15) (unique across all six types), `FacilityType` enum (Hospital 1, Hospice 4, HomeHealth 5, SkilledNursing 7, FederallyQualifiedHealthCenter 9, RuralHealthClinic 10; the hospital file's critical access and rural emergency hospitals are Hospital, the CMS text stays in `ProviderType` varchar(60)), `Ccn` varchar(10)? (indexed; four or five digit values padded to six, letter-suffix values as published), `Npi` varchar(10) (indexed, not unique), `PacId` varchar(10) (indexed, ten digits), `OrganizationName` varchar(70), `DoingBusinessAs` varchar(70)?, `OrganizationStructure` varchar(15)?, `EnrollmentState` varchar(2)?. The facility's own address and telephone are never imported.

`FacilityOwner`: `EnrollmentId` varchar(15) (indexed), `FacilityType` enum (copied from the enrollment; the importer replaces owners by type), `OwnerPacId` varchar(10) (indexed, ten digits), `OwnerType` enum (Individual 1, Organization 2), `OwnerName` varchar(150)? (null when CMS publishes none, about 9% of SNF rows), `OwnerTitle` varchar(35)?, `RoleCode` varchar(2), `Role` varchar(60) as CMS words it, `OwnershipPercent` numeric(18,4)? (decimal, 0 to 100), `AssociationDate` timestamptz?, and the nullable flags `IsHoldingCompany`, `IsPrivateEquity`, `IsReit`, `IsForProfit`, `IsNonProfit` (CMS fills them for organizations only: null for a person, never "no" by default). **Owner addresses and the owner's doing-business-as name are never imported.** One row per (enrollment, owner PAC ID, role code) is kept by the merge, not by an index. A role is not always an ownership stake: officers, directors and managers are listed too.

### `HospitalCostReport` (source `CmsHospitalCostReport`, kind 59), `NursingHomeStaffing` (source `CmsPbjNurseStaffing`, kind 60) and `NursingHomeProfile` (source `CmsNursingHomeProviderInfo`, kind 61)

`HospitalCostReport`: `Ccn` varchar(6) (unique index; one report per CCN: latest fiscal year end, then longest period), `ReportRecordNumber` bigint, `FileYear` int (the `--DataYear` of the run: the file does not state its year and it is not the fiscal year), `FiscalYearBegin`/`FiscalYearEnd` timestamptz, `ProviderTypeCode`/`TypeOfControlCode` int?, `IsRural` bool? (`NA` is null), `Beds` int?, `FteEmployees`/`InternResidentFte` numeric(18,4)?, `TotalSalaries`, `ContractLaborDirectPatientCare`, `TotalPatientRevenue`, `NetPatientRevenue`, `NetIncome`, `TotalCosts`, `UncompensatedCareCost` bigint? (whole dollars as the file states them; empty stays null). The hospital's name and address in the file are never read.

`NursingHomeStaffing`: `Ccn` varchar(6), `Quarter` varchar(6) (`2026Q2`; unique with `Ccn`), `DaysReported` int, `MeanCensus` numeric(18,4), and `Rn`/`Lpn`/`Aide` `EmployeeHours`/`ContractHours` numeric(18,4) (RN = RN director of nursing + RN administrator + RN; LPN = LPN administrator + LPN; aide = certified nurse aide + aide trainee + medication aide). The merge replaces the quarters in the file and prunes to the latest four.

`NursingHomeProfile`: `Ccn` varchar(6) (unique), `OwnershipType` varchar(60)?, `CertifiedBeds` int?, `ChainId` int? (indexed), `ChainName` varchar(100)?, `ChainFacilityCount` int?, `OverallRating`/`StaffingRating` int? (1 to 5, anything else is null), `TotalNurseHoursPerResidentDay`, `TotalNursingTurnover`, `RnTurnover` numeric(18,4)?, `AdministratorsLeft` int?, `ChangedOwnershipLast12Months` bool?, `ProcessingDate` timestamptz?. Name, address, telephone, inspections and fines are never read.

### `MedicareSpecialtyTaxonomy` (source `CmsTaxonomyCrosswalk`)

`MedicareSpecialtyCode` varchar(4), `ProviderSupplierTypeDescription` varchar(220), `TaxonomyCode` varchar(10), `TaxonomyDescription` varchar(300). Composite index `(TaxonomyCode, MedicareSpecialtyCode)`; one row per pair is kept by the merge. No foreign key to `Taxonomy`.

### `ProviderRevocation` (source `CmsRevoked`)

`ProviderId` FK (indexed), `RevocationDate` timestamptz?, `ReasonCode` varchar(20)?, `ReasonDescription` varchar(200)?, `ReenrollmentBarEndDate` timestamptz?. Every field but the provider is nullable: the file layout is unconfirmed (plan E4.0), so nothing is invented.

### `ProviderMedicarePending` (sources `CmsPendingPhysician`, `CmsPendingNonPhysician`)

`ProviderId` FK, `Category` enum (Physician 1, NonPhysician 2); composite index `(ProviderId, Category)`. One row per provider and file. The files carry no date or status. Each importer replaces the rows of its own category.

### `ProviderRevalidationDue` (source `CmsRevalidationDue`)

`ProviderId` FK, `EnrollmentId` varchar(20), `DueDate` timestamptz (indexed); composite index `(ProviderId, EnrollmentId)`. Only enrollments the file gives a due date. Dates in the past are kept as published; the API shows only a date on or after today.

### `MedicalEquipmentSupplier` and `MedicalEquipmentSupplierCategory` (source `CmsDmeSuppliers`)

`SupplierId` varchar(12) unique (CMS `provider_id`), `BusinessName` varchar(100), `PracticeName` varchar(100)?, `AddressLine1` varchar(100)?, `City` varchar(40)?, `State` varchar(2)? (indexed), `Zip5` varchar(5)? (indexed), `Phone` varchar(20)?, `AcceptsAssignment` bool? (null = not stated), `ParticipationBeginDate` timestamptz?, `Specialties` varchar(250)?, `Latitude` / `Longitude` double? from the file. Child: `SupplierId` FK, `Category` varchar(100); index `(SupplierId, Category)`. **No NPI: never linked to a provider.** The importer deletes the categories before the suppliers (Restrict foreign key).

### `ProviderPracticeSummary` (source `CmsUtilizationByProvider`)

`ProviderId` FK (unique), `DataYear` int (the run's `--DataYear`), `MedicareBeneficiaries` int?, `MedicareServices` bigint?, `MedicarePaymentDollars` bigint? (whole dollars, plan E-D8). Latest year only (plan E-D4). A null count inside an existing row is a count CMS suppressed (fewer than 11).

### `ProviderDisplaySuppression` (written only by the importer's `suppress` command, plan W-D9)

`ProviderId` FK (unique), `SuppressPracticeAddress` bool, `SuppressMailingAddress` bool, `Reason` varchar(500) (internal, never returned by the API), `RequestedDate` timestamptz, `ReviewedBy` varchar(100). No source import reads or writes it, so a suppression survives every re-import. **Display only, applied by `ProviderService` after the query:** the street lines of the named address are returned as `null`, the ZIP+4 is cut to five digits, and the model carries `AddressSuppressed: true` (one flag for both addresses, as in the plan). City, state, phone, name, licenses and exclusions are unchanged. **Search still matches the hidden location on purpose** (ZIP, city, state and distance work on the stored address): the provider stays findable, the street is not shown. The list shape has no street lines, so only its ZIP+4 is cut. Mailing-address search (`AddressType=Mailing`) also still matches. The data is unchanged in the database and at the API's `ProviderBatch`/`Find` paths alike: every path that returns a provider calls the same post-step.

### `ProviderChange` (written only by the importers, plan W3)

`Sequence` bigint (unique index, **identity ALWAYS**: the feed cursor, assigned by the database; the importers' SQL leaves it out and a hand-written value is rejected), `ProviderId` FK (indexed), `Npi` varchar(10) (indexed, copied so the feed needs no join), `ChangeType` (indexed, `ProviderChangeTypeConstants`), `ImportRunId` FK, `DetectedTimestamp` timestamptz (indexed; when the importer saw the change, not when the source says it happened), `Summary` varchar(300), `OldValue` / `NewValue` varchar(500)? (compact JSON of only the changed fields). **Append-only: never updated.** Rows are written **inside the transaction that applies the change**, so a rolled back import leaves none. Rows older than 24 months are deleted after each finished NPPES import (plan W-D3). The first finished full NPPES load writes none, and neither does the first load of each source (a `--Limit` slice and a run that `Stopped early` never count as a baseline).

**No street addresses.** An address change event carries city, state and five digit ZIP only (summary, old and new value), so a street hidden by `ProviderDisplaySuppression` cannot leak through the feed; the suppression keeps city, state and ZIP5 visible anyway.

Detection: NPPES compares the stored row with the staged row per field group for providers whose `source_hash` changed (`Import/ChangeDetection.cs`); a group is name, practice address, mailing address, taxonomy listing (slots, codes, licenses) and credential, plus deactivated / reactivated from the dates. Snapshot sources diff the staged set against the table about to be replaced (`Import/SnapshotChangeDetection.cs`): OIG exclusions (added, removed or reinstated), Medicare revocations (new), Medicare opt-outs (new, end date set). License status, pending enrollment and the other sources the plan lists arrive with their phases.

### `ProviderPartDSummary` (source `CmsPartDByProvider`)

`ProviderId` FK (unique), `DataYear` int, `Claims` int?, `Beneficiaries` int?. **Deviation from the plan, on purpose:** the plan put the Part D columns in `ProviderPracticeSummary`, but two files cannot own one table as snapshots (plan principle 2) and may state different years, so Part D has its own table. The API still presents both under `PracticeActivity`. The plan's optional `PartDBrandSharePercent` is not stored (unverified, and easy to misread on a person's page).

### `ProviderTopService` (source `CmsUtilizationByService`)

`ProviderId` FK (indexed), `DataYear` int, `Rank` int (1 to 10 by services), `HcpcsCode` varchar(5) (indexed), `Description` varchar(300), `Services` bigint?, `Beneficiaries` int? (null when the code appears at more than one place of service: the counts cannot be added). At most ten rows per provider; the importer reduces the 9.8 M file rows before staging.

### `ZipGeo` (importer `NullrefGeolocation`, a cache fill and not a snapshot)

`Zip5` varchar(5) unique, `Latitude` double? and `Longitude` double? (each btree indexed, for the distance search's bounding box), `StateCode` varchar(2)?, `ResolvedTimestamp`, `IsResolved` bool (false = the gateway does not know the ZIP; tried again after 90 days). No foreign key: joined to `Provider.PracticePostalCode5`. A ZIP the gateway could not answer for is not stored.

### `ZipCounty` (source `CensusZctaCounty`)

`Zip5` varchar(5) unique, `CountyFips` varchar(5) (indexed), `CountyName` varchar(100)?, `AreaShare` double? (share of the ZCTA's land area inside that county). **Deviation from the plan, on purpose:** the plan put `CountyFips`/`CountyName` on `ZipGeo`, but the geolocation client returns no county and two importers cannot own one table (plan principle 2), so county has its own table. Approximate: a ZIP is not a ZCTA and can cross county lines.

### `ProviderIndustryPayment` (sources `CmsOpenPaymentsGeneral`, `CmsOpenPaymentsResearch`, `CmsOpenPaymentsOwnership`)

`ProviderId` (FK, cascade intended; the importer deletes), `Category` enum, `ProgramYear` int, `TotalDollars` bigint (whole dollars, rounded once from the sum of the cents; negative possible), `PaymentCount` int, `TopNatureOfPayment` varchar(100)? (general only). Composite non-unique index `(provider_id, category)`; at most one row per provider and category (the merge keeps one). **Totals only: no individual payment, payer, product or date is stored or mappable.** A provider without a row is not in the file. Never searched or sorted. The three file sources share import kind 17 and each replaces only its own category (deviation from "one source, one snapshot": one table, three files, three sources).

### `StateLicense` (sources `StateBoardTx`, `StateBoardCa`, `StateBoardWa`, `StateBoardDe`)

`StateCode` varchar(2), `LicenseNumber` varchar(30) (as the board writes it), `LicenseNumberNormalized` varchar(30) (`NpiNormalization.LicenseNumberNormalized(stateCode, number)`; Washington keys are profession code plus 8 digits, for example `RN00174894`, other states use the general rule), `Board` varchar(100), `LicenseType` varchar(100)?, `Status` varchar(50)? (the board's words), `IsCurrent` bool? (the board's own flag; no file read so far has one, so it is null), `IssueDate`/`ExpirationDate` timestamptz?, `HasPublicDiscipline` bool?, `DisciplineSummary` varchar(500)? (the board's text, never paraphrased). Composite **non-unique** index `StateLicenseKey (state_code, license_number_normalized)`; the merge keeps one row per state, normalized number and license type (latest expiry). **Keyed by license, not NPI:** no NPI, name, address or date of birth is stored or mappable. Providers link at read time: `provider_taxonomy.license_state_code` plus the normalized `license_number`. Each source replaces only its own state's rows. String columns use `ci_collation`, so the merge's `IN (subquery)` casts the stage side with `COLLATE "ci_collation"` (without it PostgreSQL cannot hash the comparison).

### `ShortageArea` (source `HrsaHpsa`)

`HpsaId` varchar(20) and `CountyFips` varchar(5) (one composite **non-unique** index `ix_shortage_area_county_fips_hpsa_id`, county first because every read is by county: the composite `[Indexed(isUnique: true)]` is not honoured by the framework, so the importer deduplicates instead), `Discipline` enum (indexed), `DesignationType` enum, `Status` enum, `Score` int?, `IsRural` bool?, `Name` varchar(200). **Deviations from the plan, on purpose:** one row per HPSA *and county* (a multi-county HPSA has several), so `HpsaId` alone is not unique; the merge replaces only the disciplines present in the staged rows, so a per-discipline HRSA file does not wipe the others. Withdrawn designations are not stored. No foreign key: providers reach it through `ZipCounty` (practice ZIP, then county), which is approximate, and facility designations are never linked.

### `UnderservedArea` (source `HrsaMuaP`)

`CountyFips` varchar(5) and `MuaId` varchar(20) (one composite **non-unique** index `ix_underserved_area_county_fips_mua_id`, county first, same reason as `ShortageArea`), `DesignationType` enum (`MuaDesignationConstants`), `Status` varchar(30) (as HRSA words it), `Score` numeric? (IMU), `IsRural` bool?, `GeographyLevel` varchar(30) (county, census tract, minor civil division), `Name` varchar(200). **Deviation from the plan, on purpose:** one row per MUA/P *and county* (a multi-county designation has several), so `MuaId` alone is not unique and the plan's unique `MuaId` index is not created; the importer deduplicates. Withdrawn designations are not stored. No foreign key: providers would reach it through `ZipCounty`, which is approximate.

### `AreaDemographics` (source `CensusAcs`)

`GeographyType` (`AreaGeographyConstants`: County 1, Zcta 2) and `GeographyCode` varchar(10) (one composite **non-unique** index `ix_area_demographics_geography_code`; the framework does not honor a composite `isUnique`, so the importer dedupes), `SurveyYear` (the last year of the 5-year period, from `--DataYear`), `AreaName`, `Population`, `MedianAge`, `Percent65Plus`, `MedianHouseholdIncome`, `PercentUninsured`, `PercentWithDisability`, `PercentNonEnglishAtHome`. Every figure is nullable: a negative Census code ("cannot be estimated") is stored as null. The margins of error are not kept (deviation from the plan: `MarginsJson` skipped). Replaced as one snapshot.

### `CountyCbsa` (source `CensusCbsaDelineation`)

`CountyFips` varchar(5) unique, `CbsaCode` varchar(5) (indexed), `CbsaTitle`, `MetroType` (`CbsaMetroTypeConstants`: Metro 1, Micro 2). A county in no area has no row (a rural county may belong to none). Replaced as one snapshot.

### `AreaProviderSupply` (computed, no source file)

`CountyFips` + `TaxonomyGroup` (composite **non-unique** index `ix_area_provider_supply_county_group`), `ProviderCount` (active individual providers whose **primary** taxonomy is in the group, county of the practice ZIP via `zip_county`), `Per100k` (null when the county has no ACS population), `ComputedFromRunId`, `ComputedTimestamp`. Groups are `Domain.Types/TaxonomyGroups.cs`, checked in, not a table. The whole table is replaced in one transaction after every finished NPPES import, after a Census ACS or ZIP-to-county load, and by `recompute-supply`. A county with people and no providers has no row; the API reports it as 0.

### `FeeScheduleLocality`, `FeeScheduleLocalityCounty`, `FeeScheduleRate` (source `CmsPhysicianFeeSchedule`, kind 53, loaded by `import-fee-schedule`)

Three tables, replaced one **year** at a time in one transaction (the newest two years are kept). Not keyed by NPI.

- `FeeScheduleLocality`: `Year`, `CarrierNumber` varchar(5), `LocalityCode` varchar(2) (composite **non-unique** index `ix_fee_schedule_locality_year_carrier_number_locality_code`), `Name` varchar(200), `State` varchar(2)? (`HI` for the Hawaii / Guam locality). A locality is the pair carrier + code.
- `FeeScheduleLocalityCounty`: `Year`, `CarrierNumber`, `LocalityCode`, `CountyFips` varchar(5) (composite index on `Year`, `CountyFips`). Resolved from the CMS "counties included in localities" text against the Census county list (`Import/Data/us-counties.csv`); a name that does not resolve is counted and listed on the run, never guessed; a county two localities claim keeps the explicit one.
- `FeeScheduleRate`: `Year`, `HcpcsCode` varchar(5) (composite index on `Year`, `HcpcsCode`), `Modifier` varchar(2)? (`26`, `TC` or null for the global row), `CarrierNumber`, `LocalityCode`, `NonFacilityAmount` / `FacilityAmount` numeric(18,4)? (null where CMS marks the amount not applicable; stored to the cent), `GlobalDays` varchar(3)?. Computed by the importer as `[(work RVU x work GPCI, floored) + (PE RVU x PE GPCI) + (MP RVU x MP GPCI)] x conversion factor`; only payable status codes A, R and T are kept. **No code description is stored** (CPT text belongs to the AMA).

### `Facility340BEntity` (source `Hrsa340B`, kind 48, table `facility340b_entity`)

`Entity340BId` varchar(20) unique (HRSA's 340B ID), `EntityType` varchar(50), `Name` varchar(200), `AddressLine1`, `City`, `State`, `Zip5`, `Ccn` varchar(6)? (**indexed**; the only link to `Facility`, exact match, never by name), `ParticipatingSince` / `TerminatedDate` date?, `ContractPharmacyCount` int? (read leniently: an unreadable count is null and counted as `pharmacy_count_unreadable`). Not keyed by NPI. The export has no coordinates, so the map places an entity at its ZIP code centre (`zip_geo`). An entity is active while `TerminatedDate` is null or in the future. **The header is an assumed layout, never checked against a real file** (the OPAIS export is only reachable through an interactive page): run `profile --Source=Hrsa340B` first.

### `VaFacility` (source `VaFacilities`, kind 49, table `va_facility`)

`VaFacilityId` varchar(20) unique (Lighthouse id, for example `vha_508`), `Name`, `Classification` varchar(100)?, `AddressLine1`, `City`, `State`, `Zip5` (indexed), `Phone`, `Latitude` / `Longitude` double?, `Services` varchar(1000)? (names joined with `; `). Name has a trigram index (`ix_va_facility_name_trgm`). Never linked to a provider. Loaded from the CSV that `fetch-va` writes from the VA Lighthouse Facilities API (key in `Va__ApiKey`).

### `ProviderBillingOrganization` (computed by `recompute-billing-orgs`, executive phase 1 G1)

`ProviderId` (the individual, indexed) and `OrganizationProviderId` (the provider row of the receiving enrollment's NPI, indexed): **bare Guids with no foreign key**, because the table is replaced whole and a provider row can be removed. `IndividualEnrollmentId` and `OrganizationEnrollmentId` varchar(15), `EnrollmentState` char(2)? (the organization enrollment's state), `ComputedFromRunId`, `ComputedTimestamp`. One row per individual provider and organization provider. Built from `MedicareReassignment` joined to `ProviderMedicareEnrollment` on both enrollment IDs (`ProviderMedicareEnrollment.EnrollmentId` now has a non-unique index); a reassignment counts only when the giving side is an `Individual` NPI and the receiving side an `Organization` NPI. Dropped, and counted in the run log by reason: an unknown individual enrollment, an unknown receiving enrollment, a giver that is an organization, a receiver that is an individual, and a repeat of an earlier pair. **Billing is not employment:** it says where a clinician sends Medicare payments, and clinicians who do not bill Medicare are not in it. Replaced in one transaction after a full PPEF reassignment or public enrollment load, after each NPPES load and by `recompute-billing-orgs`.

### `MarketSupply` (computed by `recompute-market`, executive phase 1 G1)

`CountyFips` char(5) + `TaxonomyCode` varchar(10) (composite non-unique index `ix_market_supply_taxonomy_code_county_fips`, and `ix_market_supply_county_fips`), `ProviderCount`, `KnownGraduationYearCount`, the raw bands `Years0To9`, `Years10To19`, `Years20To29`, `Years30To39`, `Years40Plus` (years since graduation, from CMS Doctors and Clinicians, so Medicare billers only; a year before 1900 or after the compute year is unknown), `NewNpiLast90Days` and `NewNpiLast365Days` (NPIs enumerated in the window before the compute date), `BillingThroughOrganizationCount` (providers with a `ProviderBillingOrganization` row), `ComputedFromRunId`, `ComputedTimestamp`. Population: **active individual providers whose primary taxonomy is the code**, located by practice ZIP through `ZipCounty` (the rule of `AreaProviderSupply`). Groups, metros and states are sums of county rows, so the table serves the taxonomy and the `TaxonomyGroups` views. **Raw counts only:** no retirement share, no "licensed in 3+ states" and no ranks are stored, so a page can choose its own definition. The bands and windows are counted from the compute date, so the table is recomputed with every NPPES load. A county with no provider in a field has no row.

### `RegistrationMonth` (computed by `recompute-landing`, executive phase 1 G1)

`TaxonomyCode` varchar(10) and `State` char(2), both **empty-string-allowed** (empty code is all specialties, empty state is the whole country, foreign addresses included), `EntityType`, `Month` (the first day, UTC), `Count`, `ComputedFromRunId`, `ComputedTimestamp`. Composite non-unique index `(taxonomy_code, state, entity_type, month)`. Counts every NPI by `EnumerationDate` month for the last 120 months (the compute month and the 119 before it), by the **current** primary taxonomy and practice state, **including NPIs deactivated since**: a registration happened either way, and the charts say so. A provider without a primary taxonomy counts only in the all-specialty rows; one outside the states and territories only in the national rows. A new NPI is a new registration, not proof of a new graduate or a new clinician in the market.

### `ProviderSignal` (computed by `recompute-signals`, executive release V1.4)

`ProviderId` (unique), `LicenseStateCount` smallint (indexed), `LatestOutOfStateLicenseIssueDate` timestamp? (indexed) and `LatestOutOfStateLicenseState` char(2)?, `BillingOrganizationCount` smallint (indexed), `LargestGroupSize` int? (indexed), `MedicareVolumePercentile` smallint? 0 to 99 (indexed; null in a group under 5), `ComputedFromRunId`, `ComputedTimestamp`. A row exists only when at least one signal is non-null; a missing row means nothing is known. Replaced in one transaction. Expected up to about 3 M rows; not measured.

### `LandingCity` (computed by `recompute-landing`, plan W9)

`State` char(2), `CitySlug` varchar(80) (composite non-unique index `ix_landing_city_state_slug`), `CityName` varchar(40) as the registry publishes it, `CountyFips` char(5)? and `CountyName`? (the dominant county), `SplitByCounty` (the city name is shared by two or more pages of the same state, one per county), `ProviderCount`, `ComputedFromRunId`, `ComputedTimestamp`. Not linked to a provider and not an import source.

### `LandingSpecialtyArea` (computed by `recompute-landing`, plan W9)

`TaxonomyCode` varchar(10) and `CitySlug` varchar(80), both **empty-string-allowed** (`[Required(AllowEmptyStrings = true)]`), `State` char(2), `ProviderCount`. Empty `CitySlug` is a state row; empty `TaxonomyCode` with empty `CitySlug` is the state total; city rows exist only from five providers. Indexes `(taxonomy_code, state)` and `(state, city_slug)`. Counts are active individual providers by **primary** taxonomy.

### `OccupationWage` (source `BlsOews`)

`Year` (`--DataYear`), `AreaCode` + `SocCode` (composite **non-unique** index `ix_occupation_wage_area_soc`), `AreaName`, `OccupationTitle`, `Employment`, `HourlyMedian`, `AnnualP10`, `AnnualP25`, `AnnualMedian`, `AnnualP75`, `AnnualP90`. A figure BLS suppresses or caps is null. Only SOC major groups 29 and 31, metro and nonmetro areas, cross-industry rows. A market wage for an occupation in a place: never shown as a provider's pay. The classification to SOC map is `Domain.Types/TaxonomyOccupations.cs`.

### `HealthCenterSite` (source `HrsaHealthCenterSites`)

`SiteId` varchar(30) unique, `Name` varchar(200), `GranteeName` varchar(200)?, `SiteType` varchar(100)?, `AddressLine1` varchar(100)?, `City` varchar(40)?, `State` varchar(2)? (indexed), `Zip5` varchar(5)? (indexed), `Phone` varchar(20)?, `Latitude` / `Longitude` double? from the file only (a site without coordinates has none; nothing geocodes it). A site whose address HRSA suppresses keeps city and state. Never linked to a provider.

### `Facility` (source `CmsFacility`)

`Ccn` varchar(6) unique, `Name` varchar(200) (trigram, script), `FacilityType` enum (indexed), `HospitalType` varchar(100)?, `Ownership` varchar(100)?, `AddressLine1` varchar(55)?, `City` varchar(40)?,
`State` varchar(40)? (indexed), `PostalCode` varchar(20)?, `Phone` varchar(20)?, `OverallStarRating` int? (hospitals only).

## Enums

Stored as `integer`, defined in `Nullref.NpiData.Domain.Types`. Each carries `[EnumConstraint]`, but `Nullref.EFCore.Extensions` 2026.922.700 emits **no** check constraint (the generated migration has none), so the database does not reject an out-of-range value; the attribute is a declaration of intent.

| Enum | Column | Values |
|---|---|---|
| `NpiEntityTypeConstants` | `provider.entity_type` | Unknown 0, Individual 1, Organization 2 |
| `ProviderChangeTypeConstants` | `provider_change.change_type` | Unknown 0, NewProvider 1, Deactivated 2, Reactivated 3, NameChanged 4, PracticeAddressChanged 5, MailingAddressChanged 6, TaxonomyChanged 7, CredentialChanged 8, ExclusionAdded 9, ExclusionRemoved 10, MedicareRevoked 11, MedicareOptOutStarted 12, MedicareOptOutEnded 13, LicenseStatusChanged 14, PendingEnrollmentAdded 15, PendingEnrollmentCleared 16. Append-only: never renumber |
| `ProviderSexConstants` | `provider.sex` | Unknown 0, Male 1, Female 2, NotSpecified 3 |
| `ProviderOtherNameTypeConstants` | `provider.other_name_type` | Unknown 0, FormerName 1, ProfessionalName 2, DoingBusinessAs 3, FormerLegalBusinessName 4, Other 5 |
| `MedicareAssignmentConstants` | `provider_clinician_profile.accepts_medicare_assignment`, `provider_group_affiliation.accepts_medicare_assignment` | Unknown 0, Yes 1, Maybe 2 |
| `FacilityTypeConstants` | `provider_facility_affiliation.facility_type`, `facility.facility_type` | Unknown 0, Hospital 1, InpatientRehab 2, LongTermCare 3, Hospice 4, HomeHealth 5, Dialysis 6, SkilledNursing 7, Other 8 |
| `HpsaDisciplineConstants` | `shortage_area.discipline`, search filter `InShortageCountyFilter` | PrimaryCare 1, MentalHealth 2, Dental 3 |
| `HpsaDesignationTypeConstants` | `shortage_area.designation_type` | Geographic 1, Population 2, Facility 3 |
| `HpsaStatusConstants` | `shortage_area.status` | Designated 1, ProposedForWithdrawal 2 |
| `PendingEnrollmentCategoryConstants` | `provider_medicare_pending.category` | Physician 1, NonPhysician 2 |
| `IndustryPaymentCategoryConstants` | `provider_industry_payment.category` | General 1, Research 2, Ownership 3 |
| `ExclusionFilterConstants` | search filter only, never stored | Unknown 0, Any 1, ExcludedOnly 2, NotExcluded 3 |
| `ImportRunStatusConstants` | `import_run.status` | Unknown 0, Running 1, Succeeded 2, Failed 3 |
| `MuaDesignationConstants` | `underserved_area.designation_type` | Unknown 0, Mua 1, Mup 2, ExceptionalMup 3, GovernorsMup 4, GovernorsMua 5 |
| `ImportFileKindConstants` | `import_run.file_kind` | Unknown 0, NppesFull 1, NppesWeekly 2, NuccTaxonomy 3, then the enrichment sources of PLAN-provider-enrichment.md: CmsClinicians 4, CmsFacilityAffiliation 5, CmsFacility 6, OigLeie 7, CmsPublicEnrollment 8, CmsOrderReferring 9, CmsOptOut 10, CmsRevoked 11, CmsUtilizationByProvider 12, CmsUtilizationByService 13, CmsPartDByProvider 14, NullrefGeolocation 15, HrsaHpsa 16, CmsOpenPayments 17, StateBoardTx 18, StateBoardCa 19, CensusZctaCounty 20, then (PLAN-provider-enrichment-2.md) NppesPracticeLocation 21, NppesOtherName 22, NppesEndpoint 23 (plan X1), CmsTaxonomyCrosswalk 24, GsaSamExclusions 25, StateMedicaidExclusion 26, StateBoardWa 28, CmsOtpProviders 29, CmsFacilityEnrollment 30, CmsFacilityOwners 31, CmsMipsClinician 34, HrsaMuaP 32, HrsaHealthCenterSites 33, then (PLAN-easy-wins.md W5) CmsDmeSuppliers 41, CmsPendingPhysician 42, CmsRevalidationDue 43, CmsPendingNonPhysician 44 CensusAcs 45, CensusCbsaDelineation 46, BlsOews 47, then (PLAN-executive-phase1.md G6) CmsHospitalCostReport 59, CmsPbjNurseStaffing 60, CmsNursingHomeProviderInfo 61 (plan W7, the numbers the plan lists; the plan's W6 number 44 was taken by W5, so W6 will use 53, after W13's 52; 27 (held for Florida) and 35 to 40 stay reserved and unused; append-only; no database check constraint, so a new value needs no migration) |

`ProviderSearchAddressConstants` and `ProviderStatusFilterConstants` are search filters only and are not stored.

## Indexes EF cannot express

Created by the migration runner from `Scripts/Always/*.sql` (embedded, run in file-name order, idempotent):

| Script | Creates |
|---|---|
| `010_extensions.sql` | the `pg_trgm` extension |
| `020_trigram_indexes.sql` | GIN trigram indexes `ix_facility_name_trgm`, `ix_va_facility_name_trgm`, `ix_provider_clinician_profile_medical_school_trgm`, `ix_provider_other_name_name_trgm`, each over `(column COLLATE "C") gin_trgm_ops`; drops the former trigram indexes on `provider` |
| `025_provider_prefix_indexes.sql` | btree prefix indexes `ix_provider_{last_name,first_name,organization_name,other_last_name,other_first_name}_prefix` over `lower(column COLLATE "C") text_pattern_ops`. **Created only once a full NPPES load has finished** (they make the first load slow down as `provider` grows); the importer creates them at the end of that load (`ProviderIndexes`) |
| `030_stage_tables.sql` | schema `stage` with unlogged `stage.provider` (`LIKE public.provider`) and `stage.provider_taxonomy`, dropped and recreated on every run |

The trigram indexes are over `COLLATE "C"` because the columns carry the non-deterministic `ci_collation`, which
PostgreSQL refuses for `LIKE`/`ILIKE`. The service layer's `WhereContainsCi` / `WhereStartsWithCi` compare
`Collate(column, 'C') ILIKE pattern`, and only an index over that same expression can serve it.

## Generated indexes you did not ask for

`[PrimaryKeyExtended(clustered: false)]` (the standard's primary-key attribute) makes `Nullref.EFCore.Extensions`
create an extra non-unique index on every `id` column (`IX_Provider_Id`, `IX_ProviderTaxonomy_Id`, ...) next to
the primary key. On the two big tables that is about 21 million redundant index entries. They are the standard's
price, not a choice made here; do not hand-drop them from a migration (the snapshot would disagree).
