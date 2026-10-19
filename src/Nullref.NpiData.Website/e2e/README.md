# End-to-end tests

Prerequisites: PostgreSQL with `npidata` loaded (`dotnet run --project ../Nullref.NpiData.Import -- import --file <nppes.csv> --limit 50000`)
and the RestApi running on http://localhost:6240. Then `npm run test:e2e:install` once and `npm run test:e2e`.
The tests look up the first loaded provider through the API, so they do not depend on a particular NPI.

## What is covered

- `search.spec.ts`, `shortage-map.spec.ts`: the provider search and the shortage map.
- `pages-smoke.spec.ts`: every route loads with one h1, its own title and no script errors; the 404 and bulk-verify pages.
- `layout.spec.ts`: every page sits in the same column as the header (same left edge and width), and none scrolls sideways at phone width.
- `navigation.spec.ts`: header menu, footer links, skip link, dark mode toggle, phone menu.
- `sources.spec.ts`: the data sources page, its search and its freshness filter.
- `directories.spec.ts`: specialty and location directories, equipment suppliers, VA facilities, Medicare prices, recent changes.
- `provider.spec.ts`: provider pages.

Tests that need data a database may not have (landing lists, equipment suppliers, VA facilities) skip with a reason instead of failing.
To run against the deployed site: `E2E_BASE_URL=https://npidata.cc E2E_API_URL=https://npidata.cc/api/v1 npm run test:e2e`.
