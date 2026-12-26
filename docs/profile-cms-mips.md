# Profile: CMS Clinician Public Reporting, Overall MIPS Performance (plan X8)

Profiled on 2026-10-12 from `ec_score_file.csv` of the Provider Data Catalog dataset `a174-a962` ("PY 2024 Clinician Public Reporting: Overall MIPS Performance", modified 2026-08-18), 40,750,261 bytes. Parsed end to end by `import --Source=CmsMipsClinician --DataYear=2024` into a scratch PostgreSQL that held only fixture providers, so every row was unmatched (9 s for 520,011 rows, 0 rejected). The matched path is covered by the sample test only.

Header (with spaces after the commas, trimmed by the reader): `NPI, Org_PAC_ID, Provider Last Name, Provider First Name, source, Facility-based scoring Certification number, Facility Name, Quality_category_score, PI_category_score, IA_category_score, Cost_category_score, final_MIPS_score_without_CPB, final_MIPS_score`. **The file carries no performance year**, so the importer needs `--DataYear` (the dataset title says PY 2024).

## Findings
- 520,011 rows, 461,358 distinct NPIs; one row per clinician and reporting source: **a clinician can have up to 14 rows** (413,630 have one, 39,981 two, 5,740 three, 1,326 four).
- `source` values: group 370,318, apm 105,745, individual 43,266, subgroup 571, virtual group 111.
- `Org_PAC_ID` is empty on 1,439 rows (mostly individual) and set for the rest; no duplicate (NPI, PAC ID, source) key.
- Scores run 0 to 100. Fill: quality 474,681, PI 374,745, IA 494,738, cost 310,519, final 520,011. **An empty score is not a zero** (a real 0 also occurs), so empty stays null.
- The facility-based scoring columns (19,408 rows) and names are not imported.

## Deviations from the plan
- A table row per clinician **and source** (plan: one row per provider with `ReportingSource`), because the file has several rows per NPI.
- Section is shown only when the clinician is in the file; the plan's "No MIPS data" text for an absent clinician is not shown.
- Scores are `numeric(18,4)`, the repo convention (plan: `decimal(5,2)`).
- "Care Compare" link is the site's front page: no per-NPI URL is known.

## Not checked
- Sampled scores against Care Compare (the plan's done-when).
- Matched share and the deep-profile page load with 14 rows against a real NPPES load.
