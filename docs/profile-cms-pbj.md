# Profile: CMS Payroll Based Journal daily nurse staffing (plan executive phase 1, G6)

Source `CmsPbjNurseStaffing` (kind 60), table `nursing_home_staffing`. Profiled on 2026-10-29 from the real file `PBJ_dailynursestaffing_CY2026Q2.csv`
(data.cms.gov, "Payroll Based Journal Daily Nurse Staffing", 237 MB, calendar quarter 2026Q2).

## What the importer does

The file has one row per nursing home and day. **Daily rows are never stored.** The mapper adds each day to a per-CCN, per-quarter total (state held in `SourceStats`) and `Complete` writes
one stage row per CCN and quarter: days reported, mean MDS census, and employee and contract hours for three groups:

- registered nurses: `Hrs_RNDON` (director of nursing), `Hrs_RNadmin`, `Hrs_RN`;
- licensed practical nurses: `Hrs_LPNadmin`, `Hrs_LPN`;
- aides: `Hrs_CNA`, `Hrs_NAtrn` (trainees), `Hrs_MedAide`.

Each is read as `_emp` (employees) and `_ctr` (contract). The provider name, city, state and county columns in the file are never read. The merge deletes the quarters present in the file and
keeps the latest four quarters in the table, so a re-run is idempotent and an old quarter ages out.

## File facts

- **1,317,134 daily rows became 14,474 CCN-quarter rows** (14,474 CCNs, one quarter) in 9 seconds on the build VM; 0 rows rejected. Memory is the per-CCN totals only (a set of dates per CCN).
- 14,467 of the 14,474 CCNs are also in the Care Compare provider information file (`profile-cms-nh-provider-info.md`); 219 of its 14,686 homes have no row in this quarter.
- Days reported per CCN: at most 91 (the quarter), one CCN reported fewer than 90 days. A repeated day for a CCN is ignored and counted (`duplicate_days_ignored`; none in this file).
- The mean census is the mean of `MDScensus` over the days with a census; hours are sums over the days reported.

## Contract hours (14,474 CCN-quarters)

| Group | Median contract share of hours | 90th percentile |
|---|---|---|
| Registered nurses | 0.0% | 16.8% |
| Aides | 0.0% | 16.5% |

Most homes report no contract hours in a group; the facility page shows each home's own employee and contract hours per quarter and does not compare homes.

## Limits

- Self-reported by the home through payroll.
- Hours are totals over the days reported, not per resident per day (the Care Compare file has that figure).
- Only four quarters are kept. A quarter missing for a home is simply absent from its chart.

## Re-running

```
dotnet run -c Release --project Nullref.NpiData.Import -- import --Source=CmsPbjNurseStaffing --File=PBJ_dailynursestaffing_CY2026Q2.csv
```

Name the files `CmsPbjNurseStaffing_2026Q2.csv`; `refresh-all` loads every new one oldest first (one run each) and the table keeps the latest four quarters. Not verified: loading all four quarters (only 2026Q2 was downloaded for this profile).
