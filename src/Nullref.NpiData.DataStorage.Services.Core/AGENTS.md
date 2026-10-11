# AGENTS.md

## What this is

The feature-sliced service layer: `Features/<Noun>/{Models,Services,Utilities}`, `ServiceBase`/`IServiceConfiguration`, `DbExtensions`. `Nullref.Analyzers.CommandQueryGenerator` generates the MediatR requests and handlers.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

`Features/Provider`, `Features/Taxonomy`, `Features/ImportRun` (added in steps 7 and 8), `Features/Facility` (plan E2.3: `Get(FacilityListQueryModel)` search by name, city or CCN with state and type filters, `Find(ccn)` with the affiliated provider count). `Features/ShortageArea` (plan M2, the shortage map): `Get()` is the county summary (HPSA by discipline plus MUA/P; **facility designations are not counted or colored**, deliberate; one row per county and `ShortageMapLayerConstants` layer; score is the highest HPSA score, or for MUA/P the lowest IMU score, where lower means more underserved; cached 1 hour under `shortage-county-summary`), `Get(fips)` is the county detail (designations, active providers whose practice ZIP maps to the county, top ten primary taxonomies with names; a valid county with no designation is an empty list, not an error). County names for the map come from the static GeoJSON, so `shortage_area` and `underserved_area` have **no** county name column (decision: no migration). `ProviderListQueryModel.CountyFipsFilter` (at most 20 five digit codes) matches the county of the practice ZIP through `zip_county`, the same approximate link as the shortage filter.

### CMS clinician enrichment (plan E2.3)

- `ProviderModel` gains `Training` (`ProviderTrainingModel`: school, graduation year, `YearsSinceGraduation` from `IDateService.CurrentDate`, CMS specialty text), `Groups`, `Facilities` (name, city and state from the facility lookup; null when the CCN is not in the lookup), `OffersTelehealth` and `AcceptsMedicareAssignment`. **Absence is never negative:** an NPI CMS has no record of has `Training = null`, empty lists, `OffersTelehealth = null` and assignment `Unknown`; the website must say "no data", not "no".
- Filters on `ProviderListQueryModel`: `GraduationYearFrom/To`, `MedicalSchool` (contains) and the telehealth / assignment flags narrow one profile query used as a single `EXISTS`; `FacilityCcnFilter` (list, at most 100) and `GroupPacId` are `EXISTS` on the child tables, so a clinician with several affiliations is still one row. `OffersTelehealth` and `AcceptsMedicareAssignment` filter only when `true` (`Yes` only for assignment, as the plan says; `Maybe` is not matched); `false` is the same as unset because CMS publishes no "no".
### Practice activity (plan E5.2)

- `ProviderModel.PracticeActivity` (`PracticeActivityModel`) is **null when none of the three CMS files has the NPI**. Inside it `Medicare` (totals), `TopServices` (rank 1 to 10 with `TopServicesDataYear`) and `PartD` are each null or empty when their own file has no row, and each carries its own data year (the files can differ). A null count inside a section that exists is a count CMS suppressed (under 11); the website prints "fewer than 11". `Beneficiaries` of a top service is also null when the code is billed at several places of service (not additive).
- Filters: `PerformsHcpcsFilter` (at most 20 codes of five alphanumerics, `EXISTS` on `provider_top_service`: "has one of them among the ten most frequent") and `PrescribesInPartD` (`true` only; `EXISTS` on `provider_part_d_summary`).

### Medicare enrollment (plan E4.2)

- `ProviderModel.Medicare` (`MedicareStatusModel`) is **null when none of the four CMS files has the NPI**: no data, never "not enrolled". Inside it each section is empty or null when its own file has no row. `Enrolled` (any enrollment row, with `EnrollmentStates` and `EnrollmentTypes`), `OrderReferring` and `CanOrderAndRefer` (true or null, never false: the file lists only eligible providers), `OptedOut` / `OptOutUntil` / `OptOuts` and `Revoked` / `Revocations` (every field as the file states it).
- An opt-out is current when today (`IDateService.CurrentDate`, as a `LocalDate`) is on or after the effective date and not after the end date; **no end date is treated as open-ended**.
- Filters `MedicareEnrolled`, `MedicareOptedOut`, `CanOrderAndRefer` (`bool?`) filter only when `true` (`EXISTS` on the child tables); `false` is the same as unset.

### Distance search (plan E6.2)

- `ProviderListQueryModel.NearPostalCode` + `RadiusMiles` (1 to 100, default 25, needs the ZIP) keep providers whose **practice** ZIP center is within the radius; combine with every other filter. `ProviderListModel.DistanceMiles` (one decimal, center to center, null without a distance search) is filled after paging.
- How: `ResolveNear` takes the center from `zip_geo` (a ZIP not cached is resolved once through `IZipGeolocationService` and stored, an unknown one stored as unresolved for 90 days), selects the ZIPs in the bounding box (btree indexes on `zip_geo.latitude` / `.longitude`), computes the haversine on those few hundred rows in C#, and filters the providers with `practice_postal_code5 = ANY(zips)`. **Deviation from the plan's wording:** the haversine is in C# on the ZIP rows, not in SQL per provider, so the provider query is an index lookup. Sorting by distance does use SQL: a correlated lookup on `zip_geo(zip5)` with `sin/cos/asin/sqrt/least`, then last name, then NPI (`mapper.ApplyQuery` + `HasAppliedSort`; the framework's `ApplySort(keySelector)` only takes a model column). Distance is the default sort of a distance search; `Order=DistanceMiles,Asc|Desc` is explicit; any other `Order` is honoured. Without a distance search `DistanceMiles` sorts by practice ZIP (its `MappedField`), which is only a stand-in.
- Errors: unknown ZIP is `RequestValidationException` on `NearPostalCode` (422); the gateway being unavailable is `GeolocationUnavailableException` (503, `Retry-After: 60`). A cached ZIP works while the gateway is down. Providers whose ZIP has no coordinates are simply not in the results.
- Verified on PostgreSQL (`PostgresDistanceTests`, needs `NPI_TEST_CONNECTION`; it TRUNCATES): the order key translates and pages are stable. **Not verified:** planner behavior and timing at 9.5 M providers (a 3 000 ZIP `ANY` list on `practice_postal_code5` should use its index; run `EXPLAIN` there).

### Shortage designations (plan E6.3)

- `ProviderModel.ShortageAreas` (also on the batch endpoint) lists the geographic and population HRSA designations in the county of the practice ZIP (`zip_county` then `shortage_area`; one query for all providers, `AttachShortageAreas`). **Null** when the ZIP has no county or the county has none, so absence is never a statement about the area. Facility designations are not linked.
- Filter `InShortageCountyFilter` (at most three `HpsaDisciplineConstants`, any-of) is a correlated `EXISTS` over `zip_county` and `shortage_area`; `ProposedForWithdrawal` counts as designated. Approximate by design (tract-level designations, ZIPs that cross counties); never word it as "in a shortage area".

### State license boards (plan E8)

- `ProviderModel.StateLicenses` (also on the batch endpoint): one entry per license NPPES lists in a state **whose board file is loaded** (`AttachStateLicenses`, two queries for all providers). `Found` true carries the board's own type, status, dates, discipline flag and text; `Found` false means "not in that board's data", never "invalid". A state with no board data (everything except TX and CA) produces no entry, and the list is null when no entry applies. The number shown is the one NPPES lists; the match uses `NpiNormalization.LicenseNumberNormalized` on both sides. Several board rows for one number: the latest expiry.

### Open Payments (plan E7)

- `ProviderModel.IndustryPayments` (also on the batch endpoint): totals per category with the program year, loaded with the provider's other child rows. **Null** when the NPI is in none of the files. There is deliberately no filter, no sort and no list-model field for payments (`ProviderIndustryPaymentTests.QueryModel_HasNoPaymentFilterOrSort` guards it); do not add one.

### HHS-OIG exclusions (plan E3.2)

- `ProviderModel.Exclusions` lists every OIG entry for the NPI (`ProviderExclusionModel`: code, `ExclusionTypeDisplay` text, dates, listed category; `IsCurrent` = no reinstatement date) and `IsExcluded` is true when any is current. Linked by exact NPI only (plan E-D3). A reinstated entry is kept in the list but is not "excluded".
- `ProviderListModel.IsExcluded` is filled for the page after paging, with one query on the page's NPIs. `ProviderListQueryModel.ExclusionStatus` (`ExclusionFilterConstants`, default Any) is an `EXISTS` on `provider_exclusion` (current entries only). `ProviderVerifyResultModel.IsExcluded` is true only when `IsMatch` is true, so a wrong NPI or name reveals nothing.
- Detail loading is a split query over taxonomy, profile, groups, facility affiliations and exclusions, then one lookup query for the facility names (`FindMany` does it once for the whole batch).

## Conventions

Standard sections 8 to 12 apply. There is no caller identity: the API is open and `UserContextService` is always anonymous (it only carries `TrackingId`).

## Tests

See `…Services.Core.Tests`.

## Known gaps / verification status

- Step 9 tests (174) run on the EF Core InMemory provider. The `ILIKE`/trigram path and `Collate(..., "C")` are not exercised there; they are checked against PostgreSQL 16 in step 11.
- A provider search with no criterion is valid: it lists every active provider (exact count via `ToPagedModel(cacher)`), so the website can show people on load.
- `PagingCriteriaModel` raises `PageNumber`/`PageSize` below 1 to 1 instead of rejecting them (so only a page size above 100 is a 422).
- `ProviderModel.Taxonomies` lists the primary slot first, then slot order.

### Health (plan W1.2)

`Features/Health`: `Get()` builds `HealthModel` from `SourceFreshnessEvaluator` and the injected `SourceCadenceSettings` (a constructor argument after `IServiceConfiguration`; the API registers it as a singleton in `SourceCadenceInstaller`). An unreachable database answers Unhealthy, never throws. Only runs with `Status = Succeeded` count; a newer failed run does not hide the last success.

### Display suppression and feature flags (plan W2)

- `ProviderService.ApplySuppressions` runs after the query on every path that returns a provider (`Get(query)`, `Get(npi)`, `Get(batch)`): one query on the page's NPIs against `provider_display_suppression`, then `Extensions.ApplySuppression` nulls the street lines of the named address, cuts its ZIP+4 to five digits and sets `AddressSuppressed`. **Any new path that returns a provider must call it**, or a suppressed street leaks through that shape. The list model has no street lines, so only its ZIP+4 is cut. Search and distance are not affected: they run on the stored address (`SCHEMA.md`, `ProviderDisplaySuppression`).
- `Features/Feature`: `Get()` returns `FeatureFlagsModel` (`BulkVerify`, `ExclusionBanner`) from `FeatureSettings` (Infrastructure; the `Features` section, both default off). `FeatureService` takes the settings as a constructor argument after `IServiceConfiguration`; `FeatureInstaller` registers them. Server-side code that guards an unreleased feature (W4 verify-batch) must read `FeatureSettings`, not trust the website.

### Bulk verify and export (plan W4)

`Features/Provider/Services/ProviderBulkService` (`IProviderBulkService`: `VerifyBatch`, `VerifyBatchCsv`, `Export`; the generated queries are `VerifyBatchProviderBulkQuery`, `VerifyBatchCsvProviderBulkQuery`, `ExportProviderBulkQuery`). It takes `IProviderService` and `FeatureSettings` after `IServiceConfiguration`. Verify refuses with `EntityNotFoundException` unless `FeatureSettings.BulkVerify`. It works in chunks of 500 rows (`ChunkRows`): each chunk looks its distinct valid NPIs up through `IProviderService.Get(ProviderBatchQueryModel)` (100 per call, so a row is exactly what `FindMany` says) and its license numbers with one query on `state_license` (the number as the caller gave it, not the provider's NPPES licenses: boards have no NPIs). `AsOfDates` reads the last successful `import_run` per source in one query. Export calls `IProviderService.Export(query, 10000)`, one ordered query with `Take(10001)`: the extra row says the search has more, and the count is only paid for in that case. `IProviderService.Export` is deliberately not a `[QueryMethod]`: only the bulk service calls it. `Utilities/BulkCsv` reads RFC 4180 and writes cells (formula guard: a leading `=`, `+`, `-`, `@`, tab or CR gets an apostrophe). Tests: `ProviderBulkTests` (every status, license, as-of, chunking, caps, CSV edge cases) and `PostgresBulkTests` (set `NPI_BULK_FILLER` to pad the provider table; `NPI_BULK_KEEP=1` keeps the data afterwards).

### Change feed (plan W3.3)

`Features/ProviderChange`: `Feed` (cursor feed), `Watch` (up to 5,000 NPIs) and `History` (one provider, standard paging) over `provider_change`. **The feed pages by `Sequence`, not by offset** (plan W-D2): `AfterSequence` reads oldest first for machines; `NewestFirst` with `BeforeSequence` reads newest first for the website's `/changes` page (the two cannot be combined). The service takes one row more than `Limit` to set `HasMore`, and an empty page returns the cursor it was given, so polling is safe. Limits: `Limit` 1 to 1,000 (default 100), 20 filter items, `Npis` at most 5,000 and each a valid NPI. A state filter joins `provider` on `PracticeState` (case-insensitive). The text of an event never holds a street (see `DataStorage/SCHEMA.md`), so no suppression step is needed here; **a future event type that carries an address must keep that rule.**
