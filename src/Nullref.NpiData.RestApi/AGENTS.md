# AGENTS.md

## What this is

The versioned, **open** REST API (`/api/v1`): no authentication, per-IP rate limiting, capped page sizes. Every action is one `IMediator.Send`.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

- `Controllers/`: `AreaController` (plan W7: `GET /area/{fips}` the county as a place, `GET /area/county-supply?taxonomyGroup=` the per-field rate of every county for the map, `GET /area/supply-group`; the `{fips}` route is the five-digit regex like the shortage routes, the field is matched without case and an unknown one is a 400), `ProviderController` (`GET /provider`, `GET /provider/{npi}`, `GET /provider/batch`, `POST /provider/verify`), `TaxonomyController`, `MedicalEquipmentSupplierController` (plan W5: `GET /equipment-supplier` search by name or city with `StateFilter`, `Zip5Filter`, `CategoryFilter` (the supplier must carry every kind, at most 10) and `AcceptsAssignment`; `GET /equipment-supplier/{id}` with every kind of equipment, digits only, a bad id is a 404; `GET /equipment-supplier/category` the kinds with the number of locations, cached an hour because the grouping takes 0.5 s on the real file; the directory has no NPI), `FacilityController` (`GET /facility`, `GET /facility/{ccn}`; the CCN route regex is lowercase because route constants must be, and the constraint ignores case), `ImportRunController` (`GET`, `latest`, `by-source/{kind}` (last successful run of one source), `sources` (last successful run of every source), `state-exclusion-coverage` (plan X4.3: one row per loaded state and list with listings, providers and load date; anonymous), `{id:guid}`), `ShortageAreaController` (`GET shortage-area/county-summary`: every county with a designation, one row per county and layer, cached an hour; `GET shortage-area/county/{fips}`: designations, active provider count and top ten primary specialties of one county; the route constraint is `^\d{5}$`, so a bad code is a 404; anonymous like everything else, covered by the global per-IP rate limit), `AppControllerBase`, `DefaultApiResponses`, `ValidationResponseModels`.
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

**Search performance changes (full-database timeouts on specialty and ZIP searches, not yet measured with `EXPLAIN` on 9.5M rows):**
- `includeSecondaryLocations` now defaults to **false** (API and website). `practice ZIP = x OR EXISTS (secondary location)` keeps the planner off the ZIP index; turn it on only for searches that need it.
- The total is capped: `ProviderService.CountCap` (10,000). The count stops at 10,001 rows; a total above 10,000 means "more than 10,000" and the screen shows "10,000+". Paging was already bounded to 10,000 rows. The export header `X-Export-Total` is capped the same way.
- `Scripts/Always/050_search_performance.sql` adds `ix_provider_taxonomy_taxonomy_code_provider_id (taxonomy_code, provider_id)` for the any-slot specialty `EXISTS`, and analyzes `provider_practice_location` and `provider_taxonomy`.
- To do on the full database: `EXPLAIN (ANALYZE, BUFFERS)` a ZIP search and a specialty search, with and without `includeSecondaryLocations=true`.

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

## Operations (plan W1)

- `HealthController`: `GET /api/health` (**not versioned**, anonymous, exempt from the limiter). Returns `HealthModel`: `Status` (Healthy / Degraded / Unhealthy), `DatabaseReachable`, and each monitored source's `State` (Fresh / Stale / Missing), cadence, last load and due-by. 200 for Healthy and Degraded (a stale source is for the alert, not a page), **503** when the database cannot be reached, so an external uptime check can watch the one URL. The model carries no provider data.
- `SourceController`: `GET api/v1/source` (the catalog, grouped) and `GET api/v1/source/{kind}` (one source; an unknown name is 422). Anonymous, carries no provider data. Built by `SourceService` in `Services.Core/Features/Source/`.
- `SourceCadence` (appsettings, source name to `35d` / `36h` / `off`) decides what is monitored. A bad name or value fails startup naming the key. `NppesFull` is satisfied by a weekly NPPES load too. A source that never loaded is Missing (Degraded, no alert).
- `RateLimiterInstaller.IsExempt`: `api/health` and the Swagger UI assets (not `swagger.json`) are never limited. The limiter logs the client IP when it rejects; `UseSerilogRequestLogging` adds `ClientIp` (the query string is never logged). Both are kept 30 days (rolling files `logs/npi-api-.log`, `Serilog:WriteTo` File sink).
- `OpsInstaller`: `IOpsNotifier` (`Ops:WebhookUrl`, log only when empty) and `StaleSourceAlertService` (hourly, `Ops:StaleCheckMinutes`, 0 turns it off; alerts on the day a source goes stale, then weekly; announced pairs are kept in memory). Tests set it to 0.

## Features and display suppression (plan W2)

- `GET api/v1/feature` (`FeatureController`) reports `BulkVerify`, `ExclusionBanner` and `RecruiterSignals` (read once at startup from `Features` (`FeatureInstaller`)) plus `ChangeHistoryStart` (the date of the oldest `provider_change` row, a live read; null on an empty feed). All three switches default to off (`appsettings.json`); the deployment sets them with `FEATURE_BULK_VERIFY` / `FEATURE_EXCLUSION_BANNER` / `FEATURE_RECRUITER_SIGNALS` in `~/npi/.env` (compose maps them to `Features__*`). They hide unreleased features; they do not control who may use the site.
- `ProviderModel` and `ProviderListModel` carry `AddressSuppressed`. There is no public endpoint to set a suppression; the importer's `suppress` command does it.
- `deploy/docker-compose.yml` quiets the Console sink (`Serilog__WriteTo__0__Args__restrictedToMinimumLevel: Warning`) so request logs, which carry the client IP, live only in the 30-day file sink, and caps docker's own log at 3 x 10 MB. `LogSinkConfigTests` fails if the sink order in `appsettings.json` changes (the override is by index). The Privacy page states the 30-day retention; keep the two in step.


## Bulk verify and export (plan W4)

- `POST api/v1/provider/verify-batch` (JSON `{ rows: [{ npi, lastName?, licenseState?, licenseNumber? }] }`) and `POST api/v1/provider/verify-batch/upload` (multipart, part `file`, a CSV with an `npi` column and optionally `last_name`, `license_state`, `license_number`, or one NPI per line; the form is wrapped in `ProviderBulkUploadModel` because Swagger cannot describe a bare `[FromForm] IFormFile`). Both answer `text/csv` with one row per input row (up to 5,000; 422 above that or for an empty or unreadable file). The upload action is capped by `[RequestSizeLimit]` at 2 MB. **Off unless `Features:BulkVerify` is true**: the service throws `EntityNotFoundException` so both answer 404 and the generated contract still lists them.
- `GET api/v1/provider/export?<the search query>` answers the search's first 10,000 rows as CSV in the search's own order; paging parameters are ignored. Headers `X-Export-Total` (providers the search matches in all) and `X-Export-Truncated`. It needs no switch. A search with more than 10,000 matches is not refused: the file holds the first 10,000 and says so.
- All three are `[EnableRateLimiting("bulk")]` and share one bucket per IP with the watch list. The CSV response is a `FileContentResult` returned from an `ActionResult<ProviderBulkCsvModel>` / `ActionResult`; the `[ProducesResponseType(typeof(string), 200, "text/csv")]` attributes make the generated clients return the CSV text as a string (`VerifyBatchAsync`, `ExportAsync`).
- CSV columns: verify `row, npi, npi_valid, found, status (Active/Deactivated/NotFound), deactivation_date, last_name_match (Yes/No/NotProvided), name, credential, primary_taxonomy, excluded (Yes/No/NotLoaded; Yes when any loaded list names the NPI, NotLoaded only when the NPI is on no loaded list and the OIG list never loaded), exclusion_sources (LEIE, SAM and/or MEDICAID-XX per state, semicolon separated), medicare_status (Revoked/OptedOut/Enrolled/Pending/OrderReferringOnly/NoData), license_found (Yes/No/NotProvided/NotLoaded), license_status, license_expiration, as_of_nppes, as_of_oig_leie, as_of_cms_enrollment, as_of_cms_opt_out, as_of_cms_revoked, as_of_license_board`; export lists the search list fields plus `as_of_nppes` and `as_of_oig_leie`. An as-of cell is the date of the last successful load of that source and is empty when the source never loaded.
- **Performance** (PostgreSQL 16, 1,005,006 providers, `PostgresBulkTests` with `NPI_BULK_FILLER=1000000`): 5,000 rows of verify-batch 2.5 to 2.7 s (the 30 s target); export of 5,000 rows 0.2 s; export capped at 10,000 of 1,005,006 matches 2.3 s. The filler is one row copied a million times, so name ordering is worse than real data. The first export design looped over 100 pages of 100 and took 125 s at the cap (deep `OFFSET` plus a count per page); never go back to paging. Not measured: the full 9.5 M row database.
- The log shows the row count only ("Bulk verify of N rows", "Export of N rows"): never an NPI, a name or a license number.
## Change feed and the `bulk` bucket (plan W3.3)

- `GET api/v1/provider/changes`, `POST api/v1/provider/changes/query` (watch list, body of up to 5,000 NPIs) and `GET api/v1/provider/{npi}/history`, all in `ProviderController`, all open. Locumfy polls the feed with its candidate NPIs through `IProviderClient.ChangesAsync` / `QueryAsync` / `HistoryAsync` (generated into `ApiClient/model.g.cs`).
- **`bulk` rate-limit bucket** (`RateLimiterInstaller.BulkPolicy`, `[EnableRateLimiting("bulk")]`): its own fixed window per client IP, `RateLimiting:BulkPermitPerHour` (default 10, plan W-D5), on top of the normal per-minute limit, so a bulk caller cannot spend the browsing budget. The watch list is in it; verify-batch and export (W4) go in it too. `AbuseProtectionIT` proves 429 on the bulk bucket leaves normal routes at 200. A caller that pages a long backlog at 1,000 per page gets 10,000 changes an hour; raise the setting if a real caller needs more.
- **Performance** (PostgreSQL 16, 2,000,000 synthetic events, `EXPLAIN (ANALYZE)`): feed page of 1,001 at depth 0.2 to 0.5 ms; the same with a common type filter 0.5 ms; watch list of 5,000 NPIs 5 to 10 ms (the `npi` index for rare NPIs, the sequence index when they are common). **Known gap:** a state filter joins `provider`; for a state with no changes at all the planner walks the whole `sequence` index (393 ms on 2 M rows, with a 14 row provider table). It stays under a second at the expected 24-month size; if it does not, add a partial approach (a `practice_state` column on `provider_change`).

- `FeeScheduleController` (plan W6: `GET /fee-schedule/{code}?year=` every payment locality's Medicare allowed amounts (office and facility) with the previous year, `GET /fee-schedule/{code}/county-amounts?year=` the locality amounts per county for the price map; the code route is `^[A-Za-z0-9]{5}$`, so a malformed code is a 404, an unpriced code or year is a 404 from the service; anonymous like everything else).
- `VaFacilityController` (plan W8: `GET /va-facility?search&stateFilter`, `GET /va-facility/{id}`) and `MapPointController` (`GET /map-point/{layer}`, layer `hrsa340b` or `vafacilities`): anonymous like the rest. `GET /facility` takes `is340B` and `GET /facility/{ccn}` carries `program340B`.
- `LandingController` (plan W9, `api/v1/landing`): `specialty`, `specialty/{slug}`, `specialty/{slug}/{state}`, `specialty/{slug}/{state}/{city}`, `location`, `location/{state}`, `location/{state}/{city}`. Slug and city are `^[a-z0-9-]{1,80}$`, state `^[a-z]{2}$` (lowercase on purpose, the constraint ignores case); anything else is 404.
- `SitemapController` (plan W9): `ApiVersionNeutral`, `ApiExplorerSettings(IgnoreApi = true)`, routes at the root (`/sitemap.xml`, `/sitemap-{section}-{page}.xml`). A controller may only inject the logger factory and the mediator, so the base URL comes from `SiteSettings` through the service. The shared nginx must forward these paths (`deploy/README-sitemap.md`); otherwise the site answers them with the single-page app.
- `GET provider` (plan X1) takes `includeSecondaryLocations` (bool, default true; the state, city, ZIP and distance filters also match the secondary practice locations NPPES lists) and `endpointTypeFilter` (DIRECT, CONNECT, SOAP, FHIR, REST, OTHERS). Both are positional parameters of the generated `ProviderGetAsync` (new calls should use named arguments). The list model adds `SecondaryLocationCount` and `MatchedLocation`; the detail model adds `SecondaryLocations`, `OtherOrganizationNames` and `Endpoints`.
- `GET /providers` PPEF filters (G3): `reassignsToNpi` (the organization an individual bills Medicare through) and `medicareSpecialtyFilter` (repeated Medicare provider type codes, at most 20). The profile's `medicare` carries `billsThrough`, `medicareSpecialties` and `enrollmentLocations`. The contract files are regenerated by `ApiSpecTest`.
- `OrganizationController` (executive phase 1, G4, `api/v1/organization`): `GET leaderboard` (organizations ranked by the clinicians who bill Medicare through them; `taxonomyCode` or `group`, `state`, paging), `GET {npi}` (counts by specialty, credential, state and ZIP, affiliated hospitals, the enrollment's owners) and `GET {npi}/clinicians` (the normal provider list; `taxonomyCode`, `state`). `{npi}` is constrained to ten digits and `leaderboard` is declared first so it is never captured by it. 404 for an individual NPI or an organization nobody bills through. Open, no feature flag. The sitemap lists `/organization/{npi}` from 25 billing clinicians.
- `OwnershipController` (executive phase 1, G5): `GET ownership/summary`, `ownership/owners`, `ownership/owner/{pacid}` (1 to 10 digits, padded; 404 for a person) and `GET map-point/ownership` (a literal route declared before `{layer}`). Neutral counts of what CMS publishes; individual owners are never listed.
- `StaffingController` (executive release, R4): `GET staffing/hospitals`, `staffing/nursing-homes` and `staffing/summary` (state, cbsa, providerType / chainId / ownerFlag, order, paging; page size at most 50; `outliers=true` lists the hospital reports above the outlier threshold apart). Facts about CMS files in CMS's words; see `Features/StaffingDemand`.
- Chart endpoints (executive phase 1, G7), all anonymous: `GET landing/specialty/{slug}/insights?state=`, `GET landing/location/{state}/area-insights?city=`, `GET landing/insights` (the whole registry), `GET landing/county/{fips}/county-insights`, `GET facility/{ccn}/clinician-specialties` and `GET provider/changes/weekly`. The location and county routes end in distinct words on purpose: NSwag names a client method from the last path segment, and two `insights` methods with the same parameter types do not compile. Tests: `LandingControllerIT`, `FacilityControllerIT`, `ProviderControllerIT`.
- `GET /providers` recruiter signals (executive release V6, **only while `Features:RecruiterSignals` is on; off, the service ignores all six**): `minLicenseStateCount` (2 to 15), `outOfStateLicenseWithinDays` (30, 90, 180, 365), `minBillingOrganizationCount` (2 to 10), `maxGroupSize` (1 to 1000), `minMedicareVolumePercentile` (50, 75, 90) and `practiceAddressChangedWithinDays` (30, 90, 180; also ignored until the change feed reaches back 90 days, see `ChangeHistoryStart` on `api/v1/feature`). Values off the list are 422. All but the last read the `provider_signal` row of the provider, one EXISTS, so combined signals hold on the same row. A signal is a dated fact; an absent row says nothing.
