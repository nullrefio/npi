# AGENTS.md

## What this is

Console importer for the NPPES monthly CSV and the NUCC taxonomy CSV, plus the weekly updater: `profile`, `import`, `import-taxonomy`, `update`, `sources`. Since PLAN-provider-enrichment.md E1 it is also a small framework for **enrichment sources** (`Sources/`): `import --Source=<name>` / `profile --Source=<name>`. See **Enrichment sources**.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

| File | Role |
|---|---|
| `Program.cs` | Command line (`--Name=value` options, standard configuration), exit codes |
| `NppesColumns.cs`, `NppesHeader.cs` | The 330 column names; strict header check (missing, unknown, duplicate columns stop the run; order does not matter) |
| `NppesFileReader.cs` | Streams records with CsvHelper; reports the byte offset after every record so a run can resume |
| `Normalizer.cs`, `NppesRowMapper.cs`, `NppesProvider.cs` | Cleaning, derived columns, rejects. `<UNAVAIL>` and empty become null; dates are `MM/dd/yyyy` UTC; phones are digits only; person names (`Normalizer.Name`) keep only letters, spaces and an apostrophe or hyphen between letters, so `Melissa /molloy` loads as `Melissa molloy` (suffix also keeps `.` and digits; organization names and addresses are untouched) |
| `SourceHasher.cs` | `source_hash`. **Changing the field list rewrites every row on the next import**; a golden test pins it |
| `StageColumns.cs`, `BatchMerger.cs` | Binary `COPY` into `stage.*`, then set-based merge in one transaction per batch |
| `NppesImporter.cs`, `ImportOptions.cs` | Orchestration and the `import_run` / `import_run_error` bookkeeping |
| `ProfileCommand.cs` | `profile`: what an import would do, with no database |
| `NppesUpdater.cs`, `NppesDownloadPage.cs` | `update`: reads the CMS page (`NPI_Files.html`), picks the weekly incremental and deactivation files, downloads, unzips and applies them (see **Weekly update**) |
| `DeactivationReportReader.cs`, `DeactivationApplier.cs` | The monthly deactivation report (an `.xlsx`, read with `XmlReader`, no spreadsheet package) and its set-based apply |
| `NuccTaxonomyImporter.cs` | `import-taxonomy`: NUCC CSV into `taxonomy`, upsert by `Code` through EF |

## Enrichment sources (`Sources/`, plan E1)

NPPES is the spine. Every other public dataset hangs off `provider` by NPI (or by license for state boards), owns its tables and
**replaces them as a whole snapshot** on every import. A source is a mapping plus tests, not a new pipeline.

| File | Role |
|---|---|
| `ImportSource.cs` | `IImportSource` (kind, name, delimiter, header contract, default URL), `ISnapshotImportSource` (stage tables, match table, merge statements, `MapRow`, `Complete`), `SourceStats`, `EmbeddedSql` |
| `SourceColumns.cs` | The header contract: `Expected` (every column of the file), `Mapped` (the subset a mapper may read), `Optional`, `Aliases`, `NpiColumn`, `AllowUnknown`. `SourceHeader.Resolve` is strict like NPPES: missing / unknown / duplicate columns stop the run (exit 3) before any row is read; order and case do not matter |
| `SourceRow.cs` | One record, readable **only through mapped columns** (`Raw` throws for any other, so DOB, SSN, EIN or a home address cannot be imported by accident). `Text` (SSN-guarded), `Code`, `Digits`, `Int`, `Long`, `Dollars`, `Bool`, `Date`, `Npi` |
| `SsnGuard.cs` | `^\d{3}-?\d{2}-?\d{4}$` on free text: the row is rejected and the value is never logged or stored. `Code` and `Digits` are not guarded because a ZIP+4 (`303421234`, `30342-1234`) has the same shape |
| `CsvSourceReader.cs` | Streaming CsvHelper reader, `,` or `\|` delimiter, header check first |
| `StageTable.cs`, `BufferedStageSink.cs`, `RowScope.cs` | `stage.<name>` tables defined in C# (the importer drops and recreates them at the start of every run, so the `COPY` list and the table cannot drift), binary `COPY` in chunks, and a per-record scope so a record rejected half way leaves nothing behind |
| `SnapshotImporter.cs` | Run lifecycle (`ImportRun` + `ImportRunError`, cap 1,000), staging, `npi_map`, **one transaction** that runs the source's merge statements, `--Limit`, `--DryRun` |
| `SourceProfiler.cs` | `profile --Source=...`: fill rate, longest value, distinct values (listed when 40 or fewer) per **mapped** column, rejects, stage rows. Ignored columns are named, never read, so a profile committed to `docs/` holds no personal data |
| `NppesSource.cs`, `SourceRegistry.cs` | NPPES described as the first source; the list of names the command line knows (`sources` prints it) |

How a snapshot import works: stream and map the file into `stage.*`; `ANALYZE`; then, in one transaction, `npi_map(npi, provider_id)` is built
from the source's match table (`stage.npi` joined to `provider.npi COLLATE ci_collation` so the join probes the unique index from the small side),
rows with no provider are counted as **Unmatched** (`import_run.unmatched`) and skipped, and the source's merge statements run in order
(`DELETE` the source's rows, `INSERT ... JOIN npi_map`). Statements starting with `INSERT` add to `Inserted`. A failure before the commit leaves the
previous snapshot untouched. Merge SQL lives in embedded `Sources/Sql/*.sql`, statements separated by a line containing only `--;`; parameters `@run_id`, `@now`, `@by`.

A source throws `RowRejectedException` for a bad row (counted, first 1,000 kept). A mapper that emits several stage rows per record is safe: they commit together or not at all.
Sources that collapse or total across rows (one clinician per NPI, top 10 services, payment totals) do it in the mapper's state and emit in `Complete`.

```
dotnet run -c Release --project Nullref.NpiData.Import -- sources
dotnet run -c Release --project Nullref.NpiData.Import -- profile --Source=<name> --File=<csv> [--Limit=N]
dotnet run -c Release --project Nullref.NpiData.Import -- import  --Source=<name> --File=<csv> [--Limit=N] [--DryRun=true] [--BatchSize=100000]
                                                                  [--AsOf=yyyy-MM-dd] [--DataYear=yyyy] [--SourceUrl=<url>]
```

`--Source` defaults to `NppesFull`, so the existing `import --File=...` still means NPPES. `--AsOf`, `--DataYear` and `--SourceUrl` are recorded on the run (`SourceAsOfDate`, `SourceDataYear`, `SourceUrl`); the website shows them per section.

### CMS clinician sources (plan E2.2)

| Source (`--Source=`) | File | Tables replaced | Notes |
|---|---|---|---|
| `CmsClinicians` | `DAC_NationalDownloadableFile.csv` | `provider_clinician_profile`, `provider_group_affiliation` | One file row per clinician x group x address. Every row is staged (`stage.clinician_row`); `cms-clinicians.sql` collapses to one profile per NPI (first non-empty value in file order wins; telehealth is `bool_or`; assignment is Yes if any row is `Y`, else Maybe if any `M`, else Unknown) and one group row per NPI x group x address. Name, gender and enrollment-ID columns are never mapped. `Med_sch = OTHER` is null; a malformed graduation year is null (counted); an unpublished assignment is Unknown, never "no". A clinician with no `Ind_PAC_ID` gets no profile (the column is required) |
| `CmsFacilityAffiliation` | `Facility_Affiliation.csv` | `provider_facility_affiliation` | A CCN is exactly six alphanumerics; all-digit values of 4 or 5 characters are zero-padded (a spreadsheet dropped the zeros), anything else rejects the row. Duplicate NPI x CCN x type collapse |
| `CmsFacility` | Hospital General Information | `facility` | Not keyed by NPI (`MatchTable` is null, so Unmatched is 0). Every row is typed Hospital; the Provider of Services file (other facility types) is a follow-up that needs a profile. A repeated CCN keeps its first row by name. Star rating outside 1 to 5 is null |

### OIG LEIE (plan E3.1)

| Source (`--Source=`) | File | Table replaced | Notes |
|---|---|---|---|
| `OigLeie` | `UPDATED.csv` (full database) | `provider_exclusion` | **Exact NPI only** (plan E-D3). A blank or all-zero NPI is staged with a NULL npi and counted as Unmatched (counter `no_npi`); a malformed NPI rejects the row; an NPI not in `provider` is Unmatched. Only `GENERAL, SPECIALTY, NPI, EXCLTYPE, EXCLDATE, REINDATE, WAIVERDATE, WVRSTATE` are mapped, so names, UPIN, DOB and address cannot be read. Dates are `yyyyMMdd`; `00000000` means none; `EXCLDATE` and `EXCLTYPE` are required. Duplicates (provider x type x date) collapse |

### Medicare enrollment sources (plan E4.1)

| Source (`--Source=`) | File | Table replaced | Notes |
|---|---|---|---|
| `CmsPublicEnrollment` | Medicare FFS Public Provider Enrollment | `provider_medicare_enrollment` | Mapped: NPI, `ENRLMT_ID` (required), provider type code and description, `STATE_CD` (not two letters: null, counted `state_invalid`). Names never read. One row per provider x enrollment ID |
| `CmsOrderReferring` | Order and Referring | `provider_order_referring` | `PARTB, DME, HHA, PMD, HOSPICE` Y/N; blank is stored false and counted (`blank_flag`); another value rejects the row. A repeated NPI is the union of its categories |
| `CmsOptOut` | Opt-Out Affidavits | `provider_opt_out` | Mapped: NPI (required), specialty, effective date (required), end date. Name and address columns cannot be read. An end before the effective date is kept and counted |
| `CmsOtpProviders` | Opioid Treatment Program Providers (data.cms.gov) | `provider_otp_enrollment` | Mapped: NPI, Medicare ID effective date. **The NPI cell can hold several NPIs separated by spaces** (57 of 1,574 rows in the 2026-10-05 file, up to 18): each valid 10 digit token is its own stage row, a bad token is counted (`invalid_npi_token`), a row with no valid NPI or no date is rejected. One row per provider with the **earliest** date of its rows (12 NPIs have more than one date; earliest is read as "enrolled since"). Name, address and phone columns cannot be read. File name must start with `CmsOtpProviders` for `refresh-all` |
| `CmsMipsClinician` | Clinician Public Reporting: Overall MIPS Performance (Provider Data Catalog `a174-a962`) | `provider_mips_score` | Needs `--DataYear` (the file has no year). One row per NPI, source and organization PAC ID (up to 14 rows per NPI in the PY 2024 file). Scores 0 to 100; empty or out of range is null (`score_unreadable`). Names and facility-based scoring columns cannot be read. File name must start with `CmsMipsClinician` for `refresh-all` |
| `GsaSamExclusions` | SAM.gov Exclusions public extract (`SAM_Exclusions_Public_Extract_V2_*.CSV`, daily; the zip inside is downloadable without a key from the SAM file API) | `provider_sam_exclusion` | Plan X4.1. Exact NPI only: a blank or all-zero NPI (`0000000000` is on 12,454 rows of the real file) is counted `no_npi` and not staged, so Unmatched means "an NPI NPPES does not have". One row per provider and SAM number; `Indefinite` becomes a null termination date plus `IsIndefinite`. Names, addresses, UEI, CAGE, comments and cross-references cannot be read. Change events: listed and no longer listed. File name must start with `GsaSamExclusions` for `refresh-all` (rename the extract) |
| `StateMedicaidExclusion` (26) | State Medicaid exclusion lists: `StateMedicaidNySource` (tab separated), `StateMedicaidAzSource`, `StateMedicaidIaSource`, `StateMedicaidMaSource`, `StateMedicaidMdSource` (CSV; convert an XLSX download to CSV first) | `provider_state_medicaid_exclusion` | Plan X4.2, abstract base `StateMedicaidSource`. Each state replaces only its own rows (`DELETE WHERE state_code`), so one shared kind works. A cell may hold several NPIs: it is split on `;`, `,`, `/` and whitespace and only distinct 10-digit, non-all-zero tokens are kept; rows with none are counted `no_npi` and not staged, other tokens `npi_token_unusable` (never stored or logged). Permanent/Indefinite/N/A end dates become a null end date. Because the kind is shared there are **no change events**. The unmatched-spike check does run: for this kind `OpsChecks.SpikeQuery` compares only runs with the same `source_url`, so one state's file is never compared with another's. File name must start with `StateMedicaidNy`, `StateMedicaidAz`, `StateMedicaidIa`, `StateMedicaidMa` or `StateMedicaidMd` for `refresh-all` |
| `CmsFacilityEnrollment` | CMS facility enrollment files (Hospital, SNF, HHA, Hospice, RHC, FQHC), data.cms.gov | `facility_enrollment` | **One file per run**; the facility type of a row comes from its `PROVIDER TYPE TEXT`, and the run replaces the rows of the types the file contains. Not keyed by NPI. CCN: a digits-only value of 4 or 5 characters is padded to six (`ccn_padded`), anything else kept as published. PAC IDs padded to ten digits. Header differs per type, so only six identifying columns are required. Address and telephone cannot be read. File name must start with `CmsFacilityEnrollment` for `refresh-all`, which loads every new file of the family |
| `CmsFacilityOwners` | CMS facility All Owners files (same six types) | `facility_owner` | **One file per run, load the enrollments first**: the type comes from the enrollment, a row without one is skipped (`owner_without_enrollment`). Replaces the owners of the types in the file. Owner address columns and the owner's DBA name are in the header contract but unreadable. A row with no name is kept with a null name (`owner_without_name`); a percentage outside 0 to 100 is null (`percent_unreadable`); the SSN guard rejected one title in the real SNF file. File name must start with `CmsFacilityOwners` |
| `CmsHospitalCostReport` | CMS Hospital Provider Cost Report public use file (yearly, `data.cms.gov`; executive phase 1 G6) | `hospital_cost_report` | **Needs `--DataYear`** (the file does not say its year and the fiscal years inside it differ; `refresh-all` reads `_2024` from the name). One report per CCN: latest fiscal year end, then longest period. The hospital name and address are never read; `NA` rural flag is null. Profile: `docs/profile-cms-hospital-cost-report.md` |
| `CmsPbjNurseStaffing` | CMS Payroll Based Journal daily nurse staffing (quarterly, about 240 MB, 1.3 M rows; G6) | `nursing_home_staffing` | **Daily rows are never stored**: the mapper keeps per-CCN, per-quarter totals in `SourceStats` state and `Complete` writes one stage row each (14.5 k rows from 1.3 M). The merge replaces the quarters in the file and keeps the latest four. `AcceptsSeveralFiles`: name files `CmsPbjNurseStaffing_2026Q2.csv`, loaded oldest first. A repeated day is ignored (`duplicate_days_ignored`). Profile: `docs/profile-cms-pbj.md` |
| `CmsNursingHomeProviderInfo` | CMS Care Compare nursing home Provider Information (provider-data `4pq5-n9py`, monthly; G6) | `nursing_home_profile` | Snapshot replace, one row per CCN (latest processing date wins). A star rating outside 1 to 5 is null. Name, address, telephone, inspections and fines are never read. Profile: `docs/profile-cms-nh-provider-info.md` |
| `CmsTaxonomyCrosswalk` | Medicare Provider and Supplier Taxonomy Crosswalk (data.cms.gov) | `medicare_specialty_taxonomy` | Not NPI-keyed. Footnote markers on specialty codes (`A0[7]`) are stripped, taxonomy codes trimmed (trailing NBSPs), rows without a taxonomy skipped (`no_taxonomy`), a repeated specialty and taxonomy pair keeps its first type description. Verified on the real August 2026 file: 566 rows, 557 stored, 0 rejected |
| `CmsRevoked` | Revoked Medicare providers | `provider_revocation` | **Layout unconfirmed** (plan E4.0): column names are a best guess with aliases, only the NPI is required, everything else is null when the file lacks it |
| `CmsPendingPhysician`, `CmsPendingNonPhysician` | CMS Pending Initial Logging and Tracking, Physicians / Non-Physicians (`NPI,LAST_NAME,FIRST_NAME`, 4,679 and 7,592 rows on 2026-10-11, twice-weekly) | `provider_medicare_pending` | Plan W5. Two kinds (42, 44) so each file has its own change-event baseline; each file replaces only the rows of its own category. Only the NPI is mapped (names cannot be read; the files hold no date or status). A row without a valid NPI is rejected. Events `PendingEnrollmentAdded` / `PendingEnrollmentCleared` per file. A header-only file stages no category, so it clears nothing. Header **verified against the real files** |
| `CmsRevalidationDue` | CMS Revalidation Due Date List, `revalidation_base.csv` (2,961,444 rows, 282,034 with a due date) | `provider_revalidation_due` | Plan W5. Only rows with a due date and a valid NPI are kept (`no_due_date` 2,679,410 and `no_npi` 25 are skipped and counted); one row per provider and enrollment id (the earliest date wins; the id is not unique across NPIs). Only enrollment id, NPI and due date are mapped. `MM/DD/YYYY`; dates already past (2023 to 2025: 182,669 rows) are kept as published. No change events. Header **verified against the real file** |
| `CmsDmeSuppliers` | CMS Medical Equipment Suppliers (`Medical-Equipment-Suppliers.csv`, provider data catalog `ct36-nrcq`; 56,962 rows) | `medical_equipment_supplier`, `medical_equipment_supplier_category` | Plan W5. **No NPI in the file**, so `MatchTable` is null and nothing is linked to a provider. One row per supplier location keyed by CMS `provider_id`, one child row per entry of the pipe-separated supplies list (85 distinct kinds, 705,271 rows; repeated kinds collapse), certified specialties joined with "; ", ZIP+4 cut to five digits, coordinates from the file. `providertypelist`, `practiceaddress2` and the competitive bidding flag are not read. The category join in the merge uses `COLLATE "C"` (non-deterministic collation cannot hash). Header **verified against the real file** |

**Known gap:** all four header contracts are written from CMS's published layouts, not from a profile of real files (needs a download, not yet permitted); they are non-strict like the clinician sources. `CmsRevoked` is the least certain.

### Practice activity sources (plan E5.1)

All three are yearly datasets whose files do not state their year: `RequiresDataYear` is true, so `import --Source=... --DataYear=2023` is required (a run without it stops before creating a run) and the merge reads the year from `import_run.source_data_year`. Latest year only (plan E-D4).

| Source (`--Source=`) | File | Table replaced | Notes |
|---|---|---|---|
| `CmsUtilizationByProvider` | Medicare Physician & Other Practitioners: by Provider | `provider_practice_summary` | Mapped: `Rndrng_NPI, Tot_Benes, Tot_Srvcs, Tot_Mdcr_Pymt_Amt`. A suppressed (empty) count is null (counter `beneficiaries_suppressed`). Counts may be written `15.0`: `SourceRow.Count` rounds them. Names and addresses cannot be read |
| `CmsUtilizationByService` | ...: by Provider and Service (about 9.8 M rows) | `provider_top_service` | **Reduced in the importer**: rows of one NPI are buffered (per-run state in `SourceStats.State`, because the source objects are shared singletons), the services of a code are added across places of service (beneficiaries become null: not additive), and the top ten are staged when the NPI changes. If the file is not sorted by NPI an NPI is staged again later and the merge adds the codes up again and ranks the lot, so the result is the same (counter `service_codes_staged_more_than_once`). A row without a service count is skipped (`services_missing`). Everything that can reject a row is parsed before the previous NPI's rows are emitted, so a rejected row never loses them |
| `CmsPartDByProvider` | Medicare Part D Prescribers: by Provider | `provider_part_d_summary` | Mapped: `PRSCRBR_NPI, Tot_Clms, Tot_Benes` only; opioid and per-drug columns cannot be read (kept out of the first release by the plan) |

| `HrsaHpsa` | HRSA HPSA detail download (CSV), one row per HPSA component | `shortage_area` | Not keyed by NPI (`MatchTable` null). Discipline, designation type, status and rural status are read from columns (`HPSA Discipline Class`, `Designation Type`, `HPSA Status`, `Rural Status`); the merge replaces only the disciplines present in the file. Withdrawn rows (`withdrawn`) and rows with no county (`no_county`) are skipped; a repeated HPSA and county keeps the highest score. Header written from the published layout, unverified |
| `HrsaMuaP` | HRSA `MUA_DET.csv` (CSV, one row per designation component) | `underserved_area` | Plan X7.1. Not keyed by NPI (`MatchTable` null). Header **verified against the real file** (20,133 rows, 2026-10-06). Withdrawn rows (`withdrawn`, 2,886) and rows with no county (`no_county`, 136) are skipped; the designation type code maps `MUA`/`MUP`/`MUA-GE`/`MUP-GE`, anything else rejects the row; the merge keeps one row per MUA/P and county and the broadest geography wins (county, minor civil division, census tract); `Partially Rural` and `Unknown` are null; an unreadable IMU score is null (`score_unreadable`). Real file loads 4,315 rows over 2,884 counties |
| `Hrsa340B` | HRSA OPAIS 340B covered entity export (CSV) | `facility340b_entity` | Plan W8.1. Not keyed by NPI (`MatchTable` null). **Header assumed from the published layout, never checked against a real file** (the export is only reachable through an interactive Blazor page, which is not scripted): `profile --Source=Hrsa340B` first. The Hrsa340BSource aliases the likely names; an unreadable contract pharmacy count is null (`pharmacy_count_unreadable`), a row with no 340B ID or name is rejected |
| `VaFacilities` | `va_facilities.csv` written by `fetch-va` from the VA Lighthouse Facilities API v1 | `va_facility` | Plan W8.2. Not keyed by NPI. `fetch-va` needs a free key in `Va__ApiKey` (never committed, never logged) and pages the API; it was **never run live**, only against a sample shaped like the published schema. A facility with no coordinates is kept (counted `no_coordinates`) but is not on the map or in the 25-mile count |
| `HrsaHealthCenterSites` | HRSA `Health_Center_Service_Delivery_and_LookAlike_Sites.csv` | `health_center_site` | Plan X7.1. Not keyed by NPI and never linked to a person. Header **verified against the real file** (19,350 rows). Key is `BPHC Assigned Number`; `Administrative`-only sites are skipped (`administrative_only`, 1,276); coordinates are the file's own, missing ones stay null (`no_coordinates`); ZIP+4 is cut to 5; the `FQHC Site NPI Number`, Medicare billing and operator columns cannot be read. Real file loads 18,074 sites, 18,009 with coordinates |
| `CmsOpenPaymentsGeneral` / `CmsOpenPaymentsResearch` / `CmsOpenPaymentsOwnership` | CMS Open Payments detail files, latest program year (CSV, needs `--DataYear`) | `provider_industry_payment` | All three have kind 17 and each replaces only its own category. Streamed and reduced in memory to one total per NPI and year (sum of cents, rounded once; unmatched NPIs counted); rows with no NPI are skipped (`no_npi`); a file with several years keeps the latest (`other_program_year`). Only NPI, amount, program year and (general) nature of payment are mapped, so no payer or product can be read. Header names written from the published layouts, the research and ownership NPI columns are the least certain, unverified. Memory: one dictionary entry per NPI and year (general file: about 0.5 M NPIs), not measured |
| `StateBoardTx` / `StateBoardCa` | Texas Medical Board and California DCA public license files (CSV) | `state_license` | Keyed by license, not NPI (`MatchTable` null). Each replaces only its own state. Mapped: number, type, status, issue and expiry dates, the public discipline flag and the board's discipline text; the licensee's name and any other column are unreachable. Rows with an empty number are rejected; an unreadable discipline flag becomes null (`discipline_flag_unreadable`). **Normalization rule (TX and CA, the same for both):** `NpiNormalization.LicenseNumberNormalized` = upper case, letters and digits only, leading zeros of the numeric part dropped (`A 012345` and `a12345` are `A12345`; `0050505` is `50505`; `0` stays `0`); it never joins numbers that differ in letters or in non-zero digits. Header names are guesses from the boards' layouts, unverified; a further state is a new `StateBoardXx` kind and subclass, and its rule is recorded here |
| `StateBoardWa` (28) | Washington State DOH Health Care Provider Credential Data (data.wa.gov `qxh8-f4bd`, CSV, public domain, daily; rename to start with `StateBoardWa` for `refresh-all`) | `state_license` | Plan X5, subclass of `StateBoardSource` like TX and CA. 12 columns, no NPI, no board column (always "Washington State Department of Health"), no discipline text; `ActionTaken` Yes/No is the flag, **Pending is null** (`discipline_flag_unreadable`). Mapped: `CredentialNumber`, `CredentialType`, `Status`, `FirstIssueDate`, `ExpirationDate`, `ActionTaken`; **names, `BirthYear`, `CEDueDate`, `LastIssueDate` are unreadable.** **Normalization rule (WA only):** the 8 digits identify a person, so the key is the two-character profession code before the digits plus the digits (`RN.RN.00174894`, `RN.RN.00174894.MSL`, `RN00174894` are `RN00174894`); a number without the code falls back to the general rule and does not match. Both sides call `NpiNormalization.LicenseNumberNormalized(stateCode, number)`; **any new caller must pass the state.** About 95 s and 765 MB of table and indexes for the full file. Florida (27) is not implemented: sign-in required |
| `CmsPpefReassignment` (55), `CmsPpefPracticeLocation` (56), `CmsPpefSecondarySpecialty` (57), `CmsPpefAdditionalNpi` (58) | The four PPEF sub-files besides Enrollment (`PPEF_Reassignment_Extract_*.csv`, `PPEF_Practice_Location_Extract_*.csv`, `PPEF_Secondary_Specialty_Extract_*.csv`, `PPEF_Additional_NPIs_*.csv`; data.cms.gov, see `docs/profile-cms-ppef.md`) | `medicare_reassignment`, `medicare_enrollment_location`, `medicare_enrollment_specialty`, `medicare_additional_npi` | Plan X2, base class `CmsPpefSource` (`Sources/CmsPpefSources.cs`). Each file is its own source and table, keyed by **enrollment ID** with no foreign key; each run replaces its whole table, duplicate rows are kept once. **Load the Enrollment file (`CmsPublicEnrollment`) from the same release first**: the counter `enrollment_not_in_enrollment_file` counts rows whose enrollment ID is not in it (rows are kept; the real Additional NPIs file has 474). Location: ZIP cut to five digits, a bad state or ZIP is nulled (`state_invalid`, `zip_invalid`); no street address exists in the file. Secondary specialty: a row with no code is rejected. Additional NPIs: a value that is not ten digits is rejected. Real files (Q3 2026): 3,899,791 / 924,055 of 1,086,921 (identical rows collapse, 1 rejected) / 484,637 / 128,435 rows, 136 s / 29 s / 11 s / 5 s. Not shown by the API or website yet. To load one without renaming: `import --Source=CmsPpefReassignment --File=D:\npi\ppef\PPEF_Reassignment_Extract_2026.07.17.csv`; for `refresh-all` name the file `CmsPpefReassignment*.csv` and so on |
| `StateBoardDe` (54) | Delaware Division of Professional Regulation "Professional and Occupational Licensing" (data.delaware.gov `pjnv-eaih`, public domain, daily; export with `rows.csv?accessType=DOWNLOAD` so dates are `MM/dd/yyyy`; rename to start with `StateBoardDe` for `refresh-all`) | `state_license` | Subclass of `StateBoardSource`. All professions are loaded (354,952 rows: 354,719 stored after de-duplication, 0 rejected); non-health rows never match an NPPES license. Board column = `profession_id`. **`disciplinary_action` is deliberately not mapped**: it is `N` on every real row, including 600 Suspended and 427 Revoked, so the flag stays null and `license_status` carries the fact. Names, address, ZIP and `Count` are unreadable. General normalization rule (NPPES writes `C5-0011425` like the file); 721 of 760 sampled real NPPES Delaware license strings (95%) match. |
| `CensusAcs` | ACS 5-year data profile CSV (`geo_type`, `geo_code`, `name`, the seven DP02/DP03/DP05 estimates) written by `fetch-acs` | `area_demographics` | Plan W7.1. Not keyed by NPI (`MatchTable` null). `RequiresDataYear` (`--DataYear` is the last year of the period). Negative Census codes become null; margins of error are not kept. Triggers `AreaSupply.Recompute`. |
| `CensusCbsaDelineation` | Census / OMB CBSA delineation "List 1", **saved as CSV with the two title lines removed** | `county_cbsa` | Plan W7.1. Not keyed by NPI. The importer reads CSV only. Verified against the sample derived from the real July 2023 xlsx; the real file was not run through the importer. |
| `BlsOews` | BLS OEWS May estimates by area, saved as CSV | `occupation_wage` | Plan W7.3. Not keyed by NPI. `RequiresDataYear`. Metro and nonmetro areas, SOC groups 29 and 31, cross-industry rows; suppressed (`*`, `**`, `~`) and capped (`#`) figures are null. **The header was written from the published layout and never checked against the real file (bls.gov answered 403 from the build VM): profile the real file first.** |
| `CensusZctaCounty` | Census 2020 ZCTA-to-county relationship file (pipe delimited) | `zip_county` | Not keyed by NPI (`MatchTable` null). Reduced in the importer to one county per ZCTA: the largest land-area overlap, ties to the lower FIPS (`AreaShare` is that overlap / the ZCTA's land area). Rows with no ZCTA are skipped (`no_zcta`). Header written from the 2020 layout, unverified |

**`NullrefGeolocation` is not a snapshot source** and has no file: `import --Source=NullrefGeolocation` (`ZipGeoImporter`) resolves the distinct practice ZIPs of `provider` that are not in `zip_geo` yet, plus unresolved ones older than 90 days, through `IZipGeolocationService` in batches of 500 (`--BatchSize`), and upserts `zip_geo`. A ZIP the gateway does not know is stored unresolved (counted in `Rejected`); a ZIP it could not answer for (down, timeout) is **not** stored, is written as an `import_run_error` and makes the exit code 5, so the next run retries it. `--RefreshAll=true` re-resolves every ZIP; `--Limit=N`, `--DryRun=true` (lists the candidate count, calls nothing). Run it after each NPPES import. Unverified: no real gateway was reachable, so only a fake gateway and stubbed HTTP are tested.

**Known gap:** the three header contracts are written from CMS's published layouts, not profiled on real files (no download permitted yet), and the full-scale behavior (9.8 M rows through the by-service reducer, merge timing) is untested.

`CounterQueries` (new optional member of `ISnapshotImportSource`) are `SELECT` statements that run on the staged data before the merge; their numbers go to the run's `Message` ("Counters: ...") and the result. `CmsClinicians` uses them to count NPIs whose rows disagree on school, year, specialty or PAC ID.

**Known gap:** the three header contracts are written from CMS's published layout, not from a profile of the real files (needs a download, not yet permitted). They are non-strict (`AllowUnknown`, every non-key column optional) so a CMS rename degrades to empty values instead of a failed run; run `profile --Source=...` on the real files and tighten `Expected` before relying on fill rates.

**Deliberate deviations, do not fix back:**
- NPPES keeps its own pipeline (`NppesImporter`, hash merge, byte-offset resume). `NppesSource` only describes it. Rewriting 9.5M-row merge SQL onto the snapshot path would change a behavior the plan says must stay unchanged, and a snapshot replace is the wrong shape for the spine.
- Stage tables for enrichment sources are created by the importer from `StageTable` definitions, not by `Scripts/Always/030_stage_tables.sql`, so the staging shape is defined once, next to the `COPY` list.
- The SSN guard covers free text only (`SourceRow.Text`); the plan's pattern would reject every ZIP+4 written without a hyphen.
- `--Source` uses the repo's `--Name=value` syntax (the standard configuration also accepts `--Source value`).

## Geolocation client (plan E6.0)

`Nullref.Geolocation.ApiGateway.ApiClient` 2026.914.1757 (exact pin; a newer 2026.927.515 is in the feed, upgrade on purpose). Facts read from the package:
- `ILocationClient` / `LocationClient(string baseUrl, HttpClient)`; no DI helper (one dependency, `System.ComponentModel.Annotations`). Registered by `GeolocationRegistration.AddZipGeolocation` (Infrastructure).
- Methods (all with `CancellationToken` overloads): `ZipAsync(term)` -> `ZipInfo {Id, Name, City, State, Latitude, Longitude, Country}` (404 when unknown), `CoordinatesAsync`, `CityStateAsync`, `ValidateAsync(zip)`, `StateAsync`, `StatesAsync`, `LookupAsync`, `RadiusAsync(lat, lon, miles)`.
- **No batch call and no county FIPS.** `ZipGeolocationService` fans out one `ZipAsync` per distinct ZIP (bounded by `Geolocation:MaxConcurrency`) and county comes from the Census ZCTA file (`CensusZctaCounty`, kind 20) for county only.
- Config section `Geolocation` (`BaseUrl`, `TimeoutSeconds`, `MaxConcurrency`, `MaxAttempts`); empty `BaseUrl` = not configured, lookups report `Unavailable`. No secrets.
- Not verified here: the real gateway was not reachable, so only stubbed HTTP responses are tested.

## Commands

```
dotnet run -c Release --project Nullref.NpiData.Import -- profile --File=<csv> [--Limit=N]
dotnet run -c Release --project Nullref.NpiData.Import -- import  --File=<csv> [--Limit=N] [--DryRun=true]
                                                                [--BatchSize=50000]
                                                                [--StartOffset=N --StartRow=N --MaxSeconds=N] [--Skip=N]
```

`File` (the NPPES CSV) and `TaxonomyFile` (the NUCC CSV) are normal settings: `appsettings.json` leaves them empty,
the gitignored `appsettings.development.json` holds the local paths (Debug builds), and `--File=<csv>` /
`--TaxonomyFile=<csv>` on the command line (or `File` / `TaxonomyFile` environment variables) override them, so
`--File` is optional when the setting is filled in.

The connection string is `ConnectionStrings__Default`. The database must already be migrated (`rebuild-db.bat`
for a local one). `import` prints `ROWS=... INSERTED=... UPDATED=... UNCHANGED=... REJECTED=...` and then either `DONE`
or `NEXT_OFFSET=<n> NEXT_ROW=<n>`; pass those as `--StartOffset` and `--StartRow` to resume. Offsets are always at a
record boundary. `--Skip=N` instead skips the first N data records by count (they are still parsed to find the record
boundaries, so 1,000,000 records take a minute or so, but nothing is mapped or written; row numbers stay absolute, the mass-change
guard is not re-run). The batch files take it as `import-all.bat nppes --skip:1000000`. `--MaxSeconds` ends the run after the batch in progress, for hosts that limit one command's run time.
Exit codes: 0 ok, 1 failure, 2 usage, 3 the file is not an NPPES file (header mismatch).

## Weekly update (`update`)

```
update-npi.bat                      (repo root; same as: dotnet run -c Release --project Nullref.NpiData.Import -- update)
update-npi.bat --DryRun=true        plan only: print what would be applied, download nothing
update-npi.bat --AllowFull=true     if the weekly files cannot reach back to the data held, load the monthly FULL file first
update-npi.bat --Since=yyyyMMdd     treat the database as current through that date (when the import history is not there)
                                    --SkipDeactivation=true --ForceDeactivation=true --KeepFiles=true --WorkDirectory=<path> --PageUrl=<url>
schedule-weekly-update.bat          registers a Windows scheduled task: Mondays 09:00, output appended to update-npi.log
```

What a run does:

1. Reads `https://download.cms.gov/nppes/NPI_Files.html` and finds the sections by their headings: *Weekly Incremental NPI
   Files Version n*, *Monthly NPI Deactivation File Version n*, *Monthly NPPES Downloadable File Version n*. The highest
   version wins, so V.3 is picked up without a code change. Dates come from the file names (`MMDDYY`).
2. **Data held through** = the latest end date among successful, complete runs named `npidata_pfile_YYYYMMDD-YYYYMMDD.csv`
   (the full file and every weekly file carry their range in that name). A failed or "Stopped early" run does not count.
3. Applies every weekly file newer than that, **oldest first**, through the normal importer (a weekly file has the same 330
   columns; a deactivation is a row with a deactivation date; unchanged rows are skipped by hash). It stops at the first failure,
   so a week is never skipped; the next run repeats it.
4. Applies the deactivation report when its date is newer than the last one applied (`import_run.file_name` =
   `NPPES Deactivated NPI Report yyyyMMdd.xlsx`). An NPI in the database gets `deactivation_date` only if it is empty or older and the
   provider was not reactivated on or after that date; nothing else in the row changes. An NPI the database has never seen is
   inserted as a deactivated-only row (NPI + date), as the full file stores it.
5. Weekly files stay on the CMS page for only a few weeks. If the first one after the data held starts later than the next day (or two
   offered weeks leave a hole), the run **stops with exit code 4** instead of skipping changes. `--AllowFull=true` then downloads the
   monthly full file (needs about 14 GB free in `--WorkDirectory`, default `%TEMP%\nppes-updates`) and imports it, after which the
   weekly files continue from it. Downloaded files are deleted after use unless `--KeepFiles=true`.

Exit codes: 0 ok / already up to date, 1 failed, 2 usage, 3 CMS changed the page, file names, header or report layout, 4 gap (see 5).

**Deliberate deviation, do not fix back:** the deactivation report is recorded as an `import_run` with `FileKind = NppesWeekly` and the
`.xlsx` name, not a new enum value, because a new `ImportFileKindConstants` member would change the check constraint (a migration), the
OpenAPI contract, the generated website types and the ApiClient. The updater tells the two apart by file name. If you ever want a
`NppesDeactivation` kind, add it in one commit with all of those.

**NPPES side files (plan X1).** After the main file, `ImportWeekly` and `ImportFull` run `ImportSideFiles`: the `pl_`, `othername_` and `endpoint_` files in the same zip (found by the `SideFileName` regex in `NppesUpdater.ExtractSideFiles`) go through the normal importer as sources `NppesPracticeLocation`, `NppesOtherName` and `NppesEndpoint` (`Sources/NppesSideFileSources.cs`, SQL `nppes-*.sql`). They are not in `refresh-all`. A monthly file (`_20050523-YYYYMMDD`, `NppesSideFile.IsWeekly`) replaces all rows; a weekly one only the rows of the NPIs it lists, through `ISnapshotImportSource.ReplacesOnlyListedProviders` and the merge parameter `@partial`. A failed side file does not undo the main import: the run prints `SIDE_FILES_FAILED=` and exits 1. Fax, the endpoint's affiliation address and content columns are unmapped. See `docs/profile-nppes-side-files.md`.

The command is the first argument without a dash (`update`, `import --File=...`) and wins over a `"Command"` setting in
`appsettings.development.json`; `--Command=x` also works.

## Scheduling (`refresh-all`, plan E9)

```
dotnet run -c Release --project Nullref.NpiData.Import -- refresh-all --Directory=<drop folder> [--DataYear=yyyy] [--DryRun=true]
```

`refresh-all` does **not download anything**. Put the source files in one folder; each is matched to a source by the usual header check, and the plan runs them in dependency order (NPPES first, then the sources that match on NPI, geolocation last). A file is skipped when a succeeded `import_run` already exists for the same file kind, file name and size ("already loaded"). The data year is read from the file name (`_2023`, `_2024`, ...) for sources that need one. `--DryRun` prints the plan only. **Load one file (or a few) on demand:** `--Only=StateBoardDe` (comma separated, names as in `sources`; an unknown name exits 2) plans just those sources and skips the ZIP location fill; `--Force=true` reloads a file even when the same name and size already loaded. Example: `refresh-all --Directory=D:\npi --Only=StateBoardDe,OigLeie --Force=true`. A source with `AcceptsSeveralFiles` (`CmsFacilityEnrollment`, `CmsFacilityOwners`) loads every new file whose name starts with its prefix, one run per file; the enrollment files run before the owner files.

| Source | Cadence |
|---|---|
| NPPES full file | monthly (weekly files via `update`) |
| OIG LEIE, Medicare enrollment, CMS clinicians and facilities | monthly |
| HRSA HPSA | weekly |
| CMS utilization, Part D, Open Payments | yearly |
| ZIP geolocation cache fill | after each NPPES import |
| State boards (TX, CA) | monthly |

Documented monthly job: drop the new files into the folder, run `refresh-all`, check the run table on the About page. Not run against real files.

## Conventions

**Deliberate deviation, do not fix back:** the importer writes with Npgsql binary `COPY` and set-based SQL, not EF
`SaveChanges` or the service layer, because the file has about 9.5 million providers. EF is used only for
`import_run` and `import_run_error`. Column names for `COPY` are hand-written in `StageColumns` and a test compares them
with the EF model, so an entity change that is not mirrored fails a test.

- NPPES Provider Sex Code `U` maps to Unknown (the full file has about 1,420 such rows; before the fix they were rejected). Matched-share estimates for every side file: `docs/profile-full-nppes-matching.md`.
- A row that cannot be imported (bad NPI, bad date, bad entity or sex code, wrong column count) is **rejected and
  counted**, never fatal. The first 1,000 per run are kept in `import_run_error`.
- A NPI that appears twice in one batch: the later row wins, the earlier is counted as rejected.
- Values longer than their column are cut and counted (`profile` shows the counts per column).
- Unchanged rows (same `source_hash`) are not written at all, so `provider.last_import_run_id` is the last run that
  *changed* the row, not the last run that saw it.
- Never run the migration runner while an import is running (it recreates `stage.*`).
- `provider.npi` uses the non-deterministic `ci_collation`, which PostgreSQL cannot hash-join. The merge SQL joins
  batch tables under `COLLATE "C"` and touches `public.provider` only through the unique `npi` index. See `BatchMerger`.

## Run counts

When a run succeeds, `NppesImporter` stores `TotalProviders`, `IndividualCount` and `OrganizationCount` on the `ImportRun` (one `count(*) FILTER` query in `BatchMerger.CountProviders`) before marking it Succeeded. The home page reads them.

## Tests

`Nullref.NpiData.Import.Tests`: unit tests need nothing. The PostgreSQL tests are skipped unless
`NPI_TEST_CONNECTION` points at a migrated **scratch** database (they empty the provider tables).

## Known gaps / verification status

- `update` was run end to end against the live CMS files on a scratch PostgreSQL 16: two weekly files (34k rows each) and the
  deactivation report (355,330 rows, 26 s) applied, a second run did nothing, `--ForceDeactivation` changed nothing, `--Since=20260510`
  stopped with exit code 4. **The `--AllowFull` path (1.1 GB download, 11 GB unpack, full import) has not been run**, only planned with
  `--DryRun`. The scheduled task registration (`schedule-weekly-update.bat`) was written but not run (the build VM is Linux).

- Verified on the first 300,000 rows of the real May 2026 file (`profile`: 0 rejects, 0 truncations; `import` into
  PostgreSQL 16.15: 300,000 inserted in 49 s, repeat run 300,000 unchanged in 24 s, Release build, `fsync=off` scratch
  database). **The full 9,551,447 row load has NOT been run yet**: the development sandbox had under 1 GB of disk,
  so it was not possible to load the complete file there. Run it on a real machine, record the time here, and check
  `SELECT count(*) FROM provider` equals the file's row count minus rejects (step 5 "done when").
- `import-taxonomy --TaxonomyFile=nucc_taxonomy_NNN.csv` (or the `TaxonomyFile` setting) (download from https://nucc.org, "Code Set" > CSV). Columns are found by name, so
  added NUCC columns do not matter; `Code` and `Classification` are required, `Display Name` falls back to
  `Classification - Specialization`. The version is read from the file name (`..._250.csv`) and stored in the run's `Message`.
  Codes missing from a newer file are kept. **Tested only on a hand-made sample**: the real NUCC file could not be
  downloaded in the development sandbox. Run it once on the real file and check `Rejected` is 0.

- **Real-file check, HRSA HPSA and OIG LEIE (2026-10-04):** the HRSA file's header ends with a comma (66 names, 65 values per row), which rejected every row; `SourceHeader` now ignores trailing empty header names (`ColumnCount` vs `FileColumnCount`, `AcceptsRowLength`). HRSA's separate `HPSA Discipline Class` file per discipline was not downloaded: only the primary-care file was seen. Designation types in the real file include more kinds than the three we map (rural health clinics, FQHCs, correctional, tribal), all mapped to Facility.

## Operations: alerts and `check-health` (plan W1)

- `Program.Main` raises an `ImportFailed` alert when `import`, `import-taxonomy`, `update` or `refresh-all` fails (exit code other than 0 or 2, or an exception). The alert text is the command name plus an exit code, a layout message or an exception type: never provider data.
- After a snapshot source loads (`import --Source=...` and `refresh-all`), `OpsChecks.CheckUnmatchedSpike` compares its `unmatched` count with the previous succeeded run and alerts when it is more than 3x higher and at least 100 (`UnmatchedSpike`); for `StateMedicaidExclusion` it compares only runs with the same source URL (`SpikeQuery`): the usual sign that a publisher changed a layout.
- `check-health` prints each monitored source's freshness (`SourceCadence`) and the free space of each `Ops:DiskPaths` folder (default `D:\npi`; folders that do not exist here are skipped), alerts for a source that just went stale (then weekly) and for a disk under `Ops:DiskMinFreePercent` (15). Exit code 7 when something needs attention. `check-health.bat` (repo root) runs it. The server's own checks are `deploy/backup.sh`, `restore-test.sh` and `check-disk.sh`.
- Logs: Serilog console plus rolling file `logs/import-.log`, 30 days. No client IP ever appears in an import log.
- Alerts go to `Ops:WebhookUrl` (a Slack-style `{"text": ...}` webhook; empty means log only). A failed send is logged and never fails the run. The URL is never logged.

## `suppress` (plan W2.2, operator only)

`suppress --Npi=<npi> --Practice=true --Mailing=true --Reason="<why>" --ReviewedBy="<who>"` sets (or, run again, updates) the provider's `ProviderDisplaySuppression`; `--Remove=true` deletes it. The options use the usual `--Name=value` syntax (a bare `--Practice` would swallow the next argument as its value). Exit codes: 0 ok, 2 invalid (bad NPI, no address chosen, missing or over-long reason or reviewer), 4 NPI not in `provider`. The output names the NPI and the flags only, never a name, an address or the reason. `SuppressCommand` is testable on its own (`SuppressCommandTests`). `suppress` is not an alerting command. No source import touches this table, so a suppression survives re-imports; the `import --Source=...` snapshot-replace deletes only its own source's tables.

## Change events (plan W3.2)

`ChangeDetection` (NPPES, deactivation report) and `SnapshotChangeDetection` (exclusions, revocations, opt-outs) hold the SQL; both run **inside the transaction that applies the change**. Rules worth knowing:

- **Baseline.** The first finished full NPPES load writes no events (`ChangeBaseline.HasFinishedFullLoad`: a succeeded `NppesFull` run with no message exists besides this one). A first load done in `--Limit` / `--MaxSeconds` slices writes none in any slice (a slice carries a message); the first load after the last slice does. A snapshot source writes none on its first load (`HasPreviousLoad`) and none on a `--Limit` run.
- **NPPES.** In `BatchMerger.Merge`, after `batch_changed` is built and before the update, `NppesDiffSql` builds `batch_diff` for the changed providers and one statement per field group writes its event; `NppesNewProviderSql` runs after the insert. NPPES runs in per-batch transactions, so a whole run cannot be rolled back; an event can still never exist without its change. The deactivation report writes `Deactivated` for providers it deactivates and for the deactivated-only rows it inserts.
- **Mass-change guard.** A snapshot run that would write more than 5% of its matched providers' worth of events (and more than `MassChangeFloor`, 100 by default so a tiny source is not refused over one change) **fails before commit**: the events and the snapshot roll back and the run is marked Failed. Pass `--AcceptMassChange=true` when the change is real. (The plan's flag is `--accept-mass-change`; the importer's syntax is `--Name=value`, so the name follows it.) NPPES has its own guard, below, because its chunks commit one by one.

## Unchanged rows are not sent (`BatchMerger.FilterUnchanged`)

Before a batch is staged, `NppesImporter` asks the database for `npi, source_hash` of the batch's NPIs (`WHERE npi = ANY(@npis)`, the query the mass-change guard already uses) and sends through `COPY` only the rows that are new or whose hash differs. The hash is computed in the importer by `SourceHasher`, the value the merge compares, so the result equals the server-side comparison; skipped rows are counted as `Unchanged`. A batch with nothing to send skips the merge completely. If the check fails with a database error it logs a warning and sends whole batches for the rest of the run. `--SkipUnchanged=false` turns it off. All import commands share one 5-minute command timeout (`ImportDb.CommandTimeoutSeconds`, also written into the connection string at startup). Tests: `ChangeEventTests.Reload_*`. Not measured at 9.5 M rows.

## NPPES mass-change guard (`NppesMassChangeGuard`)
NPPES commits 50,000-row batches, each its own transaction, so a rollback is not possible; the guard therefore acts **before the first batch is written**, and only when a finished full load exists as a baseline (the first load checks nothing). A refusal throws `MassChangeException`, the run is recorded Failed with the reason and `Nothing was changed`, and `--AcceptMassChange=true` lets one run through. `update` passes the flag on to the weekly file, the full file and the deactivation report.
- **Monthly full file, size:** under 80% of the largest full file ever loaded is refused (a cut-off download).
- **Monthly full file, sample:** 20 places spread over the file are read (500 rows each), hashed with the importer's own mapper and compared with the stored `source_hash`; more than 25% different (with at least `MassChangeFloor`, default 1,000, providers already stored in the sample) is refused (a changed layout or encoding would rewrite every row). A sample point that cannot be read is skipped, never counted as a change. A resumed slice (`--StartOffset`) is not re-checked.
- **Weekly file, size:** over 10% of a full file is refused (a full file in disguise).
- **Deactivation report:** `DeactivationApplier` stops once it has deactivated more than 2% of the registry (and at least 1,000). Batches already applied stay applied (each is its own transaction); the message says how many.
`Preflight` is `internal` because `NppesRowMapper` is. Tests: `NppesMassChangeGuardTests`, `DeactivationApplierTests`.

## Source cadences
`SourceCadence` in `appsettings.json` (here and in `RestApi`, **kept identical**; `SourceCadenceConfigTests` fails when they differ or when a source in `SourceRegistry` has no entry) sets how often each source is expected to load. `check-health` and `/api/health` report a source older than its cadence as Stale and one never loaded as Missing, so a fresh install reads Degraded until each source has loaded once. Adding a source means adding its cadence in both files.
- **Pruning.** `ChangePruning.Prune` deletes events older than 24 months after each finished NPPES run, 50,000 rows at a time.
- **Strings compare under `"C"`** (a case-only edit is a change) and `message` is compared with `COLLATE "C"` too: the `ci_collation` columns refuse `LIKE` (`nondeterministic collations are not supported for LIKE`, found by the tests).
- Tests: `ChangeEventTests` (NPPES), `SnapshotChangeTests` (snapshots, guard, rollback), all on a real PostgreSQL. The test `Reset` helpers delete `provider_change` first.

## Area data (plan W7)

- `fetch-acs --DataYear=yyyy` writes `acs_<year>.csv` from the Census API (`AcsFetcher`, two requests: counties and ZCTAs). It needs a free key in `Census__ApiKey` (never committed, never logged). Variables: DP05_0001E, DP05_0018E, DP05_0024PE, DP03_0062E, DP03_0099PE, DP02_0072PE, DP02_0114PE (checked against the 2023 variable list; **not run against the live API**, no key was available).
- `recompute-supply` runs `AreaSupply.Recompute`: counts active individual providers per county (practice ZIP to `zip_county`) and taxonomy group (`TaxonomyGroups`, primary taxonomy only) and divides by the ACS population. The table is replaced in one transaction. It also runs after every finished NPPES import and after a `CensusAcs` or `CensusZctaCounty` snapshot, so the three inputs can load in any order.
- The classification to taxonomy group and SOC maps are C# (`Domain.Types/TaxonomyGroups.cs`, `TaxonomyOccupations.cs`), not CSV files as the plan said: they are code-reviewed and tested for coverage against the NUCC list (deviation, do not fix back).
- In `refresh-all` order: ZIP to county, CBSA, ACS, OEWS, then the rest.
- Tests: `Sources/AreaDataSourcesTests.cs` (the three sources and the supply recompute on a real PostgreSQL), `AreaMapsTests.cs`.

## Executive phase 1 computed tables (G1)

- `BillingOrganizations.Recompute` replaces `provider_billing_organization` in one transaction (temp tables `enr` and `pair`, `COLLATE "C"` on the enrollment ID joins). It returns a `Result` with the reassignments read, the rows kept and the rows dropped by reason (unknown individual enrollment, unknown receiving enrollment, giver is an organization, receiver is an individual, repeated pair); the importers log it and `recompute-billing-orgs` prints it. **Billing is not employment.**
- `MarketSupplyCompute.Recompute` replaces `market_supply`: active individuals by the county of the practice ZIP and the primary taxonomy code, raw graduation bands and the 90 and 365 day windows counted from the `now` the caller passes (a fixed clock in tests), and the billing count from `provider_billing_organization`, so billing runs first. `recompute-market` runs it alone.
- `RegistrationMonths.Recompute` replaces `registration_month` (120 months, deactivated NPIs included); it runs with `recompute-landing`.
- `ProviderSignals.Recompute` (executive release V1.4) replaces `provider_signal`, one row per active individual with at least one signal: distinct license states (`state_license`, matched to the provider's `provider_taxonomy` licenses on the normalized number), the latest issue date and state of a license outside the practice state, billing organizations (`provider_billing_organization`), the largest group (`provider_group_affiliation`), and the Medicare volume percentile (`provider_practice_summary` services within primary taxonomy and practice state, only for groups of 5 or more, 0 to 99). Temp tables `sig_base`, `lic_match`, `sig_pct`; license matching runs per state in batches of 5,000 taxonomy rows. `recompute-signals` runs it (prints `SIGNAL_ROWS=`); it is hooked into `DerivedTables.RecomputeBillingAndMarket` and `SnapshotImporter` after `CmsClinicians`, `CmsUtilizationByProvider` and the state board loads. Run time at full scale: **not measured**. Signals are dated facts, never predictions.
- `DerivedTables` is the one place that calls them after a load: billing organizations and the market table after a full `CmsPpefReassignment` or `CmsPublicEnrollment` load, the market table after a full `CmsClinicians` or `CensusZctaCounty` load, and billing, market and registrations after every NPPES load. A `--Limit` slice never refreshes them.
- Tests: `ExecutiveTablesTests` (a scenario on a real PostgreSQL: resolved and dropped reassignments, bands across a year boundary with a fixed clock, the 90 and 365 day windows, deactivated NPIs counted in registrations only, idempotent replace).
- Run times at full scale: **not measured** (no full database in the build environment). Measure with `recompute-billing-orgs`, `recompute-market` and `recompute-landing`, and record them here.

## Landing pages (plan W9)

- `LandingPlaces.Recompute(connection, runId, now, ct)` replaces `landing_city` and `landing_specialty_area` in one transaction (temp tables `zip_one` and `prov`, `CommandTimeout = 0`, `COLLATE "C"` for the bulk SQL because the string columns are non-deterministic). It counts **active individual providers by primary taxonomy** and practice state and city. `BuildPages` is the pure part: slug (`Slugs.Make`), the county split (`LandingRules`) and duplicate slugs inside a state.
- Rows: an empty `city_slug` is a state row; an empty `taxonomy_code` with an empty `city_slug` is the state total. City-level specialty rows exist only from `LandingRules.IndexingThreshold` (5) providers, so the table stays small and every row is a page worth indexing.
- Hooked in after the supply recompute in `NppesImporter` and after a `CensusZctaCounty` load in `SnapshotImporter` (the county of a city comes from `zip_county`). `recompute-landing` runs it alone.
- A ZIP maps to one county for this purpose (the largest `area_share`), so a city that straddles counties is assigned by its practice ZIPs; the split is a heuristic, not a boundary lookup.
- Tests: `LandingPlacesTests` (pure split and slug logic; a PostgreSQL test with the sample file).

## Medicare fee schedule (plan W6)

- Custom importer, like NUCC: `import-fee-schedule --File=<folder or rvuYYx.zip> --DataYear=yyyy [--DryRun] [--SourceUrl=...]` (`FeeSchedule/FeeScheduleImporter.cs`; the option key is `File`, never `Path`, because `configuration["Path"]` returns the PATH environment variable). It reads three files of the CMS release: `PPRRVU*.csv` (relative values), `GPCI*.csv` and `*LOCCO*.csv` (counties in localities), computes every payable code in every locality and replaces the year in `fee_schedule_*` in one transaction; the two newest years are kept. It writes its own `ImportRun` (kind `CmsPhysicianFeeSchedule` 53). Not in `SourceRegistry` and not in `refresh-all` (the release comes once a year, with quarterly updates).
- Pure parts, all unit-tested: `FeeScheduleFiles.ReadRvu` / `ReadGpci`, `FeeScheduleCalculator.Amount` (work GPCI floor, rounding to the cent), `LocalityCountyResolver` (ALL COUNTIES, ALL OTHER COUNTIES, EXCEPT lists, "IN <STATE>" segments, independent cities, the "ORAGNGE" / "DADE" respellings in the CMS text) and `CountyDirectory` (the Census county list embedded as `Data/us-counties.csv`: regenerate it from `Website/public/geo/us-counties.geojson` when that file changes).
- The file's code descriptions are never read. Verified against the real 2026 and 2025 releases: 109 localities, 3,221 counties each in exactly one locality, about 1.14 M rates, about 24 s per year. Amounts were checked against hand calculations of the formula, **not** against the CMS lookup tool.
- Tests: `Sources/FeeScheduleTests.cs` (samples in `Samples/fee-schedule*`, real PostgreSQL for the replace and the previous-year rule).
