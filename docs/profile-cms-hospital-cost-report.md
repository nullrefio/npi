# Profile: CMS Hospital Provider Cost Report (plan executive phase 1, G6)

Source `CmsHospitalCostReport` (kind 59), table `hospital_cost_report`. Profiled on 2026-10-29 from the real file
`CostReport_2024_Final.csv` (data.cms.gov, "Hospital Provider Cost Report", 4.2 MB), imported with `--DataYear=2024` into a scratch database. The importer reads 17 of
the file's columns (identity and control codes, bed and FTE counts, salaries, contract labor, revenue, costs, net income, uncompensated care). The hospital name, street
address, city, county and ZIP are in the file and are never read (`facility` and NPPES have them).

## File facts

- **6,109 rows, 6,026 distinct CCNs.** A CCN has two rows when the hospital changed its fiscal year (83 CCNs). The merge keeps one report per CCN: the latest fiscal year end, then the
  longest period, then the highest record number (`rpt_rec_num`). 0 rows rejected; every CCN is six characters.
- **The file year is not the fiscal year.** The "2024" file holds fiscal years that end in 2023 (2 rows), 2024 (3,467) and 2025 (2,557). The file does not say its own year, so the run needs
  `--DataYear` (`RequiresDataYear`), `refresh-all` reads it from a `_2024` file name suffix (`CmsHospitalCostReport_2024.csv`), and the year is stored on every row (`file_year`) next to
  the fiscal year dates. The median period is 365 days; 177 reports cover less than 300 days (a first or a short year).
- **Dollar columns are whole dollars** as the file writes them, stored as `bigint`; FTE columns are decimals.
- `Rural Versus Urban` is `U` (3,289), `R` (2,741) or `NA` (79); `NA` is stored as null.

## Fill rates (rows with a value)

| Column | Share |
|---|---|
| Provider type, type of control, fiscal year dates | 100% |
| Number of beds | 98.0% |
| FTE employees on payroll | 98.0% |
| Net income, total costs | 98.6%, 98.7% |
| Total and net patient revenue | 96.1%, 96.2% |
| Cost of uncompensated care | 74.0% |
| **Total salaries (adjusted)** | **60.1%** |
| **Contract labor: direct patient care** | **49.5%** |
| Interns and residents (FTE) | 26.1% (teaching hospitals only) |

Salaries and contract labor are often empty, so the contract labor share (contract labor over salaries plus contract labor) can be computed for 2,984 of the 6,026 stored reports.

## Contract labor share (over the 2,984 reports where both figures are stated)

Median 3.5%, 90th percentile 11.7%, 98th percentile about 25%, 99th percentile 31.5%; two reports are above 50% (both state almost no salaries). Of the 2,984 reports, 90 are above 20% (the
headline row of the staffing page) and 52 are above 25%.

## Outlier rule (staffing demand page, R4)

`StaffingDemandService.OutlierShare = 0.25`. A report with a contract labor share **above 25%** is listed apart from the ranking, with the note "Unusual for this file: check the hospital's
cost report", and has no rank. The threshold is a documented constant set from the distribution above (about the 98th percentile), not a judgment of any hospital:

- It flags 34 of the 35 Kaiser Foundation Hospital rows (names starting `KAISER` or `KFH`; 26.0% to 43.3%). Their cost reports state salaries and the contracted medical group differently from
  other hospitals, so the share is not comparable with other rows. The Hawaii row (2.8%) is below the threshold and is ranked normally.
- It spares large teaching hospitals whose share is high but plausible (for example University Hospital at Syracuse, 21.9%; Johns Hopkins, 15.0%).
- The 18 other reports above 25% include two at 100% (no salaries stated) and small rural or specialty hospitals. They too are shown as "check the cost report", not as a ranking.

Verified against the real 2024 file with the same formula and the latest report per CCN (fiscal year end, then record number): 2,984 reports, 52 outliers, 2,932 ranked.

## Limits

- Self-reported to CMS and not audited here. Contract labor for direct patient care is a cost-report line and can include contracted physician groups.
- Fiscal years differ between hospitals, so two hospitals' figures do not cover the same months.
- A hospital that did not file is simply absent.

## Not verified: needs the full database

The CCN match share against `facility` and `facility_enrollment` (the scratch database has no real facility data). Run on the production-sized database:

```sql
SELECT count(*) AS reports, count(f.ccn) AS in_facility, count(e.ccn) AS in_enrollment
FROM hospital_cost_report r
LEFT JOIN facility f ON f.ccn = r.ccn COLLATE "C"
LEFT JOIN (SELECT DISTINCT ccn FROM facility_enrollment WHERE ccn IS NOT NULL) e ON e.ccn = r.ccn COLLATE "C";
```

## Re-running

```
dotnet run -c Release --project Nullref.NpiData.Import -- profile --Source=CmsHospitalCostReport --File=CmsHospitalCostReport_2024.csv
dotnet run -c Release --project Nullref.NpiData.Import -- import  --Source=CmsHospitalCostReport --File=CmsHospitalCostReport_2024.csv --DataYear=2024
```
