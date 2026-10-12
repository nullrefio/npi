# Profile: state Medicaid exclusion lists (plan X4.0 and X4.2)

Real files downloaded and measured on 2026-10-12 with a script that printed headers and counts only (never rows). XLSX files were saved as CSV from the first sheet for the importer; the numbers below are from
`profile --Source=StateMedicaid<XX>` on those CSVs. Survey of the other states: `docs/state-medicaid-survey.md`.

| State | File | Rows | Header | NPI cell fill | Stage rows (usable NPIs) | Notes |
|---|---|---|---|---|---|---|
| NY | OMIG `tabdelimited.aspx`, tab-delimited, CRLF | 9,130 | `PROVIDER_NAME`, `LICENSE_NUMBER`, `NPI_Number`, `PROVIDER_TYPE`, `EXCLUSION_EFFECTIVE_DATE` | 2,349 (2,348 ten digits, one is ten underscores) | 2,348 | Dates `MM/dd/yyyy`. No action text and no end date. 403 distinct provider types. |
| AZ | AHCCCS `StateExclusionSpreadsheet.xlsx` | 794 | `NPI`, `Provider Name`, `Exclusion Effective Date`, `Exclusion End Date` | 794: 419 ten digits, `SSN` 314 times, `N/A` 27, `Unknown` 17, a nine digit number 6 | 425 | End date is a date or the word `Permanent` (2 rows). **The word `SSN` and nine digit numbers sit in the NPI column**: the importer keeps only ten digit tokens and never stores or logs the rest. Some cells hold several NPIs. |
| IA | `Iowa Medicaid Sanctions List` (sheet `Sept 2026`) | 1,318 | 14 columns incl. `NPI`, `Affiliated NPI`, `Type of Sanction`, `Effective Date`, `Sanction End Date` | 761: 410 ten digits, 348 state IDs of the shape `X123456789` | 409 | End date: a date, `Indefinite` (977) or `Federal Authority` (168). Sanction types: Termination 482, Participation Suspension for Overpayment 372, Participation Suspension 237, Federal Exclusion 225, Suspension 2. One effective date reads `<date> - on payment plan` and is rejected. Enrollment type has misspellings (not read). |
| MA | `list-of-suspended-or-excluded-masshealth-providers-8312026`, sheet `Exclusions List` | 297 | `Provider Name`, `Provider Type`, `National Provider Identifier (NPI)`, `Unique ID`, `Suspension/Exclusion Reason`, `Suspension/Exclusion Effective Date` | 245: 242 ten digits, `NONE` 3 | 242 | Reasons are the state's text (eight values, e.g. LICENSE REVOKED BY LICENSING BOARD 45). A second sheet `Removed fx the list` (9 rows, with a reinstatement date) is **not** loaded. |
| MD | `State_of_MD_Sanctioned_Providers.xlsx` | 1,622 | `LAST NAME/ORGANIZATION`, `FIRST NAME`, `TYPE OF ENTITY/PROFESSION`, `SANCTION TYPE`, `NPI`, `LICENSE NO`, `TERMINATION/SANCTION DATE`, `ADDRESS`, `CITY/STATE/ZIP` | 280: 278 ten digits, two cells hold two NPIs | 282 | Sanction type is a short code as written (HHS 582, LB 421, MDH 273, F 220, MFVVU-A 69, MFVVU 47, OIG 1, LC 1, LB/HHS 1, empty 7); stored as the list writes it. Seven rows have no date. |
| GA (not loaded) | `office-inspector-general-list-excluded-individuals-and-entities-october-5-2026` | 1,377 | `LAST NAME`, `FIRST NAME`, `MIDDLE NAME`, `BUSINESS NAME`, `GENERAL`, `STATE`, `SANCDATE`, `NPI`, `DOB` | 38 | n/a | Has a date-of-birth column, NPI on under 3% of rows, dates `yyyyMMdd` (1,367) and `yyyy-MM-dd` (4). Left out. |

## Findings that shaped the importer

- **NPI cells are untidy.** A cell is split on `;`, `,`, `/` and spaces; only a token of exactly ten digits (not all zeros) is an NPI. Anything else is counted as `npi_token_unusable`, never stored and never put in a log or a rejected-row message (an SSN-shaped nine digit number would otherwise be echoed by a generic "not a 10 digit NPI" message).
- **A row with no usable NPI** is counted `no_npi` and is not staged, so `Unmatched` means "an NPI that NPPES does not have". No list is matched by name.
- **End dates**: `Permanent`, `Indefinite`, `Federal Authority`, `N/A` and `None` mean no end (null); any other text must be a date, otherwise the row is rejected.
- **Names, addresses, licence numbers, dates of birth, provider IDs, owner or "affiliated" names are never mapped**, so they cannot be read.
- **One kind for all states** (`StateMedicaidExclusion` 26) with one source per state (`StateMedicaidNy`, ...), each replacing only its own state's rows. Because the kind is shared, the "unmatched rows jumped" alert is skipped for it (the previous run would be another state's file), and no change events are written for these lists.
- The as-of date of a list on the site is the latest successful run of the shared kind, **not** per state.

## Not measured

How many of the usable NPIs are in a real NPPES load (none was available). Whether any state's NPI is sometimes another person's (names are not read, so it cannot be seen; the same caution as for SAM applies and the notice says "exact NPI only").
