# Database Schema

Authoritative EF Core schema for **Nullref.NpiData**, the NPI provider registry loaded from the public
CMS NPPES file. Every table below is defined by an entity in `Entity/` and mapped in `Configuration/`;
`DataContext.cs` exposes each `DbSet`. Target engine is **PostgreSQL 16** (via Npgsql).

> **Names below are CLR / model names.** `DataContext.OnConfiguring` calls
> `UseSnakeCaseNamingConvention()`, so every physical table and column name is snake_case
> (`provider.practice_postal_code5`, key `pk_provider`, index `ix_provider_npi`). Hand-written SQL
> (the importer, `Scripts/Always/*.sql`) uses the physical names.

The data is public, so nothing is treated as sensitive. Columns were kept or ignored purely on whether
someone looking up a provider would use them: **94 of the 330 NPPES columns are kept** and 236 are
ignored (200 of those are the 50 "Other Provider Identifier" slots). The full reasoning, with fill
rates and maximum lengths from a scan of all 9,551,447 rows, is in `docs/npi-profile.md` at the repo root.

## Tables

| Table | Entity file | Rows (full file) | Purpose |
|---|---|---|---|
| `Provider` | `Entity/Provider.cs` | about 9.55 M | One row per NPI: a person or an organisation |
| `ProviderTaxonomy` | `Entity/ProviderTaxonomy.cs` | about 11.95 M | One row per non-empty taxonomy slot (specialty code, licence, primary flag) |
| `Taxonomy` | `Entity/Taxonomy.cs` | under 1,000 | NUCC lookup: taxonomy code to specialty name |
| `ImportRun` | `Entity/ImportRun.cs` | a few | One importer run over one file, with counters |
| `ImportRunError` | `Entity/ImportRunError.cs` | at most 1,000 per run | A row the importer rejected |

Five tables, five entities, three configurations. There is no user or API-client table: the API is open.

## Relationships and delete behaviour

| Child | Parent | Intended | Generated | Why |
|---|---|---|---|---|
| `Provider.LastImportRunId` | `ImportRun` | Restrict | Restrict | An import run is the history of what loaded a provider |
| `ProviderTaxonomy.ProviderId` | `Provider` | Cascade | Restrict | Owned child. `ContextBase` forces `Restrict`, so the importer deletes a provider's taxonomy rows itself |
| `ImportRunError.ImportRunId` | `ImportRun` | Cascade | Restrict | Owned child, same reason |

`ProviderTaxonomy.TaxonomyCode` has **no** foreign key to `Taxonomy` on purpose: an NPPES code can be
missing from a given NUCC version, and the provider data must load regardless.

## `Provider`

| Column | Type | Source NPPES column | Index |
|---|---|---|---|
| `Id` | uuid PK | | `pk_provider` |
| `Npi` | varchar(10) | `NPI` | unique |
| `EntityType` | int enum | `Entity Type Code` | yes, check constraint |
| `LastName` | varchar(35)? | `Provider Last Name (Legal Name)` | composite `ProviderName(LastName, FirstName)`; trigram (script) |
| `FirstName` | varchar(35)? | `Provider First Name` | composite `ProviderName`; trigram (script) |
| `MiddleName` | varchar(20)? | `Provider Middle Name` | |
| `NameSuffix` | varchar(5)? | `Provider Name Suffix Text` | |
| `OrganizationName` | varchar(100)? | `Provider Organization Name (Legal Business Name)` | yes; trigram (script) |
| `Credential` | varchar(20)? | `Provider Credential Text` (as written, `M.D.`) | |
| `CredentialNormalized` | varchar(20)? | **derived** (`M.D.` becomes `MD`) | yes |
| `Sex` | int enum | `Provider Sex Code` | check constraint |
| `OtherLastName` | varchar(35)? | `Provider Other Last Name` | trigram (script) |
| `OtherFirstName` | varchar(35)? | `Provider Other First Name` | |
| `OtherNameType` | int enum? | `Provider Other Last Name Type Code` | |
| `PracticeAddressLine1` / `Line2` | varchar(55)? | practice location lines | |
| `PracticeCity` | varchar(40)? | practice city | composite `PracticeLocation(PracticeState, PracticeCity)` |
| `PracticeState` | varchar(40)? | practice state (2-letter code in the US, free text abroad) | composite `PracticeLocation` |
| `PracticePostalCode` | varchar(20)? | practice postal code, raw | |
| `PracticePostalCode5` | varchar(5)? | **derived** (first 5 digits, US) | yes |
| `PracticeCountryCode` | varchar(2)? | practice country | |
| `PracticePhone` | varchar(20)? | practice phone, digits only | |
| `MailingAddressLine1` / `Line2` | varchar(55)? | mailing address lines | |
| `MailingCity` | varchar(40)? | mailing city | composite `MailingLocation(MailingState, MailingCity)` |
| `MailingState` | varchar(40)? | mailing state | composite `MailingLocation` |
| `MailingPostalCode` | varchar(20)? | mailing postal code | |
| `MailingPhone` | varchar(20)? | mailing phone, digits only | |
| `AuthorizedOfficialFirstName` / `LastName` | varchar(35)? | authorized official (organisations) | |
| `AuthorizedOfficialTitle` | varchar(35)? | `Authorized Official Title or Position` | |
| `AuthorizedOfficialPhone` | varchar(20)? | authorized official phone, digits only | |
| `PrimaryTaxonomyCode` | varchar(10)? | **derived** (the slot flagged `Y`) | yes |
| `EnumerationDate` | timestamptz? | `Provider Enumeration Date` | |
| `LastUpdateDate` | timestamptz? | `Last Update Date` | yes |
| `CertificationDate` | timestamptz? | `Certification Date` | |
| `DeactivationDate` | timestamptz? | `NPI Deactivation Date` | yes |
| `ReactivationDate` | timestamptz? | `NPI Reactivation Date` | |
| `SourceHash` | varchar(44) | **derived** (Base64 SHA-256 of the normalised row) | |
| `LastImportRunId` | uuid FK | | yes |
| audit columns | | `created_by`, `created_timestamp`, `modified_by`, `modified_timestamp` | |

`IsActive` is `[NotMapped]`: `DeactivationDate == null || ReactivationDate > DeactivationDate`.

### Derived columns

`CredentialNormalized`, `PracticePostalCode5`, `PrimaryTaxonomyCode` and `SourceHash` are a documented
denormalised cache, the exception the standard allows for derived values. The importer computes them
while parsing and writes them **in the same statement** as the values they come from. Do not compute
them anywhere else, and do not "fix" them into computed properties: the point is an index.

## `ProviderTaxonomy`

| Column | Type | Source | Index |
|---|---|---|---|
| `Id` | uuid PK | | |
| `ProviderId` | uuid FK | | yes |
| `Slot` | int | `n` in `..._n`, 1 to 15 | |
| `TaxonomyCode` | varchar(10) | `Healthcare Provider Taxonomy Code_n` | yes |
| `LicenseNumber` | varchar(20)? | `Provider License Number_n` | composite `License(LicenseStateCode, LicenseNumber)` |
| `LicenseStateCode` | varchar(2)? | `Provider License Number State Code_n` | composite `License` |
| `IsPrimary` | bool | `Healthcare Provider Primary Taxonomy Switch_n` = `Y` | |

## `Taxonomy` (NUCC)

`Code` varchar(10) unique, `Grouping` varchar(150)?, `Classification` varchar(150), `Specialization`
varchar(150)?, `DisplayName` varchar(300), `Section` varchar(20)? (`Individual` / `Non-Individual`).

## `ImportRun` and `ImportRunError`

`ImportRun`: `FileName` varchar(260), `FileKind` enum, `FileSizeBytes` bigint, `StartedTimestamp`,
`FinishedTimestamp?`, `Status` enum (indexed), `RowsRead`, `Inserted`, `Updated`, `Unchanged`,
`Rejected` (all int, required), `Message` text?.
`ImportRunError`: `ImportRunId` FK (indexed), `RowNumber` int, `Npi` varchar(10)?, `Message` varchar(2000).

## Enums

Stored as `integer` with a check constraint (`[EnumConstraint]`), defined in `Nullref.NpiData.Domain.Types`.

| Enum | Column | Values |
|---|---|---|
| `NpiEntityTypeConstants` | `provider.entity_type` | Unknown 0, Individual 1, Organization 2 |
| `ProviderSexConstants` | `provider.sex` | Unknown 0, Male 1, Female 2, NotSpecified 3 |
| `ProviderOtherNameTypeConstants` | `provider.other_name_type` | Unknown 0, FormerName 1, ProfessionalName 2, DoingBusinessAs 3, FormerLegalBusinessName 4, Other 5 |
| `ImportRunStatusConstants` | `import_run.status` | Unknown 0, Running 1, Succeeded 2, Failed 3 |
| `ImportFileKindConstants` | `import_run.file_kind` | Unknown 0, NppesFull 1, NppesWeekly 2, NuccTaxonomy 3 |

`ProviderSearchAddressConstants` and `ProviderStatusFilterConstants` are search filters only and are not stored.

## Indexes EF cannot express

Created by the migration runner from `Scripts/Always/*.sql` (step 4): the `pg_trgm` extension, GIN trigram
indexes on `provider` over `last_name`, `first_name`, `organization_name` and `other_last_name`
(`COLLATE "C"`), and the unlogged `stage.*` tables the importer loads into.
