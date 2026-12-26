# AGENTS.md

## What this is

Class library with a small deterministic provider fixture for tests. No `Main`, no appsettings.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

`MockNpis` (one named NPI per fixed provider, each with an XML doc describing its shape) and `MockDataSeeder.Seed(context, extraProviders = 0)`: 14 NUCC taxonomies, three import runs (a succeeded NppesFull that the providers point to, a succeeded NUCC run, a failed weekly run with two errors) and the 25 fixed providers. `SeedEnrichment` also seeds county per fixture ZIP and four fixture HRSA designations (`SeedShortageAreas`: Fulton primary care geographic and mental health population, Harris dental, a Dallas facility designation that is never linked; Travis has none). `SeedEnrichment` also seeds Open Payments totals for program year 2024 (SMITH Jane general and research, SMITH John ownership only, JONES Maria none). `SeedStateLicenses` seeds TX board rows for three fixture providers (50505 stored as `0050505`, 70707 with a public action, 11111 inactive with no expiry), none for the other TX licenses ("not found"), and one CA row nobody lists. `SeedEnrichment` adds the CMS clinician fixtures (`MockEnrichment`: three facilities in the lookup, clinician profiles for SMITH Jane, SMITH John, JONES Maria, PATEL Anil and OKAFOR Chidi, their groups and facility affiliations, one affiliation whose CCN is missing from the lookup) the Medicare fixtures (SMITH Jane enrolled in GA and FL and eligible to order Part B and DME, SMITH John with an opt-out in effect until 2099, JONES Maria with an opt-out that ended in 2017, PATEL Anil enrolled in TX and revoked), the practice activity fixtures (data year 2023: SMITH Jane with totals, three top services and Part D; SMITH John with Part D only and a suppressed patient count; PATEL Anil with totals, a suppressed patient count and top service 27447), and the OIG exclusion fixtures (SMITHERS Alan has a current 1128(b)(4) exclusion; BAKER Dana's was reinstated). Every other fixed provider has no CMS data on purpose, to exercise the "absent is not negative" paths. `SeedZipGeo` adds ZIP centers for the distance search (approximate public centroids for every fixed ZIP; 33130 stored as unresolved, 98109 and Marietta 30060 absent on purpose). It adds no import run, so the run-count assertions are unchanged.

## Conventions

Idempotent by natural key (taxonomy code, NPI, import file name). Dates are fixed, not relative to today, so assertions never drift. Only the optional `extraProviders` use a seeded RNG (seed 20260901) and invented `200…` NPIs. **Deliberate deviation:** there is no `MockData.TestHarness`; the importer with `--limit` and the checked-in sample CSV does that job.

## Tests

Used by the service and API tests (`TestBase` seeds a fresh in-memory database per test). Tests refer to a provider only through `MockNpis`, never a literal NPI. The data is invented; none of it is real NPPES data. The real data is for the importer and the live API, the fixtures are for repeatable assertions.

## 340B and VA (plan W8)

`Seed340BAndVa`: three 340B entities (Peachtree General active with its CCN, Houston Rehab ended 2022, an Austin clinic with no CCN) and three VA facilities (Atlanta VAMC within 25 miles of ZIPs 30342 and 30303, Dallas far away, one clinic with no coordinates).

## Landing pages (plan W9)

`SeedLanding`: fixed rows, no recompute. Cities GA atlanta (1200) and decatur (80), TX austin (600) and houston (900), MO springfield-greene-county (300) and springfield-clay-county (60), both split by county. Specialty rows for `207Q00000X` (family medicine), `207RC0000X` (cardiology) and `363LF0000X` (family nurse practitioner, 4 providers, below the threshold), and state totals GA 4000, TX 3500, IL 3, MO 400. The tests count on these numbers.

## Known gaps / verification status

- Not a sample of real shapes at scale: 25 rows cannot show index or trigram behavior (step 11 does that on PostgreSQL).

Fixture health center sites (X7.2): `BPS-FIXTURE-1` (Atlanta 30303, own coordinates), `-2` (Atlanta 30303, no coordinates, so the ZIP centre is used), `-3` (Austin). Fulton County has MUA/P rows `00871`/`00872`, Travis `07401`; Dallas and Harris have none.

Fixture OTP listing (X6): only SmithJohn has a `ProviderOtpEnrollment` (effective 2018-01-15).

Fixture MIPS (X8): SmithJane has an individual and a group score (PY 2024); the group score is a real 0 with null categories.
Fixture SAM exclusions (X4.1): SmithersAlan has the same HHS listing under two SAM numbers (shown once, and also on the OIG list), LeeSam is on SAM only (OPM, indefinite; the only fixture where `IsExcluded` comes from SAM alone), BakerDanaReactivated has an entry whose termination date has passed (listed, not current). `ExclusionStatus=ExcludedOnly` therefore returns SmithersAlan and LeeSam.
Fixture state Medicaid exclusions (X4.2): TaylorAlex has a New York entry and nothing else (the fixture where `IsExcluded` comes from a state list alone), JonesMaria has an Arizona entry whose end date has passed (listed, not current), SmithersAlan has an Iowa "Termination" entry. `ExclusionStatus=ExcludedOnly` therefore returns SmithersAlan, LeeSam and TaylorAlex.
Fixture Washington license (X5): TaylorAlex lists `PT00174894` in NPPES and the board row is `PT.PT.00174894` (Active, expires 2027-01-15), the old/new format match; his earlier fixture number `66666` is gone.
Fixture facility enrollments (X6.2, `SeedFacilityEnrollments`): Peachtree General has an enrollment whose NPI is the loaded General Hospital organization (profile link) and four owners (a 60% holding company, a 40% private equity owner, a director, a nameless manager); Decatur LTAC has one whose NPI is not loaded and one owner, the same holding company (`MockEnrichment.SharedOwnerPacId`, so it has one other enrollment); Houston Rehabilitation has none. The Postgres tests that truncate lookup tables list `facility_enrollment` and `facility_owner` too.
Fixture NPPES side files (X1, `SeedNppesSideFiles`): SmithJane (main address Atlanta GA) lists secondary locations in Austin TX and Seattle WA (so a WA search finds her, with a matched location), GeneralHospital has two additional names (doing business as "GRADY MEMORIAL CAMPUS", former "ATLANTA CITY HOSPITAL") and a DIRECT and an affiliated FHIR endpoint. Tests that count providers by state use `IncludeSecondaryLocations = false` to keep to main addresses.
