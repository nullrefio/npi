# Matched shares against a large NPPES load (2026-10-12)

Until now the NPI-keyed importers were run against a tiny provider table, so every row looked unmatched. This run loaded a **50% sample of the 2026-09 monthly NPPES file** (every NPI whose last digit is even: 4,899,515 rows read, 4,898,805 stored, 3,735,408 individuals) and re-ran the importers on the real files already profiled. The whole file (9.8 M rows, 11.7 GB) plus its database did not fit the 22 GB the build VM has, so a sample was used. The NPI check digit is close to uniform, so the sample is unbiased for these purposes, but this is an **estimate, not a full load**.

How to read the numbers: with half the NPIs present, about half the rows of any NPI-keyed file are "unmatched" only because their NPI is not in the sample. The estimated matched share is therefore `2 × stored / (stored + unmatched)`.

| Source | Rows read | Stored | Unmatched | Estimated matched share |
|---|---|---|---|---|
| CMS OTP providers | 1,574 | 678 | 809 | 91% |
| CMS MIPS (PY 2024) | 520,011 | 260,022 | 259,989 | ~100% |
| SAM.gov (rows with a usable NPI) | 7,543 | 3,764 | 3,779 | ~100% |
| NY Medicaid | 2,341 | 1,146 | 1,195 | 98% |
| AZ Medicaid | 421 | 205 | 216 | 97% |
| IA Medicaid | 404 | 217 | 187 | ~100% (above 100% means the sample was not exactly half) |
| MA Medicaid | 237 | 108 | 129 | 91% |
| MD Medicaid | 278 | 135 | 143 | 97% |
| NPPES practice locations | 1,259,509 | 630,087 | 629,422 | ~100% |
| NPPES other names | 862,485 | 363,754 | 430,906 | 92% |
| NPPES endpoints | 605,622 | 281,899 | 302,130 | 97% |

(The rows read for SAM and the state lists above are rows with a usable NPI; the files hold more. Stored OTP rows are providers, since 57 rows hold several NPIs.) The crosswalk (566 rows, 557 stored) and the Washington file (2,461,823 rows, 2,459,900 stored) are not NPI-keyed.

Unmatched in the full file is what is left after removing the half whose NPI is not in the sample: OTP about 9% (these are mostly deactivated or never-NPPES-registered numbers), the others a few percent. The NPPES other-name and endpoint files are the ones with a notable unmatched part (about 8% and 3%): they list NPIs of providers that have since been deactivated and removed from the dissemination file. This was not investigated further.

## Washington license linking, at scale
Of **101,219** Washington license cells held by individual providers in the sample, **81,061 (80.1%)** match a board row by profession code plus 8 digits, covering **71,176 of 88,830 providers (80.1%)**; 19,152 cells (19%) have no profession-coded number (digits only or another shape) and are deliberately not matched. This was computed in SQL with a regular expression that mirrors `NpiNormalization.LicenseNumberNormalized`, not with the C# function, so it can differ slightly. It is lower than the 84% found on the week's file alone, because the full file holds many old, digits-only numbers.

## A bug this found
710 rows of the sample (about 1,420 in the full file) were **rejected because `Provider Sex Code` is `U`**. The enum already documents `U` as "unknown", but the mapper threw on it, so those providers were missing from the database. Fixed in `NppesRowMapper` (`U` becomes Unknown); a test covers `U`, `u` and `X`. Any full load made before this fix lacks those providers until the next full load.

## Not done
- A full-size load (the sample is half).
- The PPEF enrollment file was not loaded (not part of this run).
- No statuses were compared with any board's or CMS's own web page.
