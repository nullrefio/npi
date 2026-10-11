# Profile: W7 sources (area data)

Status: **sources not profiled against the real files, except the CBSA workbook.** Written 2026-10-11.

| Source | Kind | Reachable from the build VM | What was checked | What is still to do |
|---|---|---|---|---|
| ACS 5-year data profile (DP02, DP03, DP05) | `CensusAcs` 45 | The Census API needs a key; none was available | The seven variable names against the published 2023 variable list. The importer and `fetch-acs` against sample files shaped like the API's JSON-array-of-arrays answer | Get a free key (api.census.gov/data/key_signup.html), set `Census__ApiKey`, run `fetch-acs --DataYear=2023`, then `import --Source=CensusAcs --File=acs_2023.csv --DataYear=2023`. Check the row count (about 3,200 counties plus about 33,000 ZCTAs) and that the negative codes became null |
| CBSA delineation "List 1" | `CensusCbsaDelineation` 46 | census.gov workbook downloaded | Header and columns read from the real July 2023 xlsx; the checked-in sample is derived from it | The importer reads CSV only: open the workbook, delete the two title lines above the header and any notes below the data, save as CSV. Run the real CSV through `profile`/`import` and record the county count (about 1,900) |
| OEWS May estimates by area | `BlsOews` 47 | **bls.gov answered HTTP 403** from the build VM | Nothing against a real file. The header was written from the published layout. The site refuses automated downloads, so no workaround was tried | Download `oesm24ma.zip` (or the current year) by hand, save the metro/nonmetro sheet as CSV, run `profile` first and fix the header map in `BlsOewsSource` if it differs |

Notes

- Nothing here stores or serves an individual's data. The ACS and OEWS figures describe places and occupations.
- The Census key is read from `Census__ApiKey` and is never written to a file or a log.
- The supply recompute was tested on a real PostgreSQL with the mock data, not on the 9.5 M-provider table. Its cost is one aggregate over active individuals joined to `zip_county`; time it on the real database and record the figure here.
