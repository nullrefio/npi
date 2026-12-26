# Profile: Census county cartographic boundary file (plan M0, step 2)

Profiled 2026-10-06 from `https://www2.census.gov/geo/tiger/GENZ2024/shp/cb_2024_us_county_20m.zip` (the 2024 cartographic boundary file, 1:20,000,000, the smallest resolution). The Census Bureau publishes these as public-domain US government data. Companion to `PLAN-shortage-map.md`; the file is **not** stored in the repo (it goes to `D:\npi\sources\CensusCountyBoundaries\`, see step M1).

| Fact | Value |
|---|---|
| Archive | 900,230 bytes, SHA-256 `c9a54fd95422436b8822e0b070a45a9bc3de08eb13f943cdba66e7a9c2a135ff` |
| `.shp` inside | 1,083,124 bytes, SHA-256 `3f150df613b604a2b05b602ccddd6fa2a8e51d5e3f59ead895ed9a9b9bc06275` |
| Features | **3,222** (polygons), 56,386 vertices in total |
| Key | `GEOID` = 5-digit county FIPS (state + county), unique, all 5 characters |
| Other fields | `STATEFP`, `COUNTYFP`, `COUNTYNS`, `GEOIDFQ`, `NAME`, `NAMELSAD`, `STUSPS` (state abbreviation), `STATE_NAME`, `LSAD`, `ALAND`, `AWATER` |
| Projection | geographic NAD83 (`GCS_North_American_1983`), longitude/latitude degrees; treated as WGS 84 for display (the difference is below the file's resolution) |
| Extent | lon -179.17 to 179.77, lat 17.91 to 71.35 (Alaska's Aleutians cross the antimeridian) |
| Coverage | 50 states, DC (`11`) and Puerto Rico (`72`, 78 municipios). **No other territory** |

## Mismatch with the HRSA data (checked against the loaded `shortage_area` and `underserved_area`)

3,275 distinct county codes carry a designation; **71 are not in the 2024 file**:

| Codes | Why | What the build does |
|---|---|---|
| `09001` `09003` `09009` `09011` `09013` `09015` (Connecticut, 6 of its 8 old counties designated) | Connecticut's 8 counties were replaced by 9 planning regions in the 2022+ Census vintages (`09110`...). HRSA and the ZCTA-to-county file used for the provider link still use the old counties | Take Connecticut's polygons from the **2020 vintage** (`cb_2020_us_county_20m.zip`, SHA-256 `9394913edbd6f72791b06b84509e59ea2d275d10b73ae27ef87df3bdb061890c`, 8 old counties) and the rest from 2024. Recorded in `Website/AGENTS.md` |
| `60xxx` American Samoa, `64xxx` Micronesia, `66xxx` Guam, `68xxx` Marshall Islands, `69xxx` Northern Marianas, `70xxx` Palau, `78xxx` US Virgin Islands (65 codes) | The 20m file has no territories except Puerto Rico | Not drawn. They appear in the **table view** only, flagged "not shown on the map" |

18 counties in the file have no designation at all (they draw as "no designation").

## Notes for the build tool (M1)
- Drop everything except `GEOID`, `NAME`, `STUSPS`; the plan's size target (<= 2 MB gzipped) is far above what 56 k vertices need (expected well under 400 KB gzipped before simplification).
- Alaska: shift longitudes above 0 by -360 so the Aleutians stay contiguous with the mainland. The page frames Alaska and Hawaii in the same map; a state zoom selector reaches them.
- Counties are keyed by FIPS exactly as `ShortageArea.CountyFips` is.
