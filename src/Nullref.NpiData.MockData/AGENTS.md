# AGENTS.md

## What this is

Class library with a small deterministic provider fixture for tests. No `Main`, no appsettings.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

`MockNpis` (one named NPI per fixed provider, each with an XML doc describing its shape) and `MockDataSeeder.Seed(context, extraProviders = 0)`: 14 NUCC taxonomies, three import runs (a succeeded NppesFull that the providers point to, a succeeded NUCC run, a failed weekly run with two errors) and the 25 fixed providers. `SeedEnrichment` also seeds county per fixture ZIP and four fixture HRSA designations (`SeedShortageAreas`: Fulton primary care geographic and mental health population, Harris dental, a Dallas facility designation that is never linked; Travis has none). `SeedEnrichment` also seeds Open Payments totals for program year 2024 (SMITH Jane general and research, SMITH John ownership only, JONES Maria none). `SeedStateLicenses` seeds TX board rows for three fixture providers (50505 stored as `0050505`, 70707 with a public action, 11111 inactive with no expiry), none for the other TX licences ("not found"), and one CA row nobody lists. `SeedEnrichment` adds the CMS clinician fixtures (`MockEnrichment`: three facilities in the lookup, clinician profiles for SMITH Jane, SMITH John, JONES Maria, PATEL Anil and OKAFOR Chidi, their groups and facility affiliations, one affiliation whose CCN is missing from the lookup) the Medicare fixtures (SMITH Jane enrolled in GA and FL and eligible to order Part B and DME, SMITH John with an opt-out in effect until 2099, JONES Maria with an opt-out that ended in 2017, PATEL Anil enrolled in TX and revoked), the practice activity fixtures (data year 2023: SMITH Jane with totals, three top services and Part D; SMITH John with Part D only and a suppressed patient count; PATEL Anil with totals, a suppressed patient count and top service 27447), and the OIG exclusion fixtures (SMITHERS Alan has a current 1128(b)(4) exclusion; BAKER Dana's was reinstated). Every other fixed provider has no CMS data on purpose, to exercise the "absent is not negative" paths. `SeedZipGeo` adds ZIP centres for the distance search (approximate public centroids for every fixed ZIP; 33130 stored as unresolved, 98109 and Marietta 30060 absent on purpose). It adds no import run, so the run-count assertions are unchanged.

## Conventions

Idempotent by natural key (taxonomy code, NPI, import file name). Dates are fixed, not relative to today, so assertions never drift. Only the optional `extraProviders` use a seeded RNG (seed 20260901) and invented `200…` NPIs. **Deliberate deviation:** there is no `MockData.TestHarness`; the importer with `--limit` and the checked-in sample CSV does that job.

## Tests

Used by the service and API tests (`TestBase` seeds a fresh in-memory database per test). Tests refer to a provider only through `MockNpis`, never a literal NPI. The data is invented; none of it is real NPPES data. The real data is for the importer and the live API, the fixtures are for repeatable assertions.

## Known gaps / verification status

- Not a sample of real shapes at scale: 25 rows cannot show index or trigram behaviour (step 11 does that on PostgreSQL).
