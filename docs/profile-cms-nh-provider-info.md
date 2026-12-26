# Profile: CMS Care Compare nursing home Provider Information (plan executive phase 1, G6)

Source `CmsNursingHomeProviderInfo` (kind 61), table `nursing_home_profile`. Profiled on 2026-10-29 from the real file `NH_ProviderInfo_Oct2026.csv`
(provider-data dataset `4pq5-n9py`, 9.2 MB, processing date 2026-10-01 for every row). The importer reads 14 columns. The home's name, address, telephone, county, inspection
results, fines, penalties, the CMS footnote columns and the chain-average ratings are in the file and are never read.

## File facts

- **14,686 rows, 14,686 distinct CCNs** (one row per home), all six characters; 0 rejected. Imported as a snapshot replace.
- Ownership type has 13 values; the largest are For profit - Limited Liability company (5,333), For profit - Corporation (4,601) and Non profit - Corporation (2,304).
- A star rating outside 1 to 5 is stored as null (CMS leaves the rating empty for a home it does not rate).
- `Provider Changed Ownership in Last 12 Months`: N 14,626, Y 60.

## Fill rates

| Column | Share |
|---|---|
| CCN, ownership type, ownership change flag, processing date | 100% |
| Number of certified beds | 99.9% |
| Overall rating | 99.1% |
| Staffing rating | 98.6% |
| Reported total nurse staffing hours per resident per day | 97.5% |
| Total nursing staff turnover | 92.5% |
| Number of administrators who have left | 88.7% |
| Registered nurse turnover | 87.2% |
| Chain name, chain ID, number of facilities in chain | 69.6% (the rest are independent) |

Overall rating counts: 5 stars 3,154; 4 stars 2,828; 3 stars 2,878; 2 stars 2,947; 1 star 2,753. Staffing rating: 3 stars 3,544; 4 stars 3,468; 2 stars 3,107; 1 star 2,410; 5 stars 1,954.
Administrators who left: 0 for 8,191 homes, 1 for 3,348, 2 for 1,174, 3 or more for 320.

## Limits

- Star ratings and turnover are CMS's own measures; turnover and hours come from payroll data the home submits. The facility page states this and shows no rank.
- Only the latest file is kept.

## Not verified: needs the full database

The CCN match against `facility_enrollment` (skilled nursing facility enrollments, 14,410 rows in the 2026-07-31 file). Run on the production-sized database:

```sql
SELECT count(*) AS homes, count(e.ccn) AS in_enrollment
FROM nursing_home_profile p
LEFT JOIN (SELECT DISTINCT ccn FROM facility_enrollment WHERE ccn IS NOT NULL) e ON e.ccn = p.ccn COLLATE "C";
```

## Re-running

```
dotnet run -c Release --project Nullref.NpiData.Import -- import --Source=CmsNursingHomeProviderInfo --File=NH_ProviderInfo_Oct2026.csv
```
