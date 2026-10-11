# Profile: W6 source (Medicare Physician Fee Schedule)

Status: **real files downloaded and run through the importer.** Written 2026-10-11.

| Item | Result |
|---|---|
| Where | CMS "PFS Relative Value Files" page (`cms.gov/medicare/payment/fee-schedules/physician/pfs-relative-value-files`). The release zips (`rvu26d.zip`, `rvu25d.zip`) downloaded from the build VM without trouble |
| Files used | `PPRRVU<year>_*_nonQPP.csv` (relative values, conversion factor, status code), `GPCI<year>.csv`, `<yy>LOCCO.csv` (counties in localities). The zip also holds ANES, OPPSCAP and the QPP variant, which are not used |
| 2026 release (rvu26d) | 109 localities, 3,221 counties each in exactly one locality, about 1.14 M rates, about 24 s |
| 2025 release (rvu25d) | Loaded the same way; the previous year is kept for the year-over-year column |
| Unresolved | Guam and the Virgin Islands (no Census county in the list) are counted and listed on the run, not guessed |
| Spot checks | 99213, Alabama locality: office 87.79, facility 54.77; Manhattan: office 107.63, facility 63.78. These are the formula's results, checked by hand against the RVUs, GPCIs and conversion factor in the files |
| Descriptions | The file's code descriptions are not read or stored (CPT text belongs to the AMA). The website's one line of description is a Medicare service description from the utilization data already loaded |

## Still to do

- Compare a few codes in a few localities with the CMS "Physician Fee Schedule Look-Up Tool". Until then the amounts rest on the formula and hand checks only.
- No ZIP-to-locality file was found at CMS. A provider reaches its locality through its practice ZIP, the ZIP's county and the county's locality, so a ZIP that crosses a county line, or a locality that splits a county, can be off.
- Run `import-fee-schedule` against the production database each January (the annual rule) and when CMS posts a corrected release; a corrected release for the same year replaces it.
- The county list (`Import/Data/us-counties.csv`) must be regenerated if the county boundary file changes.
