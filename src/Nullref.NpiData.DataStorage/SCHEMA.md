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
| `EntityType` | int enum | `Entity Type Code` | yes |
| `LastName` | varchar(35)? | `Provider Last Name (Legal Name)` | composite `ProviderName(LastName, FirstName)`; trigram (script) |
| `FirstName` | varchar(35)? | `Provider First Name` | composite `ProviderName`; trigram (script) |
| `MiddleName` | varchar(20)? | `Provider Middle Name` | |
| `NameSuffix` | varchar(5)? | `Provider Name Suffix Text` | |
| `OrganizationName` | varchar(100)? | `Provider Organization Name (Legal Business Name)` | yes; trigram (script) |
| `Credential` | varchar(20)? | `Provider Credential Text` (as written, `M.D.`) | |
| `CredentialNormalized` | varchar(20)? | **derived** (`M.D.` becomes `MD`) | yes |
| `Sex` | int enum | `Provider Sex Code` | |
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
`Rejected`, `TotalProviders`, `IndividualCount`, `OrganizationCount` (all int, required; the three provider counts default to 0, are written by the importer when a run succeeds and back-filled for the latest finished NPPES run by script `040_import_run_counts.sql`; they feed the home-page stats), `Unmatched` int (required, default 0: enrichment runs only, rows whose NPI is not in `provider`, skipped), `SourceAsOfDate` timestamptz? (the date the publisher states for the file), `SourceDataYear` int? (yearly datasets), `SourceUrl` varchar(500)? (where the file came from), `Message` text?.
`ImportRunError`: `ImportRunId` FK (indexed), `RowNumber` int, `Npi` varchar(10)?, `Message` varchar(2000).

## Enums

Stored as `integer`, defined in `Nullref.NpiData.Domain.Types`. Each carries `[EnumConstraint]`, but `Nullref.EFCore.Extensions` 2026.922.700 emits **no** check constraint (the generated migration has none), so the database does not reject an out-of-range value; the attribute is a declaration of intent.

| Enum | Column | Values |
|---|---|---|
| `NpiEntityTypeConstants` | `provider.entity_type` | Unknown 0, Individual 1, Organization 2 |
| `ProviderSexConstants` | `provider.sex` | Unknown 0, Male 1, Female 2, NotSpecified 3 |
| `ProviderOtherNameTypeConstants` | `provider.other_name_type` | Unknown 0, FormerName 1, ProfessionalName 2, DoingBusinessAs 3, FormerLegalBusinessName 4, Other 5 |
| `ImportRunStatusConstants` | `import_run.status` | Unknown 0, Running 1, Succeeded 2, Failed 3 |
| `ImportFileKindConstants` | `import_run.file_kind` | Unknown 0, NppesFull 1, NppesWeekly 2, NuccTaxonomy 3, then the enrichment sources of PLAN-provider-enrichment.md: CmsClinicians 4, CmsFacilityAffiliation 5, CmsFacility 6, OigLeie 7, CmsPublicEnrollment 8, CmsOrderReferring 9, CmsOptOut 10, CmsRevoked 11, CmsUtilizationByProvider 12, CmsUtilizationByService 13, CmsPartDByProvider 14, NullrefGeolocation 15, HrsaHpsa 16, CmsOpenPayments 17, StateBoardTx 18, StateBoardCa 19, CensusZctaCounty 20 (append-only; no database check constraint, so a new value needs no migration) |

`ProviderSearchAddressConstants` and `ProviderStatusFilterConstants` are search filters only and are not stored.

## Indexes EF cannot express

Created by the migration runner from `Scripts/Always/*.sql` (embedded, run in file-name order, idempotent):

| Script | Creates |
|---|---|
| `010_extensions.sql` | the `pg_trgm` extension |
| `020_trigram_indexes.sql` | GIN trigram indexes `ix_provider_last_name_trgm`, `ix_provider_first_name_trgm`, `ix_provider_organization_name_trgm`, `ix_provider_other_last_name_trgm`, each over `(column COLLATE "C") gin_trgm_ops` |
| `030_stage_tables.sql` | schema `stage` with unlogged `stage.provider` (`LIKE public.provider`) and `stage.provider_taxonomy`, dropped and recreated on every run |

The trigram indexes are over `COLLATE "C"` because the columns carry the non-deterministic `ci_collation`, which
PostgreSQL refuses for `LIKE`/`ILIKE`. The service layer's `WhereContainsCi` / `WhereStartsWithCi` compare
`Collate(column, 'C') ILIKE pattern`, and only an index over that same expression can serve it.

## Generated indexes you did not ask for

`[PrimaryKeyExtended(clustered: false)]` (the standard's primary-key attribute) makes `Nullref.EFCore.Extensions`
create an extra non-unique index on every `id` column (`IX_Provider_Id`, `IX_ProviderTaxonomy_Id`, ...) next to
the primary key. On the two big tables that is about 21 million redundant index entries. They are the standard's
price, not a choice made here; do not hand-drop them from a migration (the snapshot would disagree).
