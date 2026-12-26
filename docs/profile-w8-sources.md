# Profile: W8 sources (340B and VA facilities)

Status: **neither source was run for real.** Written 2026-10-11.

| Source | Kind | Reachable from the build VM | What was checked | What is still to do |
|---|---|---|---|---|
| HRSA OPAIS 340B covered entities | `Hrsa340B` 48 | The export is only offered through an interactive Blazor page (340bopais.hrsa.gov); there is no direct file URL. Nothing was scripted around it | Nothing against a real file. The importer reads a header written from the published column names, with aliases for likely variants | Download the covered entity export by hand (Excel to CSV), run `profile --Source=Hrsa340B`, fix the aliases in `Hrsa340BSource` if the header differs, then `import --Source=Hrsa340B --File=...`. Check the entity count (about 50,000 sites including child sites) and how many rows list a CCN |
| VA Lighthouse Facilities API v1 | `VaFacilities` 49 | The API needs a free key (developer.va.gov); none was available | `fetch-va` and the importer against a sample shaped like the published v1 schema (`data[].attributes`, `lat`/`long`, `address.physical`, `services.health`) | Get a key, set `Va__ApiKey`, run `fetch-va`, then `import --Source=VaFacilities --File=va_facilities.csv`. Check the count (about 1,300 VA health facilities) and the share without coordinates. Confirm the paging `links.next` behavior |

Notes

- Neither source describes a person. A 340B entity is matched to a hospital only by an exact CCN; entities that list no CCN show on the map but have no hospital page.
- The 340B export has no coordinates; the map uses the centre of the entity's ZIP code (`zip_geo`), so a marker is approximate.
- The VA key is read from `Va__ApiKey` and is never written to a file or a log.
- The 25-mile VA count is a straight-line distance from the practice ZIP centre; it is not a drive time and says nothing about eligibility or services.
