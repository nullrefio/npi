# Profile: HRSA shortage-area boundaries and county granularity (plan M0, steps 1 and 3)

Profiled 2026-10-06 from the real files on `data.hrsa.gov/DataDownload/DD_Files/` (downloaded and read; none is stored in the repo). Companion to `PLAN-shortage-map.md`.

## 1. What HRSA publishes for boundaries

| File | Size (zip) | Content | Last modified (as served) |
|---|---|---|---|
| `HPSA_PLYPC_SHP.zip` | 152 MB | HPSA **polygons**, primary care | 2026-10-06 |
| `HPSA_PLYMH_SHP.zip` | 113 MB | HPSA polygons, mental health | 2026-10-06 |
| `HPSA_PLYDH_SHP.zip` | 129 MB | HPSA polygons, dental | 2026-10-06 |
| `HPSA_CMPPC_SHP.zip` (and `CMPMH`, `CMPDH`) | 280 MB (PC) | HPSA **components** (the tracts / subdivisions / counties a HPSA is made of) | 2026-10-06 |
| `HPSA_PNTPC_SHP.zip` (and `PNTMH`, `PNTDH`) | not measured | HPSA points (facility-type designations) | not measured |
| `MUA_SHP.zip` | 83 MB | MUA/P **polygons** | 2026-10-06 |
| `MUA_CMPPC_SHP.zip` | 176 MB | MUA/P components | 2026-10-06 |

- Shapefile format only (no GeoJSON, no vector tiles). Coordinate system WGS 84 (`GCS_WGS_1984`, EPSG:4326).
- **Update cadence:** the files carry the data warehouse's current date (`DwRecCrtDT` / `DW_RECORD_` are 2026-10-06, the day of the profile), so they are rebuilt at least daily. The existing `HrsaHpsa` importer is already scheduled weekly (plan cross-cutting), which is enough for a map.
- Geometry level: the polygon files hold **the designation's own shape** (one feature per HPSA or MUA/P, a multipolygon over its tracts or subdivisions). Examples read: `HPSA_PLYMH` has 2,133 features and ~110 MB of vertices; `MUA_SHP` has 4,153 features and ~115 MB of vertices (about 4.9 M vertices in the first 3,000 features alone). They are **unsimplified tract-level geometry**: far too big to ship; phase 2 would have to simplify them heavily.
- Attributes (polygon files): HPSA: `HpsSrcID` (= HPSA ID), `HpsNM`, `HpsStatCD`/`HpsStatDes`, `HpsTypDes`, `HpsScore`, `DscpClsDes` (discipline), `RurStatDes`, state and region. MUA/P: `MUA_SOURCE` (= MUA/P ID), `MUA_SERV_3` (name), `MUA_DESI_1` (type code), `MUA_STAT_2`, `MUA_SCORE`, `RURAL_ST_1`. The IDs join to the detail CSVs the importers already read.
- Terms: these are HHS/HRSA open data; the download page states no licence or attribution condition that I could find. The page footer links the HHS disclaimers. Attribution used on the site: "Source: HRSA data warehouse (data.hrsa.gov), as of {date}". **Not confirmed with HRSA**; recorded as an open point.

**Conclusion for phase 2 (M4):** the files exist, are free and are usable, but each discipline is 110-150 MB of unsimplified polygons. See §3 for whether it is worth it.

## 2. County granularity of the loaded detail data (plan M0 step 3)

Counted from the real detail CSVs (`BCD_HPSA_FCT_DET_PC/MH/DH.csv`, `MUA_DET.csv`) after dropping withdrawn designations and rows with no county. A (designation, county) pair is "whole county" when at least one of its components is typed `Single County`; otherwise it is made of census tracts, county subdivisions or components HRSA types `Unknown`.

| Dataset | (designation, county) pairs | Whole county | Sub-county | Counties touched |
|---|---|---|---|---|
| HPSA primary care | 9,174 | 2,707 (29.5 %) | 70.5 % | 3,047 |
| HPSA mental health | 8,967 | 3,272 (36.5 %) | 63.5 % | 3,187 |
| HPSA dental | 8,278 | 2,470 (29.8 %) | 70.2 % | 2,907 |
| MUA/P | 4,349 | 1,924 (44.2 %) | 55.8 % | 2,885 (after dedupe: 4,315 rows) |

Designation type mix (`shortage_area`, all three disciplines, 26,339 rows after dedupe): 4,739 geographic, 6,877 population group, **14,723 facility** (rural health clinics, FQHCs, correctional and tribal facilities).

Findings that shape the map:
1. **About two thirds of designations are sub-county.** A county colour therefore means "has at least one designation here" and the legend and panel must say so (as the plan requires). Real polygons (M4) would be much more accurate, at a high cost (§3).
2. **Facility designations are half of all rows.** A rural health clinic or a prison being a HPSA says nothing about the county's residents, and colouring a whole county for one would mislead. Decision recorded in `PLAN-shortage-map.md`'s deviations: facility designations are listed in the county panel but **do not colour the county and are not counted** in the county summary.
3. Scores run 0-25 for primary care and mental health and **0-26 for dental**, so the legend buckets are fixed ranges (1-5, 6-10, 11-15, 16-20, 21 and above), not a 0-25 scale.
4. 71 distinct county codes with designations are not counties in the Census 20m file (see `profile-census-county-boundaries.md`).

## 3. Is phase 2 (real polygons) worth doing?

- **For:** 56-70 % of designations are sub-county, so county shading overstates coverage in most of the country.
- **Against:** four shapefile sets of 83-152 MB, each updated daily, with ~5 M+ vertices per 3,000 features; simplifying to a size that a phone can draw (say 3-6 MB per discipline) loses exactly the tract detail that makes polygons worthwhile, and the join to providers stays county-level anyway (E6.3). It also needs a static, tool-built per-discipline file (plan M4), a rebuild after every HRSA load and its own tests.
- **Recommendation:** ship phases M1-M3 first (county map with honest wording). Treat M4 as a separate, later decision; this profile is its input. It is **not started** in this change.
