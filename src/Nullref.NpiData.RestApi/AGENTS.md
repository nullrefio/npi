# AGENTS.md

## What this is

The versioned, **open** REST API (`/api/v1`): no authentication, per-IP rate limiting, capped page sizes. Every action is one `IMediator.Send`.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

- `Controllers/`: `ProviderController` (`GET /provider`, `GET /provider/{npi}`, `GET /provider/batch`, `POST /provider/verify`), `TaxonomyController`, `FacilityController` (`GET /facility`, `GET /facility/{ccn}`; the CCN route regex is lowercase because route constants must be, and the constraint ignores case), `ImportRunController` (`GET`, `latest`, `by-source/{kind}` (last successful run of one source), `sources` (last successful run of every source), `{id:guid}`), `ShortageAreaController` (`GET shortage-area/county-summary`: every county with a designation, one row per county and layer, cached an hour; `GET shortage-area/county/{fips}`: designations, active provider count and top ten primary specialties of one county; the route constraint is `^\d{5}$`, so a bad code is a 404; anonymous like everything else, covered by the global per-IP rate limit), `AppControllerBase`, `DefaultApiResponses`, `ValidationResponseModels`.
- `ServiceInstallers/`: `MediatRInstaller`, `RateLimiterInstaller` (per-IP fixed window, `RateLimiting:PermitPerMinute`, default 120, answers 429), `SwaggerInstaller` (public, `api/swagger`; the UI page carries a "Built by Nullref.io" link that opens in a new tab, from `SwaggerPageBranding`, covered by `ApiSpecTest`).
- `Exceptions/ExceptionHandlerMiddleware`: maps 404, 409, 422, 500 and **503** (`GeolocationUnavailableException`, from a distance search while the geolocation gateway is down; `Retry-After: 60`). `ProviderController.Get` lists its responses explicitly because naming any `ProducesResponseType` replaces the `DefaultApiResponses` convention: repeat 200/404/422/429/default when adding one.
- `Middleware/`: `SecurityHeadersMiddleware`, `RequestScopeMiddleware` (logs client IP and trace id).
- `Startup.cs`: named CORS policy `website` from `Cors:AllowedOrigins` (GET/POST only), optional forwarded headers (`ForwardedHeaders:Enabled`), required `ConnectionStrings:Default` (startup fails without it).

## Conventions

**Deliberate deviations, do not fix back:**

- Invalid models answer **422** (not MVC's default 400): `InvalidModelStateResponseFactory` throws `RequestValidationException`, so the middleware writes the same body as service validation.
- The NPI is the public route key (`{npi:regex(^\d{{10}}$)}`), not a GUID.
- `ProviderListQueryModel` has `[Required]` on its non-nullable value types (convention test). Swagger therefore lists `addressType`, `primaryTaxonomyOnly`, `status`, `includeOtherNames`, `pageNumber`, `pageSize` as required query parameters, so the website and ApiClient must always send them. The server itself falls back to the defaults if they are missing.
- Error bodies (404/409/422/500) are written camelCase with System.Text.Json, like every success body and the OpenAPI schemas. Do not switch back to the Nullref `ToJson()` (PascalCase): the generated clients then cannot read `errors`.
- Page size is clamped by the paging model; values below 1 become 1 (not an error).

## Tests

See `RestApi.Tests` and `RestApi.ValidatorTests`.

## Known gaps / verification status

- Timings below are from a **300k-row** slice (first 300,000 records of the real file, PostgreSQL 16.15, `fsync=off`, warm cache, VACUUM ANALYZE). The full 9.55M import was not feasible in the agent VM, so **nothing here is measured at full scale**. Re-run these on the full database before trusting them.

### EXPLAIN (ANALYZE) on 300k rows (Active filter applied in every query)

| Search | Plan | Time |
|---|---|---|
| NPI exact | `ix_provider_npi` | 4 ms |
| Last name prefix `SMIT%`, count | trigram bitmap | 7 ms |
| Last name prefix `SMIT%`, page 1 sorted by last name | **index scan of `ix_provider_last_name_first_name` + incremental sort** (see below) | **222 ms** |
| Last name prefix `ZYG%` (rare), page 1 | | 5 ms |
| Last name `SMITH%` + state TX, page 1 | bitmap AND | 5 ms |
| State NY + city + primary taxonomy, page 1 | `practice_state, practice_city` index | 13 ms |
| State NY + city + any-slot taxonomy (EXISTS) | same + semi join | 26 ms |
| ZIP + credential, page 1 | `practice_postal_code5` | 5 ms |
| License state + number | `ix_provider_taxonomy_license...` | 0.1 ms |
| Organization contains `%HEALTH%`, page 1 / count | `ix_provider_organization_name` / trigram bitmap | 6 ms / 13 ms |
| Broadest allowed: state = TX, count | bitmap | 22 ms |
| State = TX, page 1 sorted | presorted index scan | 0.6 ms |
| Last name or other last name `SMIT%`, page 1 | presorted index scan | 96 ms |

**Open problem, not fixed:** for a common prefix late in the alphabet, the planner prefers the presorted `(last_name, first_name)` index and filters `ILIKE` row by row, because it assumes matches are spread evenly. `SMIT%` has to walk most of the index (222 ms at 300k). With the ordering scan disabled the trigram plan answers the same query in 13 ms. The cost grows linearly, so at 9.55M this could be several seconds. Options to try on the full database, in order: (1) check whether the planner still chooses this plan at full scale; (2) extended statistics or a lower `random_page_cost`; (3) make the ordering index `COLLATE "C"`-agnostic so it can no longer presort (costs the fast "state only, sorted by name" case); (4) sort prefix searches in a way the index cannot presort. Estimated-count paging (`ToPagedEstimateModel`) was not needed: the broadest count was 22 ms.

### Enrichment filters: performance notes (plan E9, not measured at full scale)

Every new filter is an `EXISTS` correlated subquery on an indexed `provider_id` (or code) path; no derived column was added to `provider` (plan E-D2: `EXISTS` first).

| Filter | Path | Index used |
|---|---|---|
| Exclusion status | `provider_exclusion` by `provider_id` | `provider_id` |
| Medicare enrolled / opt-out / ordering | the Medicare tables by `provider_id` | `provider_id` |
| Performs HCPCS | `provider_service` by `provider_id` + `hcpcs_code` | composite index |
| Prescribes in Part D | `provider_part_d_summary` by `provider_id` | `provider_id` |
| In shortage county | `zip_county` (zip5) joined to `shortage_area` | `ix_shortage_area_county_fips_hpsa_id` (county first since E9) and `zip5` |
| Near ZIP and radius | `zip_geo` rows loaded into C#, Haversine in C#, `provider.practice_postal_code5 = ANY(zips)` | `practice_postal_code5` |

Risks, in order: the distance filter with a large radius (thousands of ZIPs in the `= ANY` list; the planner may stop using the ZIP index), and the distance sort (computed per row after the filter). If either is too slow, add derived columns on `provider` (E-D2); none were added.

Before trusting this at scale, on the full database run `EXPLAIN (ANALYZE, BUFFERS)` for each: one filter alone, each filter combined with state = TX, a 25-mile and a 100-mile radius with and without a name prefix, and the distance sort. Target: first page under about 300 ms. **None of this has been measured**; the 300k slice has no enrichment data.
