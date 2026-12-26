# Profile: Medicare FFS Public Provider Enrollment Files (PPEF), all five files

Release: Q3 2026 (extract date 2026-07-17, published 2026-07-21). Profiled 2026-10-19 from the real files. This unblocks phase X2 of `PLAN-provider-enrichment-2.md`; the four sub-file importers and tables are **built** (kinds 55 to 58, `Sources/CmsPpefSources.cs`; real files load in 5 to 136 s). The API and website parts of X2 are not built yet.

## How the four missing links were found

The catalog page is rendered by JavaScript and `data.json` lists only the Enrollment file (plus two duplicate API entries), which is why the earlier attempt stopped. The site's own data API lists every file attached to a release, no browser needed:

```
GET https://data.cms.gov/data-api/v1/dataset/<uuid>/resources       (one release)
GET https://data.cms.gov/data-api/v1/dataset-type/<uuid>/resources  (the previous release; same shape)
```

The dataset uuid for PPEF is `2457ea29-fc82-48b0-86ec-3b0755de7515` (also the `uuid` in `GET https://data.cms.gov/data-api/v1/dataset-type`, slug `/provider-characteristics/medicare-provider-supplier-enrollment/medicare-fee-for-service-public-provider-enrollment`). Each entry has `type`, `title`, `file_name`, `file_size` and `file_url`. The importer can discover the current release from this instead of a hard-coded path. **Pick entries by `file_name` prefix** (`PPEF_Enrollment_Extract_`, `PPEF_Reassignment_Extract_`, `PPEF_Practice_Location_Extract_`, `PPEF_Secondary_Specialty_Extract_`, `PPEF_Additional_NPIs_`), not by title (a title has a leading space on the Reassignment file) and not by position.

## The files (Q3 2026)

| File | Download | Bytes | Rows | Columns |
|---|---|---|---|---|
| Enrollment | `https://data.cms.gov/sites/default/files/2026-07/9c89bdde-66b6-4fb9-8c2f-a96cbb3859ba/PPEF_Enrollment_Extract_2026.07.17.csv` | 320,536,185 | 2,978,925 | `NPI, MULTIPLE_NPI_FLAG, PECOS_ASCT_CNTL_ID, ENRLMT_ID, PROVIDER_TYPE_CD, PROVIDER_TYPE_DESC, STATE_CD, FIRST_NAME, MDL_NAME, LAST_NAME, ORG_NAME` |
| Reassignment | `https://data.cms.gov/sites/default/files/2026-07/PPEF_Reassignment_Extract_2026.07.17.csv` | 128,693,145 | 3,899,791 | `REASGN_BNFT_ENRLMT_ID, RCV_BNFT_ENRLMT_ID` |
| Practice location (named "Address Sub-File") | `https://data.cms.gov/sites/default/files/2026-07/PPEF_Practice_Location_Extract_2026.07.17.csv` | 43,204,754 | 1,086,921 | `ENRLMT_ID, CITY_NAME, STATE_CD, ZIP_CD` |
| Secondary specialty | `https://data.cms.gov/sites/default/files/2026-07/PPEF_Secondary_Specialty_Extract_2026.07.17.csv` | 27,197,304 | 484,637 | `ENRLMT_ID, PROVIDER_TYPE_CD, PROVIDER_TYPE_DESC` |
| Additional NPIs | `https://data.cms.gov/sites/default/files/2026-07/PPEF_Additional_NPIs_2026.07.17.csv` | 3,596,195 | 128,435 | `ENRLMT_ID, NPI` |

Only the Enrollment file has a random-UUID folder. The four sub-files sit directly under `sites/default/files/<yyyy-mm>/`. All five answered 200 from the cloud container without a login. Also on the release: the data dictionary (`PPEF_Data_Dictionary.pdf`), guidance (`PPEF_Data_Guidance.pdf`) and three historical zip bundles (2016 to 2022, 0.7 to 0.9 GB each, not needed).

## What the data shows

- **Enrollment:** 2,546,692 individual (`I...`) and 432,233 organization (`O...`) enrollment IDs; 2,541,258 distinct NPIs; no blank NPI; `MULTIPLE_NPI_FLAG = Y` on 19,729 rows. One NPI can have several enrollments.
- **Reassignment:** 3,899,791 pairs. 3,895,739 are individual to organization; **4,052 are individual to individual**. Every ID on both sides exists in the Enrollment file (0 unresolved). 2,260,215 reassigning enrollments; at most 84 receiving enrollments for one individual.
- **Practice location:** 1,086,921 rows for 517,399 enrollments, at most 6,527 for one enrollment (an organization). ZIP is 9 digits on 1,041,427 rows and 5 digits on 45,494 (take the first 5). City, state and ZIP only, as the plan says. All IDs resolve.
- **Secondary specialty:** 484,637 rows for 430,138 enrollments, 159 distinct provider type codes, at most 21 per enrollment. All IDs resolve.
- **Additional NPIs:** 128,435 rows for 19,768 enrollments. **474 rows name an enrollment ID that is not in the Enrollment file**; keep and count them as unresolved, as the plan allows.
- **Encoding:** the Enrollment file contains bytes that are not valid UTF-8 (0xA0 at byte 5,301 for one). Read it as Windows-1252/Latin-1 or with replacement; do not assume UTF-8.
- **Sizes:** the Q1 2026 release was within 3% on every file (Enrollment 321,081,120 bytes; Reassignment 127,281,801; Location 42,959,494; Secondary 28,038,401; Additional NPIs 3,113,503), so a size check of "within 20% of the previous release" is a safe sanity guard.

## What is built (X2.1, X2.2) and what is left (X2.3)

Built: `medicare_reassignment`, `medicare_enrollment_location`, `medicare_enrollment_specialty` and `medicare_additional_npi`, each loaded by its own source (`CmsPpefReassignment`, `CmsPpefPracticeLocation`, `CmsPpefSecondarySpecialty`, `CmsPpefAdditionalNpi`) with `import --Source=<name> --File=<path>` or `refresh-all --Only=<name>`. This deliberately differs from decision X-D4 (one source for all five files): one source per file lets each file be loaded on its own on demand. Load the Enrollment file first; the sub-files report rows whose enrollment ID it does not hold. The primary specialty is not copied into the specialty table (it stays on `provider_medicare_enrollment`).

Left:

`PLAN-provider-enrichment-2.md` section 4, steps X2.1 to X2.3: the four new tables, the five-file single-transaction import with a missing-file failure, `MedicareStatusModel` additions, the `ReassignsToNpi` and `MedicareSpecialtyFilter` filters, the organization page "Clinicians billing through this organization", and the website parts. X3.2 (crosswalk use in search) waits on it. This file replaces the "blocked" note in `STATUS-enrichment-2.md`.
