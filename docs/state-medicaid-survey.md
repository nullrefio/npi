# State Medicaid exclusion lists: survey (plan X4.0, part 2)

Surveyed on 2026-10-12 for the 50 states and DC. **How much to trust each row** is the last column:

- **profiled** = the file was downloaded and its header and columns measured by me (`docs/profile-state-medicaid.md`); an importer exists.
- **helper-downloaded** = a research helper downloaded the real file and read its header; I did not re-check it.
- **helper-opened** = a helper opened the state's page (or a PDF through a text fetch); no file was downloaded.
- **not verified** = a page or file could not be read (robots.txt, 403, TLS failure, a JavaScript-only page, a 404). Nothing was worked around, and no mirror, cache or third-party copy was used as a source (OpenSanctions was used only to learn that a list exists and what it is called, never for columns or dates).

Verdicts: **LOADED** (importer built), **XLSX/CSV/TXT+NPI** (machine-readable, has an NPI column, no importer yet), **PDF+NPI**, **PDF/HTML only**, **NO LIST** (the page points to the federal OIG list), **UNKNOWN** (could not be verified).
A list "with an NPI column" usually fills it for only some rows; the real fill rates of the loaded states are in the profile.

An XLSX or PDF list reaches the importer as a CSV: save the first sheet as CSV (the importer reads CSV, and tab-delimited text for New York). Source files go in `D:\npi\sources\StateMedicaidExclusion\<XX>\` with the original name.

## Table

| State | List (as the state titles it) | Format | NPI column | Cadence stated | Verdict | Checked |
|---|---|---|---|---|---|---|
| AL | Provider Sanction List (dated PDFs seen in search; the Medicaid page links none) | PDF (probably) | unknown | none | UNKNOWN | not verified (PDF fetch blocked by robots, TLS failure on direct fetch) |
| AK | Alaska Medical Assistance Excluded Provider List | PDF | no | "regularly updated" | PDF only | helper-opened |
| AZ | AHCCCS State Exclusion List (plus a separate Suspensions and Terminations PDF) | XLSX | yes, `NPI` (794 rows, about half hold a usable NPI; `SSN` is typed into 314) | none; labeled effective date | **LOADED** `StateMedicaidAz` | profiled |
| AR | Excluded Provider Public Search, "Complete File" | CSV | no (multi-program DHS list) | "regularly" | CSV, no NPI (not imported: would need name matching) | helper-downloaded |
| CA | Provider Suspended and Ineligible (S&I) List, open data portal | CSV, ZIP | unknown | monthly | UNKNOWN | not verified (the CSV link 404ed for the helper) |
| CO | Terminated Provider List and Reinstated Provider List | XLSX | unknown | none | UNKNOWN | not verified (403 to direct fetch) |
| CT | none found | n/a | n/a | n/a | UNKNOWN | not verified (no state page opened) |
| DE | none on the DHSS page; a PDF exists according to a third party | PDF | unknown | n/a | UNKNOWN | not verified |
| DC | none found on the DHCF program integrity page | n/a | n/a | n/a | NO LIST | helper-opened (subpages not checked) |
| FL | AHCA Public Record Search, "Medicaid Sanctioned Providers" | export from a search app (Excel, PDF, Word) | unknown | none | UNKNOWN (interactive app; not scripted) | not verified |
| GA | Georgia OIG Exclusions List | XLSX | yes, `NPI`, filled on only 38 of 1,377 rows; a `DOB` column is in the file | "at least monthly" | XLSX+NPI, **not loaded**: NPI is too sparse to justify it, and the file carries dates of birth | profiled (header and fill only) |
| HI | Provider Exclusion/Reinstatement List | PDF (from file names) | unknown | none | PDF only | helper-opened (page only; PDFs not opened) |
| ID | Medicaid Provider Exclusion List | JavaScript document viewer | unknown | none | UNKNOWN | not verified |
| IL | Provider Sanctions List | search portal | unknown | "regularly" | HTML only | helper-opened (portal not opened) |
| IN | Terminated providers (FSSA OMPP) | XLSX | yes (some `N/A`) | none | XLSX+NPI, **not loaded**: the state says it "is not an active or ongoing exclusionary list" (a termination history) | helper-downloaded |
| IA | Iowa Medicaid Sanctions List | XLSX | yes, `NPI` and `Affiliated NPI` (state IDs such as `X123456789` fill about half the NPI cells) | none; sheet named by month | **LOADED** `StateMedicaidIa` | profiled |
| KS | KMAP Termination List | PDF table | yes, `NPI #` | none; revised date on the file | PDF+NPI | helper-opened |
| KY | Terminated and Excluded Provider List | PDF and XLSX | unknown | monthly | UNKNOWN | not verified (403 to direct fetch) |
| LA | Louisiana State Adverse Actions List Search | search app with an Export tab | unknown | none | HTML only | helper-opened (export not tried) |
| ME | MaineCare exclusion report | XLSX according to a third party | unknown | monthly according to a third party | UNKNOWN | not verified (TLS failure) |
| MD | Maryland Medicaid Sanctioned Provider List | XLSX | yes, `NPI` (about 17% of rows; two NPIs in one cell on 2 rows) | "monthly if needed" | **LOADED** `StateMedicaidMd` | profiled |
| MA | List of suspended or excluded MassHealth providers (a "Removed from the list" sheet with reinstatement dates) | XLSX and PDF | yes, `National Provider Identifier (NPI)` (about 82%) | monthly | **LOADED** `StateMedicaidMa` (main sheet only) | profiled |
| MI | List of Sanctioned Providers | HTML according to a third party | unknown | unknown | UNKNOWN | not verified (page body not obtained) |
| MN | Excluded Provider Lists (DHS) | unknown | unknown | unknown | UNKNOWN | not verified (robots) |
| MS | Provider Terminations (Sanction Provider List) | PDF and XLSX (uploads dated 2014 and 2015) | unknown | none | UNKNOWN | not verified |
| MO | List of Terminations (MMAC) | XLSX | yes, `NPI` | "reviewed monthly" | XLSX+NPI (conduct-related terminations since 2011 only) | helper-downloaded |
| MT | Excluded or Terminated Montana Medicaid Providers | XLSX | yes, `NPI` (often blank on rows taken from the OIG list) | none | XLSX+NPI | helper-downloaded |
| NE | Medicaid Excluded Providers | PDF (text table) | yes, `Provider NPI` | none; page dated | PDF+NPI | helper-downloaded |
| NV | Provider Exclusions, Sanctions (MASTER Exclusions PDF) | PDF | unknown | "updated periodically" | PDF only | not verified (file refused by robots, direct fetch returned HTML) |
| NH | none on the DHHS page; a 2022 terminations PDF appeared in search | PDF (maybe) | unknown | n/a | NO LIST on the page opened | helper-opened |
| NJ | Medical Debarment Search (state debarment list, not Medicaid only) | TXT, tab and `%` delimited, no header row | yes, `NPI Number` | none; data dated | TXT+NPI (different scope: state-wide medical debarments) | helper-downloaded |
| NM | none found | n/a | n/a | n/a | NO LIST | helper-opened |
| NY | NYS Medicaid Exclusion List (OMIG) | tab-delimited TXT, Excel export, online search | yes, `NPI_Number` (about a quarter of 9,130 rows) | none; a 30-day short list is offered | **LOADED** `StateMedicaidNy` | profiled |
| NC | NC Medicaid State Excluded Provider List | XLSX | yes, `NPI/ATYPICAL ID (EXCLUDED)` (may hold non-NPI IDs) | monthly | XLSX+NPI | helper-downloaded |
| ND | North Dakota Provider Exclusion List | PDF | yes, `N.P.I.` | none; "last updated 4/7/2025" | PDF+NPI (possibly stale; direct fetch 404ed) | helper-opened |
| OH | Ohio Medicaid Provider Exclusion Suspension List | XLSX | unknown | "updated frequently" | UNKNOWN (likely XLSX; omits license-related terminations) | not verified |
| OK | none found | n/a | n/a | n/a | NO LIST | helper-opened |
| OR | Sanctioned Providers | list body did not render | unknown | unknown | UNKNOWN | not verified |
| PA | Medicheck List (precluded providers) | downloadable text file from a search app | unknown | "updated daily" | UNKNOWN | not verified |
| RI | none found | n/a | n/a | n/a | NO LIST | helper-opened |
| SC | South Carolina Medicaid Excluded/Terminated Providers | XLSX | unknown | none; dated link | UNKNOWN (likely XLSX) | not verified |
| SD | none found | n/a | n/a | n/a | NO LIST | helper-opened |
| TN | Terminated Provider List (TennCare) | HTML table on the page | yes, `NPI` | "updated as needed" | HTML only | helper-opened |
| TX | HHSC OIG Exclusions Database, "Download Exclusions File" | TXT or XLS | unknown; the file holds everyone ever excluded, reinstated ones included | none | UNKNOWN | not verified |
| UT | none; the OIG page points to the federal list | n/a | n/a | n/a | NO LIST | helper-opened |
| VT | State Excluded Provider List (DVHA) | JavaScript portal | unknown | none; "may not be considered comprehensive" | UNKNOWN | not verified |
| VA | none found | n/a | n/a | n/a | NO LIST (one page and one search) | helper-opened |
| WA | Provider termination and exclusion list (HCA) | page body did not render | unknown | unknown | UNKNOWN | not verified |
| WV | Medicaid Provider Sanctioned/Exclusion (wvmmis.com) | PDF according to a third party | unknown | unknown | UNKNOWN | not verified (robots) |
| WI | none found | n/a | n/a | n/a | NO LIST | helper-opened |
| WY | Wyoming Medicaid Provider Exclusion List | dated PDFs about every two months | NPI appears only inline in "Provider Number" | none | PDF only | helper-opened |

## Counts

- Loaded (importer built and profiled): 5 (AZ, IA, MD, MA, NY).
- Machine-readable with an NPI column, no importer yet: 6 (GA and IN are deliberately left out, see their rows; MO, MT, NC and NJ are the next candidates).
- PDF with an NPI column: 3 (KS, NE, ND), plus WY with the NPI inline. These need PDF table extraction (a decision of its own).
- PDF or HTML only, or CSV with no NPI: AK, AR, HI, IL, LA, NV, TN, WY.
- No list found on the page opened: DC, NH, NM, OK, RI, SD, UT, VA, WI (the surveyed pages point to the federal list; absence of a link is not proof that no list exists).
- Could not be verified: AL, CA, CO, CT, DE, FL, ID, KY, ME, MI, MN, MS, OH, OR, PA, SC, TX, VT, WA, WV. Several of these (CO, KY, MI, PA, SC, OH, TX) very likely publish a list; a browser session or a hand download would settle them.

## What this means for coverage

The five loaded lists cover five states. A provider who is not flagged has **not** been shown to be absent from any state list, and the About page and the notice say so. The federal lists (OIG LEIE, SAM) are the broad net; the state lists add entries that were state actions only.

## Terms

None of the pages the helpers read stated terms of use beyond disclaimers ("not all-inclusive", "check the federal list too"). Nothing in the survey restricts re-publication, but no state's terms page was read in full. Re-check before relying on any list in a way that matters (counsel review is already a separate item in `docs/legal-review-brief.md`).
