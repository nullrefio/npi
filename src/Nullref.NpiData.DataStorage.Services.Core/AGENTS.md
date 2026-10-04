# AGENTS.md

## What this is

The feature-sliced service layer: `Features/<Noun>/{Models,Services,Utilities}`, `ServiceBase`/`IServiceConfiguration`, `DbExtensions`. `Nullref.Analyzers.CommandQueryGenerator` generates the MediatR requests and handlers.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

`Features/Provider`, `Features/Taxonomy`, `Features/ImportRun` (added in steps 7 and 8), `Features/Facility` (plan E2.3: `Get(FacilityListQueryModel)` search by name, city or CCN with state and type filters, `Find(ccn)` with the affiliated provider count).

### CMS clinician enrichment (plan E2.3)

- `ProviderModel` gains `Training` (`ProviderTrainingModel`: school, graduation year, `YearsSinceGraduation` from `IDateService.CurrentDate`, CMS specialty text), `Groups`, `Facilities` (name, city and state from the facility lookup; null when the CCN is not in the lookup), `OffersTelehealth` and `AcceptsMedicareAssignment`. **Absence is never negative:** an NPI CMS has no record of has `Training = null`, empty lists, `OffersTelehealth = null` and assignment `Unknown`; the website must say "no data", not "no".
- Filters on `ProviderListQueryModel`: `GraduationYearFrom/To`, `MedicalSchool` (contains) and the telehealth / assignment flags narrow one profile query used as a single `EXISTS`; `FacilityCcnFilter` (list, at most 100) and `GroupPacId` are `EXISTS` on the child tables, so a clinician with several affiliations is still one row. `OffersTelehealth` and `AcceptsMedicareAssignment` filter only when `true` (`Yes` only for assignment, as the plan says; `Maybe` is not matched); `false` is the same as unset because CMS publishes no "no".
### Practice activity (plan E5.2)

- `ProviderModel.PracticeActivity` (`PracticeActivityModel`) is **null when none of the three CMS files has the NPI**. Inside it `Medicare` (totals), `TopServices` (rank 1 to 10 with `TopServicesDataYear`) and `PartD` are each null or empty when their own file has no row, and each carries its own data year (the files can differ). A null count inside a section that exists is a count CMS suppressed (under 11); the website prints "fewer than 11". `Beneficiaries` of a top service is also null when the code is billed at several places of service (not additive).
- Filters: `PerformsHcpcsFilter` (at most 20 codes of five alphanumerics, `EXISTS` on `provider_top_service`: "has one of them among the ten most frequent") and `PrescribesInPartD` (`true` only; `EXISTS` on `provider_part_d_summary`).

### Medicare enrolment (plan E4.2)

- `ProviderModel.Medicare` (`MedicareStatusModel`) is **null when none of the four CMS files has the NPI**: no data, never "not enrolled". Inside it each section is empty or null when its own file has no row. `Enrolled` (any enrolment row, with `EnrollmentStates` and `EnrollmentTypes`), `OrderReferring` and `CanOrderAndRefer` (true or null, never false: the file lists only eligible providers), `OptedOut` / `OptOutUntil` / `OptOuts` and `Revoked` / `Revocations` (every field as the file states it).
- An opt-out is current when today (`IDateService.CurrentDate`, as a `LocalDate`) is on or after the effective date and not after the end date; **no end date is treated as open-ended**.
- Filters `MedicareEnrolled`, `MedicareOptedOut`, `CanOrderAndRefer` (`bool?`) filter only when `true` (`EXISTS` on the child tables); `false` is the same as unset.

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
