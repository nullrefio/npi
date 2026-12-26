# Profile: CMS Opioid Treatment Program Providers (plan X6.1)

Profiled on 2026-10-11 from the file `OPIOID_TREATMENT_PROGRAM_PROVIDERS_10052026.csv` (data.cms.gov, dataset listed 2026-10-06), 195,988 bytes.
The importer was **not** run on this file; the layout below was read from it, and the importer is tested on a small sample with the same header.

## Layout
Header: `NPI, PROVIDER NAME, ADDRESS LINE 1, ADDRESS LINE 2, CITY, STATE, ZIP, MEDICARE ID EFFECTIVE DATE, PHONE`. All values quoted. Dates are `MM/dd/yyyy`.

| Column | Filled | Distinct | Max length |
|---|---|---|---|
| NPI | 1,574 | 1,360 | 197 |
| MEDICARE ID EFFECTIVE DATE | 1,574 | 381 | 10 |
| STATE | 1,574 | 50 | 2 |

## Findings that shaped the importer
- **1,574 rows, 1,392 distinct NPIs.** The `NPI` cell holds **several NPIs separated by spaces** on 57 rows (47 with two, 6 with three, 1 with four, 3 with eighteen). Read naively they fail the 10 digit check, so every token is split out.
- Every token is a 10 digit NPI and every one passes the NPI check digit. No empty NPI and no empty date in this release.
- 12 NPIs appear with more than one effective date (one row per site). The importer keeps the **earliest**, read as "enrolled since"; if CMS means the latest Medicare ID change instead, switch `min` to `max` in `Sources/Sql/cms-otp-providers.sql`.
- Effective dates run from 2014-10-25 to 2026-09-02.
- Names, addresses and phones are not imported (plan X-D6 and principle 4); NPPES has them.

## Not checked
- Matched share against a real NPPES load.
- Whether a program's NPI in the file is its organization NPI or an individual's (the sample suggests organizations).
