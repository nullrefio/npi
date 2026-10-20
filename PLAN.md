# Nullref.NpiData: implementation plan

This plan moves NPI data out of Locumfy into a separate platform. The platform has its own PostgreSQL database, a CSV import tool, a feature-sliced service layer, a versioned REST API that is **open** (no authentication), and a **public React website** where anyone can look up an NPI or search providers across many dimensions. It follows `C:\code\standards.md`, and it copies the structure of `C:\code\jacksontherapy` wherever the standard leaves a choice open.

Read order for whoever implements this: `C:\code\standards.md`, then `C:\code\jacksontherapy\src\AGENTS.md`, then this file. If this plan and the standard disagree, **stop and ask**. Don't improvise.

---

## 0. What exists today (Locumfy)

| Where | What |
|---|---|
| `Nullref.Locumfy.DataProvider.DataStorage/Entity/NpiData.cs` | One table, `NpiData(int Id, string NPI, byte[] Data)`. `Data` is a **gzipped JSON blob** of `NpiFullDataModel`, so nothing in it can be queried. |
| `Nullref.Locumfy.DataProvider.Services.Core/SharedModels/Models.cs` | `NpiFullDataModel` (name, mailing address, phone, credential, DEA, Medicare, gender, enumeration, last-update, certification and deactivation fields, plus `List<NpiStateLicense>`) |
| `Nullref.Locumfy.TestHarness/NpiUtilities.cs` | `MassImportNPI` / `MassImportNPI2`. Uses CsvHelper and one `Task` + `SaveChanges` per row against **SQL Server**. Insert-only: an NPI that is already loaded is never refreshed. Reads only the mailing address, and pulls DEA/Medicare out of `Other Provider Identifier Issuer_n`. |
| `CandidateService.Npi.cs` | `CreateAccountWithNpi`: the NPI must exist and the last name must match, otherwise a generic 422. `GetMyNpiData` returns the caller's NPI record. |
| `EmployerService.Candidates.cs` | `GetCandidateNpiData(candidateId)` |
| `CandidateController` / `EmployerController` | `POST create-account-npi`, `GetMyNpiData`, `GetCandidateNpiData` |
| `OperationalHealthService` (AdminCore) | Reads NPI data for health reporting |

Locumfy's own notes in `MassImportNPI2` already point to what is missing: entity type, deactivation and reactivation dates, the **practice** address, and taxonomies. All four are in the new schema.

---

## 1. Decisions to confirm before step 1

Each item has a recommendation. The plan is written assuming the recommendation is accepted.

| # | Decision | Recommendation |
|---|---|---|
| D1 | **API auth** | **Decided: none.** The API is completely open, with no token and no login, for the website, Locumfy and anyone else. NPPES is a public CMS registry, so nothing here is private. Abuse is handled by a per-IP rate limiter and capped page sizes instead. See §6, step 10. |
| D8 | Website stack | **Decided:** a public website. "React Native" is read here as **React for the web**, the same stack as jacksontherapy's website (React 18 + Vite + TypeScript + TanStack Query + react-router). React Native itself builds phone apps. If you meant React Native / Expo (iOS, Android and web from one codebase), say so and step 12 changes. |
| D2 | API project name | `Nullref.NpiData.RestApi`. There is no website, and the standard's project set allows `RestApi`. Use `WebsiteApi` instead if you want an exact jacksontherapy match. |
| D3 | Service project name | You asked for `Nullref.NpiData.ServiceCore`, "like jacksontherapy". Jacksontherapy actually uses `…DataStorage.Services.Core`, so this plan uses **`Nullref.NpiData.DataStorage.Services.Core`**. Say if you want the shorter name. |
| D4 | NUCC taxonomy lookup (code → "Family Medicine" etc.) | Yes, as **step 6**. It is not in the NPPES file. It is a small CSV from nucc.org, loaded by the same import tool. Without it, a taxonomy code can't be shown as a specialty name. |
| D5 | Other NPPES monthly files (`othername_pfile`, `pl_pfile` secondary practice locations, `endpoint_pfile`) | Out of scope. Not needed for search. |
| D6 | Nullref package pins | Use the same pins as jacksontherapy (`2026.922.700`, CommandQueryGenerator `2026.922.2158`). Newer builds (`2026.930.605`) are on the feed. Upgrade on purpose later, not by drift. |
| D7 | Locumfy cutover | Do it as **phase 3**, after the NPI API is live and loaded. Locumfy keeps working on its own table until then. |

---

## 2. Target solution layout

```
C:\code\npi\
  AGENTS.md  CLAUDE.md (pointer only)  .gitattributes  .gitignore  PLAN.md
  rebuild-db.bat                         ← drop/create DB, run migration runner (like jacksontherapy)
  src\
    NpiData.slnx
    AGENTS.md  CLAUDE.md
    Directory.Packages.props  global.json  nuget.config  .editorconfig
    Nullref.NpiData.Domain.Types\
    Nullref.NpiData.Infrastructure\
    Nullref.NpiData.Infrastructure.Tests\
    Nullref.NpiData.DataStorage\                       ← entities, configurations, DataContext, SCHEMA.md
    Nullref.NpiData.DataStorage.Migrations\            ← design-time factory, migrations, runner (Exe), Scripts\
    Nullref.NpiData.DataStorage.Services.Core\
    Nullref.NpiData.DataStorage.Services.Core.Tests\
    Nullref.NpiData.Import\                            ← console Exe: profile / import / import-taxonomy
    Nullref.NpiData.Import.Tests\
    Nullref.NpiData.MockData\                          ← class library; small deterministic provider fixture for tests
    Nullref.NpiData.RestApi\
    Nullref.NpiData.RestApi.Tests\
    Nullref.NpiData.RestApi.ValidatorTests\
    Nullref.NpiData.Website\                           ← React 18 + Vite public search site (npm, not in the .slnx)
    Nullref.NpiData.ApiClient\                         ← phase 3, generated NuGet client for Locumfy
```

Dependency order is **Domain.Types ← Infrastructure ← DataStorage ← DataStorage.Services.Core ← RestApi**. Alongside that:

- Migrations ← DataStorage
- Import ← DataStorage + Infrastructure. It does **not** reference Services.Core (see §5).
- MockData ← DataStorage + Infrastructure
- each `*.Tests` project references what it covers, plus MockData

There is no `MockData.TestHarness`. The importer with `--limit` plus the checked-in sample CSV does that job. Record this as a deliberate deviation.

---

## 3. Database design

### 3.0 What the real file contains (full scan, `docs/npi-profile.md`)

| Fact | Value |
|---|---|
| Rows | **9,551,447**, every one with exactly 330 columns |
| Individuals (type 1) | 7,280,346 |
| Organizations (type 2) | 1,927,780 |
| Deactivated, NPI-only rows (blank type, only NPI + deactivation date) | 343,321 |
| Taxonomies per provider | 0 slots: 343k (the deactivated rows); **1 slot: 7.46M**; 2: 1.22M; 3+: 0.53M. 11.95M taxonomy cells in total. |
| Licenses | 7.5M cells, paired with taxonomy slots |
| Other Provider Identifier slots | 84% of rows have none. **2.76M identifier cells** in total, up to 50 per provider. Type codes are only `01` (other) and `05` (Medicaid, 1.4M). The issuer is free text with 155,922 distinct spellings. |

### 3.1 What is kept and what is ignored

**Everything with real data is kept. NPPES is a public registry, so nothing is left out for privacy.** That includes mailing addresses, fax numbers, former and maiden names, sex, other and Medicaid identifiers, authorized-official details and the organization flags.

The layout follows one rule:
- **Every one-per-provider field is a column on `Provider`.**
- **Only the repeating groups become child tables:** taxonomies/licenses (15 slots) and other identifiers (50 slots).

**325 of 330 columns are imported. Only these 5 are ignored, because they hold no information in the public file:**

| Ignored column | What the full scan found |
|---|---|
| `Employer Identification Number (EIN)` | Always `<UNAVAIL>` (suppressed by CMS) |
| `Parent Organization TIN` | Always `<UNAVAIL>` |
| `Provider Other Organization Name` | Always `<UNAVAIL>` |
| `Provider Other Organization Name Type Code` | Always `6`, and only alongside the `<UNAVAIL>` above |
| `NPI Deactivation Reason Code` | Never filled (0 of 9.55M rows) |

They stay in the header contract. If CMS ever starts filling one, step 1's profiler shows it and the column can be added (§3.5).

Max lengths below are the **observed** maxima from the scan, rounded up, where those exceed the NPPES spec. For example, organization name is 100 (spec 70), first name is 35 (spec 20), parent organization name is 100, and taxonomy group is 50.

### 3.2 Enums (`Nullref.NpiData.Domain.Types`)

All are int-backed, start with `Unknown = 0`, carry `[Display]`/`[Description]`, and are append-only. Where NPPES has a numeric code, the enum value equals that code.

| Enum | Members (source code in the file) |
|---|---|
| `NpiEntityTypeConstants` | Unknown 0 (blank), Individual 1 (`1`), Organization 2 (`2`) |
| `ProviderSexConstants` | Unknown 0 (`U` or blank), Male 1 (`M`), Female 2 (`F`), NotSpecified 3 (`X`, 38k rows) |
| `ProviderOtherNameTypeConstants` | Unknown 0, FormerName 1, ProfessionalName 2, DoingBusinessAs 3, FormerLegalBusinessName 4, Other 5 (observed: 1, 5, 2, 3) |
| `OtherProviderIdentifierTypeConstants` | Unknown 0, Other 1 (`01`), MedicareUpin 2, MedicareId 4, Medicaid 5 (`05`), MedicareOscarCertification 6, MedicareNsc 7, MedicarePin 8. Only `01` and `05` occur in the current file; the rest are the NPPES code set, kept so an older or future file still maps. |
| `ProviderSearchAddressConstants` | Unknown 0, PracticeLocation 1, Mailing 2, Any 3 (a search filter only) |
| `ProviderStatusFilterConstants` | Unknown 0, Active 1, Deactivated 2, All 3 (a search filter only) |
| `ImportRunStatusConstants` | Unknown 0, Running 1, Succeeded 2, Failed 3 |
| `ImportFileKindConstants` | Unknown 0, NppesFull 1, NppesWeekly 2, NuccTaxonomy 3 |
| `DatabaseConstantValues` | `CollationName = "ci_collation"` |

### 3.3 Tables

Normalization applied on import:
- trim
- empty → null
- `<UNAVAIL>` → null
- `MM/dd/yyyy` → UTC `DateTime`
- phone/fax → digits only
- Y/N → bool, with `X` → null

**`Provider`**: one row per NPI, about 9.55M rows (`AuditableEntityBase`). It is a wide table, but every column is a one-per-provider fact.

*Identity and name*

| Property | Type / length | Source column | Notes |
|---|---|---|---|
| `Npi` | string 10 | `NPI` | `[Indexed(isUnique:true)]` |
| `EntityType` | enum | `Entity Type Code` | `[Indexed]`, `[EnumConstraint]` |
| `ReplacementNpi` | string? 10 | `Replacement NPI` | 82 rows |
| `OrganizationName` | string? 100 | `Provider Organization Name (Legal Business Name)` | `[Indexed]`. Trigram index. |
| `LastName` | string? 35 | `Provider Last Name (Legal Name)` | Named composite `ProviderName(LastName, FirstName)`. Trigram index. |
| `FirstName` | string? 35 | `Provider First Name` | |
| `MiddleName` | string? 20 | `Provider Middle Name` | |
| `NamePrefix` | string? 5 | `Provider Name Prefix Text` | `DR.`, `MRS.` … |
| `NameSuffix` | string? 5 | `Provider Name Suffix Text` | `JR.`, `III` … |
| `Credential` | string? 20 | `Provider Credential Text` | As written (`M.D.`) |
| `CredentialNormalized` | string? 20 | (computed) | `M.D.` → `MD`. `[Indexed]`. A documented denormalized search column. |
| `Sex` | enum | `Provider Sex Code` | |

*Other name (former, maiden, professional, DBA). The file carries at most one per provider.*

| Property | Type / length | Source column | Notes |
|---|---|---|---|
| `OtherNameType` | enum? | `Provider Other Last Name Type Code` | |
| `OtherLastName` | string? 35 | `Provider Other Last Name` | Trigram index, for "search former names" |
| `OtherFirstName` | string? 35 | `Provider Other First Name` | |
| `OtherMiddleName` | string? 20 | `Provider Other Middle Name` | |
| `OtherNamePrefix` / `OtherNameSuffix` | string? 5 | `Provider Other Name Prefix/Suffix Text` | |
| `OtherCredential` | string? 20 | `Provider Other Credential Text` | |

*Mailing address*

| Property | Type / length | Source column |
|---|---|---|
| `MailingAddressLine1` / `Line2` | string? 55 | `Provider First/Second Line Business Mailing Address` |
| `MailingCity` | string? 40 | `…Mailing Address City Name` |
| `MailingState` | string? 40 | `…Mailing Address State Name` |
| `MailingPostalCode` | string? 20 | `…Mailing Address Postal Code` |
| `MailingCountryCode` | string? 2 | `…Mailing Address Country Code (If outside U.S.)` |
| `MailingPhone` / `MailingFax` | string? 20 | `…Mailing Address Telephone / Fax Number` |

Indexes: named composite `MailingLocation(MailingState, MailingCity)`.

*Practice location*

| Property | Type / length | Source column | Notes |
|---|---|---|---|
| `PracticeAddressLine1` / `Line2` | string? 55 | `Provider First/Second Line Business Practice Location Address` | |
| `PracticeCity` | string? 40 | `…Practice Location Address City Name` | Named composite `PracticeLocation(PracticeState, PracticeCity)` |
| `PracticeState` | string? 40 | `…State Name` | A 2-letter code for US addresses, free text abroad |
| `PracticePostalCode` | string? 20 | `…Postal Code` | raw (`303421234`) |
| `PracticePostalCode5` | string? 5 | (computed) | First 5 digits when US. `[Indexed]`. Derived. |
| `PracticeCountryCode` | string? 2 | `…Country Code (If outside U.S.)` | |
| `PracticePhone` / `PracticeFax` | string? 20 | `…Telephone / Fax Number` | digits |

*Dates and status*

| Property | Type | Source column | Notes |
|---|---|---|---|
| `EnumerationDate` | DateTime? | `Provider Enumeration Date` | |
| `LastUpdateDate` | DateTime? | `Last Update Date` | `[Indexed]` |
| `CertificationDate` | DateTime? | `Certification Date` | |
| `DeactivationDate` | DateTime? | `NPI Deactivation Date` | `[Indexed]` |
| `ReactivationDate` | DateTime? | `NPI Reactivation Date` | |
| `IsActive` | `[NotMapped]` | | `DeactivationDate == null \|\| ReactivationDate > DeactivationDate` |

*Organization details*

| Property | Type / length | Source column |
|---|---|---|
| `IsSoleProprietor` | bool? | `Is Sole Proprietor` (individuals) |
| `IsOrganizationSubpart` | bool? | `Is Organization Subpart` |
| `ParentOrganizationName` | string? 100 | `Parent Organization LBN`. Trigram index. |
| `AuthorizedOfficialLastName` | string? 35 | `Authorized Official Last Name` |
| `AuthorizedOfficialFirstName` | string? 35 | `Authorized Official First Name` |
| `AuthorizedOfficialMiddleName` | string? 20 | `Authorized Official Middle Name` |
| `AuthorizedOfficialNamePrefix` / `NameSuffix` | string? 5 | `Authorized Official Name Prefix/Suffix Text` |
| `AuthorizedOfficialCredential` | string? 20 | `Authorized Official Credential Text` |
| `AuthorizedOfficialTitle` | string? 35 | `Authorized Official Title or Position` |
| `AuthorizedOfficialPhone` | string? 20 | `Authorized Official Telephone Number` |

*Technical*

| Property | Type | Notes |
|---|---|---|
| `PrimaryTaxonomyCode` | string? 10 | Copied from the taxonomy slot with switch `Y`. `[Indexed]`. Derived. 78% of providers have only one taxonomy, so most specialty searches never touch the child table. |
| `SourceHash` | string 44 | Base64 SHA-256 of the normalized row, including its child rows. The importer's change detector. |
| `LastImportRunId` | Guid | `[Required][Indexed]`. FK to `ImportRun`, `Restrict` |

**`ProviderTaxonomy`**: one row per non-empty slot, about 11.95M rows (`AuditableEntityBase`)

| Property | Type / length | Source (n = 1..15) | Notes |
|---|---|---|---|
| `ProviderId` | Guid | | FK, `Cascade` (owned), `[Indexed]` |
| `Slot` | int | n | |
| `TaxonomyCode` | string 10 | `Healthcare Provider Taxonomy Code_n` | `[Indexed]` |
| `LicenseNumber` | string? 20 | `Provider License Number_n` | Named composite `License(LicenseStateCode, LicenseNumber)` |
| `LicenseStateCode` | string? 2 | `Provider License Number State Code_n` | |
| `IsPrimary` | bool | `Healthcare Provider Primary Taxonomy Switch_n` = `Y` | |
| `TaxonomyGroup` | string? 50 | `Healthcare Provider Taxonomy Group_n` | Group-practice marker (`193200000X MULTI-SPECIALTY GROUP` …) |

**`ProviderIdentifier`**: one row per non-empty "Other Provider Identifier" slot, about 2.76M rows (`AuditableEntityBase`)

| Property | Type / length | Source (n = 1..50) | Notes |
|---|---|---|---|
| `ProviderId` | Guid | | FK, `Cascade`, `[Indexed]` |
| `Slot` | int | n | |
| `Identifier` | string 20 | `Other Provider Identifier_n` | `[Indexed]` |
| `IdentifierType` | enum | `Other Provider Identifier Type Code_n` | `01` Other, `05` Medicaid |
| `State` | string? 2 | `Other Provider Identifier State_n` | |
| `Issuer` | string? 80 | `Other Provider Identifier Issuer_n` | Free text, kept as written |

**`Taxonomy`** (step 6, NUCC lookup): `Code` 10 (unique), `Grouping`, `Classification`, `Specialization`, `DisplayName`, `Section`. No FK from `ProviderTaxonomy`, because an NPPES code can be missing from a given NUCC version. The service joins on `Code`.

**`ImportRun`**: `FileName`, `FileKind` enum, `FileSizeBytes` (long), `StartedTimestamp`, `FinishedTimestamp?`, `Status` enum, `RowsRead`, `Inserted`, `Updated`, `Unchanged`, `Rejected`, `TotalProviders`, `IndividualCount`, `OrganizationCount` (all `[Required]`), `Message` (unbounded). The three counts are the providers in the database when the run finished, counted once by the importer so the home page can show the size of the registry; `Scripts/Always/040_import_run_counts.sql` fills them for a run that finished before they existed, and only touches the big table in that case.

**`ImportRunError`**: `ImportRunId` (FK, Cascade), `RowNumber`, `Npi?`, `Message`. Capped at 1,000 rows per run.

That is **3 data tables, 1 lookup and 2 bookkeeping tables**. There is no user or API-client table, because the API is open (D1).

`CredentialNormalized`, `PracticePostalCode5` and `PrimaryTaxonomyCode` are derived columns. The importer writes them **in the same statement as their source values**, which is the standard's allowed exception for a documented denormalized cache. List them in `SCHEMA.md`.

### 3.4 Indexes that EF can't express

These are embedded SQL scripts run by the migration runner, in `Scripts/Always/*.sql`. Each is idempotent.

- `CREATE EXTENSION IF NOT EXISTS pg_trgm;`
- GIN trigram indexes on `provider` over `(last_name COLLATE "C")`, `(first_name COLLATE "C")`, `(organization_name COLLATE "C")`, `(other_last_name COLLATE "C")` and `(parent_organization_name COLLATE "C")`. Their purpose is to make `WhereContainsCi` / `WhereStartsWithCi` (`ILIKE` on `Collate(col,"C")`) use an index instead of scanning 9.5M rows. **Verify with `EXPLAIN`** and record the result in `DataStorage/AGENTS.md`.
- Staging tables for the importer, in schema `stage`: `stage.provider`, `stage.provider_taxonomy` and `stage.provider_identifier`. They are `UNLOGGED`, have no constraints, and are not in the EF model (see §5).

### 3.5 Adding a column later

Every column is in the header contract (`NppesColumns.Expected`), including the 5 ignored ones. Adding one takes three changes in one commit:
1. an entity property
2. a mapper line
3. a migration

Then run a full re-import. The hash changes for every row, so every provider is rewritten.

---

## 4. Phase 1: scaffold and data layer

### Step 1: Profile the real file (**done 2026-10-03**)
A full scan of `C:\code\npidata_pfile_20050523-20260510.csv` is committed as `docs/npi-profile.md`. It covers row and entity counts, fill rate and max length for every column, slot usage for taxonomies and identifiers, and the distinct values of every code column. §3 is built from it.

When the C# importer exists, give it a `profile` command that produces the same report. Its row count must match: **9,551,447**. Re-run it whenever CMS changes the file format.

### Step 2: Solution skeleton
1. Under `src/`, copy these from jacksontherapy and adjust the names: `NpiData.slnx`, `global.json`, `nuget.config` (the `nullref-local` feed at `C:\code\nullref-nuget`), `.editorconfig`, and `Directory.Packages.props`. Keep only the packages that are used, and add `CsvHelper`.
2. Add `.gitattributes` (CRLF; LF for `*.sh`, `*.yml`) and `.gitignore` (ignore `appsettings.development.json`).
3. Create the projects from §2. Every csproj needs `net10.0`, `Nullable`, `ImplicitUsings`, `InternalsVisibleTo $(AssemblyName).Tests` and a `GlobalUsings.cs`. Services.Core and RestApi get the alias `global using DbEntity = Nullref.NpiData.DataStorage.Entity;`.
4. `Domain.Types`: the §3.2 enums and `DatabaseConstantValues`.
5. `Infrastructure`: copy `StandardConfigExtensions`, `ServiceInstallerBase`, `AutoTrimAttribute`, `ValidatableObjectExtensions`, `NodaTimeModelBinders` and `SecureToken` (needed for the D1 key hashing) from jacksontherapy. Leave out password, JWT, Hirehub and slug code.
6. Add `AGENTS.md` and a `CLAUDE.md` pointer to the root, to `src/` and to every project (standard §27).

**Done when:** `dotnet build NpiData.slnx` is clean.

### Step 3: Entities, configurations, context
1. Create the §3.3 entities in `DataStorage/Entity/`, one per file. Each has nested `MaxLengthValues`, `[Required]` on value types, `[Indexed]` attributes and `{Entity}List` navigations.
2. In `Configuration/`, add the relationships for each child with `OnDelete` chosen and commented. Note that `ContextBase` forces `Restrict`, so the importer deletes children itself (§5). No `HasIndex`, no `ToTable`, no `HasData`.
3. Build `DataContext.cs` from the jacksontherapy template.
4. Add `DataContextOptionsExtensions.UseNpiDataNpgsql(connStr, loggerFactory?)` with the `SlowQueryInterceptor`.
5. Write `SCHEMA.md`: every table, column, index and delete behavior.

**Done when:** a smoke test builds the context, which catches missing `MaxLength`/`Required`.

### Step 4: Migrations project and runner
1. `DataStorage.Migrations` (Exe) gets:
   - `DesignTimeDbContextFactory`, reading `POSTGRES_CONNECTION_STRING`
   - the `Program.cs` runner: Serilog, `StandardConfig`, `MigrateAsync`, then the embedded `Scripts/Always/*.sql` (§3.4)
   - `appsettings.json` with an empty `ConnectionStrings:Default`
2. Run `dotnet ef migrations add InitialCreate`. Move the `[DbContext]`/`[Migration]` attributes onto the class, delete `.Designer.cs`, and commit the snapshot.
3. **Read the generated SQL.** Check the snake-case names, the unique `npi` index, the composite indexes, the enum check constraints and the `numeric` columns (there should be none).
4. Add `rebuild-db.bat` at the root, modeled on jacksontherapy's: drop/create `npidata`, then run the runner.

**Done when:** the runner applies `InitialCreate` and the scripts to an empty PostgreSQL 16 database, and the model differ reports zero pending operations.

---

## 5. Phase 1 (continued): the importer

`Nullref.NpiData.Import` is a console Exe with Serilog and `StandardConfig`. Its commands:

```
dotnet run --project Nullref.NpiData.Import -- profile  --file <csv>
dotnet run --project Nullref.NpiData.Import -- import   --file <csv> [--limit N] [--dry-run]
dotnet run --project Nullref.NpiData.Import -- import-taxonomy --file <nucc.csv>   (step 6)
```

**Deliberate deviation, to be recorded in `AGENTS.md`:** the importer writes with **Npgsql binary `COPY` and set-based SQL**, not through EF `SaveChanges` or the service layer. The file has millions of providers and several child rows each, so per-entity change tracking is not an option. Locumfy's one-`SaveChanges`-per-row approach is exactly what this replaces. EF is still used for the `ImportRun` row and for reading table and column names from the model, so that renames can't drift.

### Step 5: Build the importer

1. **Header contract.** Keep `NppesColumns.Expected` as the full list of header names, and the old-name aliases (`Provider Gender Code` → `Provider Sex Code`). Before reading any data row, fail fast with a clear message if a column is missing or unknown. A format change then stops the import instead of silently skipping data.
2. **Streaming parse.** Use CsvHelper with field access by header index, resolved once. Read row by row with constant memory. Each row is mapped to an in-memory `NppesRow` record (Provider + children), with the §3.1 normalization applied. Rows that fail are written to `ImportRunError` (capped) and counted. They don't stop the run.
3. **Hash.** Compute `SourceHash` over the normalized row, children included, in a fixed order.
4. **Stage.** `TRUNCATE` the `stage.*` tables. Binary `COPY` providers into `stage.provider` (with a new `Guid` per row), and the non-empty taxonomy and identifier slots into `stage.provider_taxonomy` / `stage.provider_identifier`, keyed by NPI. All columns except the 5 ignored ones (§3.1) are read.
5. **Merge, in NPI-range chunks.** Each chunk is its own transaction (e.g. 250k NPIs), which keeps the run re-runnable and shows progress.
   - Insert NPIs that are new.
   - Update providers whose `source_hash` changed. Set `last_import_run_id` and `modified_*`.
   - The search-projection columns (`credential_normalized`, `practice_postal_code5`, `primary_taxonomy_code`) are computed in C# while parsing. They are staged with the provider row, so they always change in the same statement as their source.
   - For new or changed providers, `DELETE` their `provider_taxonomy` and `provider_identifier` rows, then `INSERT` them from stage, joined to `provider.id`.
   - Count unchanged rows, then touch nothing else.
6. **Audit columns.** `COPY` bypasses `ContextBase`, so the importer sets `created_by`/`modified_by` = `"import"`, and sets the timestamps to UTC now from `IDateService`. No `Guid.Empty` and no `MinValue` dates are ever written.
7. **Run record.** `ImportRun` starts as Running with the counts updated per chunk, and ends as Succeeded or Failed with a message. A crash leaves a Failed run. Re-running is safe because of the hash.
8. **Options.** `--limit N` imports the first N rows for development. `--dry-run` parses, validates and stages, but doesn't merge.
9. **Weekly files.** NPPES weekly incremental files share the same layout, so the same command applies them. NPIs are never deleted. A deactivation arrives as a row with `NPI Deactivation Date` set.

### Step 5a: Importer tests (`Nullref.NpiData.Import.Tests`)
- A checked-in `Samples/nppes-sample.csv` with the **real header** and about 20 synthetic rows. Cover:
  - an individual
  - an organization with an authorized official
  - an individual with a credential written with punctuation (`M.D.`)
  - a deactivated row (NPI and dates only)
  - a reactivated row
  - all 15 taxonomy slots
  - `<UNAVAIL>` values becoming null
  - every `Provider Sex Code` value (`M`, `F`, `X`, `U`)
  - a former-name row
  - Medicaid (`05`) and other (`01`) identifiers, including a DEA issuer
  - all 50 identifier slots filled
  - a foreign address
  - a Y/N/X flag
  - malformed dates
- Tests for the header contract (missing column, unknown column, the Gender→Sex alias), the normalizer, the mapping to `NppesRow`, and hash stability.
- Merge SQL needs a real PostgreSQL. As in jacksontherapy, the relational path is checked by hand against PG16 and recorded under "Known gaps". Adding Testcontainers would close that gap, but it is outside the standard's test stack, so ask first.

**Done when:** the full 2026-05 file imports into a clean database. A second run of the same file reports everything Unchanged. The row count matches the profile. Run time is recorded in `Import/AGENTS.md`.

### Step 6: NUCC taxonomy lookup (D4)
`import-taxonomy` loads the NUCC CSV into `Taxonomy` (upsert by `Code`, through EF, since the file has under 1,000 rows). Record the NUCC version used.

---

## 6. Phase 2: service layer and API

### Step 7: Service layer foundation (`Nullref.NpiData.DataStorage.Services.Core`)
1. Copy `ServiceBase` / `DatabaseService` / `IServiceConfiguration` / `ServiceConfiguration` / `UserContextModel` from jacksontherapy. Remove the resolvers and the site-admin helper. Keep `Context`, `LoggerFactory`, `UserContextService` (always anonymous here; it still carries `TrackingId` for log scopes), `LocalCache` and `DateService`.
2. Copy `DbExtensions` from jacksontherapy **as is**:
   - `WhereContainsCi`: Collate C + `ILIKE`, with the in-memory fallback
   - `GetQueryCountCache` / `InvalidateQueryCountCache`: page counts cached in `ICacheProvider` for 3 minutes
3. Add `WhereStartsWithCi`, the same expression-tree shape as `WhereContainsCi` with a `term%` pattern. A prefix match can use the trigram and btree indexes far better than `%term%`.
4. Use `ModelMaxLengthValues` for any composed strings, such as a display name.

### Step 8: Feature slices

Slices go under `Features/<Noun>/{Models,Services,Utilities}`.

- Every model is `: AbstractValidatableModel, IModel`.
- Outputs are `[ReadOnly(true)]` with `internal set`.
- Dates are NodaTime `LocalDate` with `[LocalDateRange]`.
- String lengths reuse the entity constants.
- Mapping lives in `Utilities/Extensions.cs`.
- There is one include helper per entity: `WithProviderIncludes()` for the detail view (uses `AsSplitQuery`), and `WithProviderListIncludes()` for the list view.

#### 8.1 Paging: copy jacksontherapy exactly

Paging uses the `Nullref.Common.ModelBases` / `Nullref.Common.EFFunctional` types, the same as `JobService.Get`:

```csharp
public async Task<PaginatedResponseModel<ProviderListModel>> Get(ProviderListQueryModel query)
{
    query.Validate();
    var lambda = ProviderBaseQuery(query);                  // AsNoTracking + the Where* chain below
    var cacher = lambda.GetQueryCountCache(_serviceConfiguration);

    return await lambda
        .WithProviderListIncludes()
        .Mapper(query, x => x.ToListModel())
        .ApplySort()
        .ToPagedModel(cacher);
}
```

- **`ProviderListQueryModel : PagingCriteriaModel, IValidatableObject, IModel`.** That gives `PageNumber`, `PageSize`, `Search` and `Order` from ModelBases. The default page size is set in the constructor (25). It is capped at `MaxPageSize = 100`.
- **The response is `PaginatedResponseModel<ProviderListModel>`.** It carries the items, the total count and the page metadata. No home-made paging type, and no hand-written `Skip`/`Take`/`CountAsync`.
- **Sorting comes from attributes on `ProviderListModel`:**
  - `[Sortable(IsDefault = true)]` on `LastName`
  - `[Sortable]` on `FirstName`, `OrganizationName`, `PracticeState`, `PracticeCity`, `EnumerationDate` and `LastUpdateDate`
  - `[Sortable(AppendLast = true, MappedField = nameof(DbEntity.Provider.Npi))]` on `Npi`, as a stable tie-break
- **Deep paging is bounded.** `Validate()` rejects `PageNumber * PageSize > 10,000` with a 422 that tells the user to narrow the search. An `OFFSET` into millions of rows is slow, and nobody pages that far.
- **Count cost (changed after timeouts on the full database).** The provider search no longer counts exactly: the count stops at 10,001 (`ProviderService.CountCap`) and the screen shows "10,000+". Other lists still use the text below.
- **Count cost (original).** Paging is always `ToPagedModel(cacher)`: an exact count, cached for 3 minutes, as in jacksontherapy. There is no estimated count (`ToPagedEstimateModel` is not in the pinned Nullref packages, and totals are always exact). The empty search is the broadest one (every active provider). Step 11 measures its count on the full database; if it is too slow, speed the count up (an index, a cheaper predicate) rather than switching to an estimate.

#### 8.2 Multi-dimensional search: `ProviderListQueryModel`

Every dimension can be combined with every other, and all of them are ANDed. Multi-value filters are `List<…>? XFilter`, bound as repeated query keys (`?stateFilter=GA&stateFilter=FL`), and OR within one list. The whole chain is null-safe `Where*` helpers, never `if` blocks.

| Dimension | Property | Matches | Index used |
|---|---|---|---|
| Free text | `Search` (from `PagingCriteriaModel`) | Exactly 10 digits means **an exact NPI**. Anything else is a case-insensitive contains (`WhereContainsCi`) across first, last and organization name. | `npi` unique / trigram |
| NPI | `NpiFilter` (List, ≤100) | exact | `npi` unique |
| Last name | `LastName` | prefix, case-insensitive | trigram + `ProviderName` composite |
| First name | `FirstName` | prefix | `ProviderName` composite |
| Organization name | `OrganizationName` | contains | trigram |
| Entity type | `EntityTypeFilter` (List enum) | Individual / Organization | `entity_type` |
| Credential | `CredentialFilter` (List) | normalized (`M.D.` = `MD`), compared on `CredentialNormalized` | `credential_normalized` |
| Sex | `SexFilter` (List enum) | | none needed (only combined with others) |
| State | `StateFilter` (List of 2-letter codes) | practice location | `PracticeLocation` composite |
| City | `City` | exact, case-insensitive (collation) | `PracticeLocation` composite |
| ZIP | `PostalCode` | first 5 digits | `practice_postal_code5` |
| Which address | `AddressType` (`ProviderSearchAddressConstants`: PracticeLocation default, Mailing, Any) | Applies State/City/ZIP to the practice address, the mailing address, or either | `PracticeLocation` / `MailingLocation` composites |
| Phone / fax | `Phone` | digits, exact. Matches the practice, mailing or authorized-official phone, or either fax. | none, combined with others |
| Taxonomy code | `TaxonomyFilter` (List of codes) | Any taxonomy slot (`EXISTS` on `ProviderTaxonomy`), or only the primary one when `PrimaryTaxonomyOnly = true` (uses `PrimaryTaxonomyCode`) | `taxonomy_code` / `primary_taxonomy_code` |
| Specialty text | `Specialty` | Text such as "cardio" is first resolved to NUCC codes through `ITaxonomyService` (step 6, in memory, cached), then applied as a taxonomy filter | as above |
| License | `LicenseStateCode` + `LicenseNumber` | exact | `License` composite |
| Status | `Status` (`ProviderStatusFilterConstants`, default `Active`) | Active / Deactivated / All, from the deactivation and reactivation dates | `deactivation_date` |
| Enumerated between | `EnumerationDateFrom` / `To` (`LocalDate`) | | `WhereNotNullGreaterThanOrEqual` / `LessThanOrEqual` |
| Updated between | `LastUpdateDateFrom` / `To` (`LocalDate`) | | `last_update_date` |
| Include former/other names | `IncludeOtherNames` (bool) | Last/first name filters and free text also match `OtherLastName`/`OtherFirstName` | trigram on `other_last_name` |
| Other identifier | `OtherIdentifier` (+ optional `OtherIdentifierType`, `OtherIdentifierState`) | exact match on `ProviderIdentifier.Identifier` (for example a Medicaid number), through `EXISTS` | `identifier` |
| Authorized official | `AuthorizedOfficialLastName` | prefix (organizations only) | none, combined with others |
| Organization flags | `IsSoleProprietor`, `IsOrganizationSubpart` (bool?) | | |
| Parent organization | `ParentOrganizationName` | contains | trigram |

Validation (`IValidatableObject.Validate`):
- **No criterion is required.** A request with nothing set is valid and returns every provider with the chosen `Status` (Active by default), sorted by last name. Deep paging is still capped (`PageNumber * PageSize > 10,000` is a 422), so the full list cannot be walked past 10,000 rows. The website runs this empty search when `/search` opens, and its Search button is always enabled.
- `LicenseNumber` requires `LicenseStateCode`.
- Each date range must have From ≤ To.
- No filter list may be longer than 100 entries.
- Every `NpiFilter` entry must be 10 digits.

`ProviderBaseQuery` builds the chain in this order: the status filter first, then the most selective filters. Postgres plans it all as one statement. Child-table filters are `EXISTS` subqueries, never joins that multiply rows.

#### 8.3 Services

**`Features/Provider`**: `IProviderService`

| Method | Generated request | Notes |
|---|---|---|
| `[QueryMethod] Get(ProviderListQueryModel)` | `GetProviderQuery` | The search in §8.1/8.2. `ProviderListModel` holds the NPI, the display name, entity type, credential, primary taxonomy (code and NUCC name), practice city/state/ZIP/phone, and status. |
| `[QueryMethod("Find")] Get(string npi)` | `FindProviderQuery` | Returns the detail `ProviderModel` (a strict superset of the list model): **every stored field**. That covers both addresses with phones and faxes, the other/former name, every taxonomy with its NUCC name, license, primary flag and group, every other identifier, the full authorized official, the organization flags, all dates, and the computed `IsActive`, `MedicaidIdentifiers` (type `05`) and `DeaNumber` (issuer contains `DEA`, best effort, as Locumfy did). An unknown NPI is a 404 (`ThrowIfNotFoundAsync`). The NPI is checked for 10 digits and a valid check digit (`NpiValidator` in Infrastructure). |
| `[QueryMethod("FindMany")] Get(ProviderBatchQueryModel)` | `FindManyProviderQuery` | Up to `BatchMaxItems = 100` NPIs in one query, returning `ListItemsModel<ProviderModel>`. For Locumfy; avoids N+1. |
| `[QueryMethod("Verify")] Verify(ProviderVerifyModel)` | `VerifyProviderQuery` | `{ Npi, LastName }` → `ProviderVerifyResultModel { IsMatch }`, case-insensitive and active providers only. This is what Locumfy's sign-up-with-NPI flow needs. |

**`Features/Taxonomy`** (step 6): `ITaxonomyService`
- `[QueryMethod] Get(TaxonomyListQueryModel)` is a paged search over code, classification and specialization, using the same `Mapper/ApplySort/ToPagedModel(cacher)` shape. The website's specialty picker uses it.
- `Resolve(string text)` is internal, with no CQRS attribute. It turns specialty text into codes, cached in `_localCache`.

**`Features/ImportRun`**: `IImportRunService`
- `Get(ImportRunListQueryModel)` (paged), and `[QueryMethod("Find")] Get(Guid id)` with its errors.
- `[QueryMethod("Latest")] Get()` returns the last successful run. The website footer uses it to say "data current as of …".

### Step 9: Service tests (`…Services.Core.Tests`)
- `TestBase` copied from jacksontherapy: a fresh InMemory database per test, seeded by `MockData` (about 25 providers covering each shape), and `GetService<T>`. There is no `SignInAs`, since there are no users.
- **One test per search dimension**, plus combinations: name + state + taxonomy, credential + city, license state + number.
- Also cover:
  - the empty search: lists active providers sorted by last name with an exact total, and the same for `Status` = All / Deactivated
  - the deep-paging 422
  - `Search` given 10 digits behaving as an exact NPI lookup
  - `Status` defaulting to Active
  - `Sex` mapping, including `X`
  - `IncludeOtherNames`, `AddressType` = Mailing / Any, `OtherIdentifier`
  - `Find` 404, `FindMany` cap, `Verify` match and mismatch
  - `AllSortablePagers` over every `[Sortable]` field
  - page metadata (total, page count, last page)
- The InMemory provider can't run `ILIKE` or the trigram indexes. Those paths are checked by hand against PostgreSQL 16 in step 11, and recorded in `AGENTS.md` as jacksontherapy does.
- Names follow `Method_Scenario_Expected`.

### Step 10: REST API (`Nullref.NpiData.RestApi`): open, no auth (D1)
1. `Program` + `Startup` copied from jacksontherapy, which gives you:
   - Serilog bootstrap, `StandardConfig`
   - JSON with enum names and NodaTime, plus the NodaTime model binder
   - `InstallServicesAllAssemblies(... .Include<ProviderService>().Include<ServiceInstallerBase>())`
   - `MediatRInstaller`
   - `SwaggerInstaller`, with `AllowAuthorization = false`. Swagger UI at `api/swagger`, which may also be served in Production since the API is public.
   - `ExceptionHandlerMiddleware` (registered after the developer exception page) and `SecurityHeadersMiddleware`
   - `UserContextMiddleware`, kept for `TrackingId`/IP log scopes
2. **No authentication at all.** Remove these from the jacksontherapy copy: `AddAuthentication`/`AddJwtBearer`, `UseAuthentication`/`UseAuthorization`, `JwtSettings`, and `[Authorize]` on `AppControllerBase`.
   - Every action carries **`[HasPermissionSkipValidate]`**. That is the standard's marker for a deliberately public endpoint, and it keeps the convention test meaningful.
   - There is no `[AllowAnonymous]` noise, because nothing is authorized.
3. **Abuse protection instead of auth:**
   - `RateLimiterInstaller` with a **per-IP fixed-window** partition (e.g. 120 requests/min, from config `RateLimiting:PermitPerMinute`). Over the limit returns 429.
   - `MaxPageSize = 100`, `BatchMaxItems = 100`, and the deep-paging cap.
   - Behind a proxy, use `UseForwardedHeaders` so the limiter partitions on the real client IP.
4. **CORS:** a named policy allowing the website origin(s) from config (`Cors:AllowedOrigins`), plus `GET`/`POST` only.
5. Also copy `AppControllerBase` (without `[Authorize]`) and `DefaultApiResponses` + `[assembly: ApiConventionType]`. Remove 401/403 from the documented default responses, since they can't happen. Keep 404, 422 and 429.
6. Startup never migrates and never seeds.
7. Controllers:

| Controller | Route | Action → request |
|---|---|---|
| `ProviderController` (`ControllerMainPath = "provider"`) | `GET api/v1/provider?lastName=…&stateFilter=GA&taxonomyFilter=207RC0000X&pageNumber=2&pageSize=25&order=…` | `Get([FromQuery, Required] ProviderListQueryModel model)` → `GetProviderQuery` |
| | `GET api/v1/provider/{npi}` | `GetProvider` → `FindProviderQuery` |
| | `GET api/v1/provider/batch?npiFilter=…&npiFilter=…` | `GetBatch` → `FindManyProviderQuery` |
| | `POST api/v1/provider/verify` | `ExecuteVerify` → `VerifyProviderQuery` (200) |
| `TaxonomyController` (`taxonomy`) | `GET api/v1/taxonomy` | `Get` → `GetTaxonomyQuery` |
| `ImportRunController` (`import-run`) | `GET api/v1/import-run`, `GET api/v1/import-run/latest`, `GET api/v1/import-run/{id:guid}` | `Get`, `GetLatest`, `GetImportRun` |

   Every action has `[SwaggerOperation]` and `[HasPermissionSkipValidate]`. Every parameter has `[FromX, Required]`. Each action body is a single `_mediator.Send`.

   The NPI route segment is the natural public key, constrained with `{npi:regex(^\d{{10}}$)}` rather than `:guid`. Record this as a deliberate deviation.

### Step 11: API tests, contract and performance check
- **`RestApi.Tests`:**
  - `CustomWebApplicationFactory` with InMemory data and a very high rate limit
  - one `*ControllerIT` per controller. There are **no 401 tests**, since nothing is protected. Instead each class proves that an **anonymous request succeeds**, and one test proves the rate limiter returns 429.
  - query-string binding tests for every search dimension, including repeated-key lists and `LocalDate` ranges
  - `ServiceInstallerTests`
  - `ApiSpecTest`, which generates the committed contract into **`Nullref.NpiData.Website/openapi.json`** (jacksontherapy's location) and runs `npm run generate:test` in Debug. It fails in Release when the file is stale.
  - `AssemblyInfo` disabling parallelization
- **`RestApi.ValidatorTests`:** copy jacksontherapy's convention tests and point them at this assembly. Adjust the "IT class has a 401 test" convention to "IT class has an anonymous-access test", and record that. Call `DefaultApiResponses.CheckControllerActions`.
- **Against the fully imported PostgreSQL database**, run `EXPLAIN (ANALYZE)` on these searches and record the timings in `RestApi/AGENTS.md`:
  - NPI
  - last-name prefix
  - last name + state
  - state + city + taxonomy
  - ZIP + credential
  - license
  - organization contains
  - the broadest allowed count
  - the empty search: first page and its exact count (every active provider)

  Add or adjust indexes until each is under about 300 ms, or record why one isn't.

**Done when:** `dotnet test NpiData.slnx` is all green, and the API serves real searches against the imported database with the timings above recorded.

---

## 6b. Phase 2b: public website (`Nullref.NpiData.Website`)

The website copies `C:\code\jacksontherapy\src\Nullref.JacksonTherapy.Website`: its stack, scripts and lint/format config, plus the `Pager` component and the `searchParams` / `queries` patterns. It has **no login, no accounts and no auth code**. Anyone can look up an NPI or search.

### Step 12: Scaffold
1. Use React 18 + TypeScript (strict) + Vite + TanStack Query v5 + react-router 6, with ESLint 9 flat config, Prettier (`singleQuote`, `printWidth: 100`), Vitest and Playwright.
2. Copy `package.json` scripts from jacksontherapy:
   - `dev`
   - `build`
   - `typecheck`
   - `lint`
   - `test`
   - `smoke`
   - `verify` (typecheck → lint → test → build → smoke)
   - `api:types` (`openapi-typescript openapi.json -o src/lib/api-schema.d.ts`)
   - `generate`
   - `generate:test`
3. The Vite dev server proxies `/api` to the RestApi port.
4. `src/lib/api.ts` is the transport layer. `src/lib/queries.ts` holds the hooks with a single `queryKeys` factory. Wire types come **only** from the generated `api-schema.d.ts`. No component calls `fetch`.
5. **Dark only, indigo and mint.** One theme, defined as CSS custom properties on `:root` (no `[data-theme]` override, no light palette, no toggle; `color-scheme: dark`, `<meta name="theme-color" content="#0B0B1A">`). Components use `var(--color-*)` only. Indigo `#6252F0` (HireHub's brand indigo) is for actions and mint `#5EEAD4` for "good" and "live" things: page `#0B0B1A`, surface `#14142B`, raised `#1D1D3D`, border `#2B2B52`, ink `#EEF0FF`, muted `#A3A6CC`, link `#A99FFF`, danger `#FB7185`, and a `#3B2FC9 → #6252F0 → #5EEAD4` hero gradient. Indigo is too dark for text on a dark surface, so links use the lighter `--color-link`, and the hovered button goes darker, not lighter, to keep white text at 4.5:1. Plus Jakarta Sans for headings, 12px radii, 1px borders instead of shadows, blurred mint/indigo glows for depth, and every animation off under `prefers-reduced-motion`.
6. Add `AGENTS.md` + `CLAUDE.md` pointer.

### Step 13: Pages and search UX

| Route | Page | What it does |
|---|---|---|
| `/` | `HomePage` | A marketing page. **Hero** (gradient, ECG pulse line): "Find any U.S. healthcare provider in seconds.", the "NPI number or name" box (10 digits go straight to `/provider/{npi}`, anything else to `/search?search=…`) and a "Browse all providers" link to `/search`. **Live stats** (providers, individuals, organizations, counting up once; hidden when the latest run has no counts) and "data current as of", from `import-run/latest`. **What you can do**: verify an NPI, search by specialty, by place, check a license. **Popular searches**: real `/search` links (family medicine in Texas, nurse practitioners in Florida, pharmacies in California, cardiologists in Texas, physical therapists in Florida, hospitals in New York). A **What is an NPI?** teaser linking to `/about`. An **open API** band with `curl` examples and a link to `api/swagger`. Footer with the data source, links and the not-affiliated-with-CMS disclaimer. |
| `/search` | `SearchPage` | **Multi-dimensional search.** A filter panel on the left (a drawer on mobile) with a field for every §8.2 dimension: name / organization, "include former names", entity type, credential (multi), sex, state (multi-select of the 50 states + DC + territories), city, ZIP, which address (practice / mailing / either), phone or fax, specialty (type-ahead over `GET taxonomy`, multi), primary-only toggle, license state + number, other identifier (e.g. Medicaid number), authorized official, sole proprietor / subpart, parent organization, status (Active / Deactivated / All), enumeration and last-updated date ranges. Results show as a table on desktop and cards on mobile, with sortable columns (the `[Sortable]` fields), a result count, and the **`Pager`** with page-size choice (25 / 50 / 100). **It runs the empty search on load**, so the first page of providers is shown at once ("All active providers"). Search is always enabled, and **Clear all** (top of the filter panel, and in the no-results and result-count rows) removes every filter, keeps the page size and sort, and shows everyone. |
| `/provider/:npi` | `ProviderPage` | The full record: name and credential, **every field in the database**: status badge (Active / Deactivated with date), entity type, name prefix/suffix, other/former name, practice and mailing addresses (with map links), phones and faxes, every taxonomy with NUCC names, groups and primary marked, licenses by state, all other identifiers (type, state, issuer), the full authorized official, organization flags and parent organization, and enumeration, update and certification dates. Includes "Copy NPI" and a link to the official CMS NPPES registry page for the same NPI. |
| `/about` | `AboutPage` | **What is an NPI?** What the number is (10 digits, issued free by CMS through NPPES under HIPAA), who has one (Type 1 individuals, Type 2 organizations; permanent for life, can be deactivated and reactivated), what the number does and does not tell you (no meaning of its own, the last digit is a check digit), what is in each record, where the data comes from and how fresh it is (import date), and how to request a correction (only through NPPES, not here). |
| `*` | `NotFoundPage` | |

**Search state lives in the URL.** Every filter, the page, the page size and the sort are query parameters, parsed and serialized in `src/lib/searchParams.ts` (the jacksontherapy pattern, with a `searchParams.test.ts`). As a result:
- a search can be shared and bookmarked
- the back button works
- `useProviderSearch(params)` keys TanStack Query on the parsed params
- changing a filter resets to page 1
- lists serialize as repeated keys, matching the API

Every route is lazy-loaded (`React.lazy`).

Behavior:
- **No required input:** the Search button is always enabled. A 422 from the API (a license number without its state, a bad date range, paging past 10,000) is shown inline next to the field it names. **Clear all** is disabled only when nothing differs from "everyone" (status, address type and the option toggles count too).
- **States:** explicit loading (skeleton rows), empty ("no providers match — try removing a filter", with one-click chips to remove each active filter), and error states. **Never show stub data on error.** A 429 shows "too many searches, wait a moment".
- **One `StatusBadge` component** for Active/Deactivated. Enums are compared as strings.
- **Accessibility:** labeled inputs, keyboard-operable filter panel and pager, and `aria-live` for the result count.
- **SEO:** each `/provider/:npi` page sets its title and meta description. JSON-LD uses `Physician` for individuals and `MedicalOrganization` for organizations, built from API data only and leaving out missing fields. Public URLs use the NPI, never a GUID.

### Step 14: Website tests
- **Vitest:** `searchParams` round-trips for every dimension, `format` helpers (phone, ZIP+4, names, credential), and component tests for `Pager`, `StatusBadge`, the filter panel (chip removal resets the page) and the NPI box routing.
- **Dark theme:** a test reads `index.css` and asserts WCAG AA for every text/background token pair, that there is no light palette or toggle, and that components use tokens only. The stat counters show the final value at once under reduced motion. Every popular-search link parses back to its filters. `/search` with no parameters loads people at once, and Clear all brings everyone back (and keeps page size and sort).
- **`smoke/smoke.tsx`:** server-renders every route with a set of query permutations (empty search, every single filter, combined filters, a bad NPI, an unknown NPI, page beyond the end). It fails on a throw, a literal `undefined`/`NaN`, or a suspiciously short render.
- **Playwright e2e** against a local API seeded with `--limit 50000`:
  - search by name + state
  - open a provider
  - copy NPI
  - page forward and back
  - share the URL into a new tab

**Done when:** `npm run verify` passes, and the site runs against the real imported database with searches matching the API timings.

### Step 15: Deploy (optional, mirrors jacksontherapy `deploy/`)
A `docker-compose.yml` with:
- PostgreSQL 16
- the migration runner (runs first)
- the RestApi
- the built website served as static files behind the same host, so `/api` is same-origin and CORS isn't needed in production

The importer runs as a one-off container (or a monthly scheduled job) with the CSV mounted read-only.

---

## 7. Phase 3: Locumfy cutover (D7)

### Step 16: API client package
Create `Nullref.NpiData.ApiClient` from `swagger.json`, following the risk-gauge ApiClient pattern (the `create-api-client-project` skill), and pack it to `C:\code\nullref-nuget`.

### Step 17: Switch Locumfy over
1. Add `NpiData` settings (base URL only, since the API is open) and an `INpiLookupService` seam in Locumfy Services.Core. It wraps the client, logs failures, and **never throws into the caller**. A failed lookup is treated as "no NPI data".
2. Replace these:

   | Locumfy method | Replacement |
   |---|---|
   | `CreateAccountWithNpi` | `Verify` + `Find`, then map exactly what Locumfy maps today: name, **mailing** address, phone, sex, licenses (`ProviderTaxonomy` rows with a license), and `DeaNumber` / Medicaid from the identifiers. The full scan shows DEA is rare in the identifier data, so expect it to be mostly empty, as it already is today. |
   | `GetMyNpiData` | `Find` |
   | `EmployerService.GetCandidateNpiData` | `Find` |
   | `OperationalHealthService` | `ImportRun` |

   Keep `NpiFullDataModel` as Locumfy's wire shape, so the Locumfy website and mobile apps don't change.
3. Delete `NpiUtilities` and the `/massimportnpi*` switches. Remove the `NpiData` entity and DbSet. Add a Locumfy migration that drops `npi_data`, and only after production is switched over.
4. Update Locumfy's `AGENTS.md` files and regenerate its swagger, in the same commit.

---

## 8. Definition of done (whole project)

- [x] Step 1 profile committed (`docs/npi-profile.md`). Max lengths and enums settled from the real file. 325 of 330 columns kept; the 5 ignored ones never hold data.
- [ ] The migration runner builds `npidata` from empty, and the model differ shows zero drift.
- [ ] The full file imports (9,551,447 rows), and re-importing it reports 0 inserted/updated.
- [ ] Every .NET test project is green, ValidatorTests included, and `Website/openapi.json` + `api-schema.d.ts` are current.
- [ ] Every search dimension in §8.2 works in combination. Paging and sorting go through `PagingCriteriaModel` → `Mapper/ApplySort/ToPagedModel(cacher)` → `PaginatedResponseModel<T>`.
- [ ] Trigram and composite indexes confirmed with `EXPLAIN (ANALYZE)` on PostgreSQL 16, with timings recorded.
- [ ] `npm run verify` passes for the website, and anyone can search and open a provider with no login.
- [ ] `AGENTS.md` in every project, plus `SCHEMA.md`. Each deliberate deviation is listed with a "do not fix back" note:
  - importer uses `COPY`
  - NPI route key
  - the `CredentialNormalized` / `PracticePostalCode5` / `PrimaryTaxonomyCode` / `SourceHash` derived columns
  - a wide `Provider` table (one-per-provider fields flattened rather than split into 1:1 tables)
  - no `MockData.TestHarness`
  - open API (`[HasPermissionSkipValidate]` everywhere, rate-limited per IP, anonymous-access IT tests in place of 401 tests)
- [ ] Locumfy reads NPI data only through `Nullref.NpiData.ApiClient`.

## Appendix: NPPES header (V.2, 330 columns, verified against the real file)

In order:

`NPI`, `Entity Type Code`, `Replacement NPI`, `Employer Identification Number (EIN)`, `Provider Organization Name (Legal Business Name)`, `Provider Last Name (Legal Name)`, `Provider First Name`, `Provider Middle Name`, `Provider Name Prefix Text`, `Provider Name Suffix Text`, `Provider Credential Text`, `Provider Other Organization Name`, `Provider Other Organization Name Type Code`, `Provider Other Last Name`, `Provider Other First Name`, `Provider Other Middle Name`, `Provider Other Name Prefix Text`, `Provider Other Name Suffix Text`, `Provider Other Credential Text`, `Provider Other Last Name Type Code`

Mailing address (8 columns): `Provider First Line Business Mailing Address` … `Provider Business Mailing Address Fax Number`

Practice location (8 columns, same shape)

`Provider Enumeration Date`, `Last Update Date`, `NPI Deactivation Reason Code`, `NPI Deactivation Date`, `NPI Reactivation Date`, `Provider Sex Code`, `Authorized Official Last Name`, `Authorized Official First Name`, `Authorized Official Middle Name`, `Authorized Official Title or Position`, `Authorized Official Telephone Number`

For n = 1..15: `Healthcare Provider Taxonomy Code_n`, `Provider License Number_n`, `Provider License Number State Code_n`, `Healthcare Provider Primary Taxonomy Switch_n`

For n = 1..50: `Other Provider Identifier_n`, `Other Provider Identifier Type Code_n`, `Other Provider Identifier State_n`, `Other Provider Identifier Issuer_n`

`Is Sole Proprietor`, `Is Organization Subpart`, `Parent Organization LBN`, `Parent Organization TIN`, `Authorized Official Name Prefix Text`, `Authorized Official Name Suffix Text`, `Authorized Official Credential Text`

For n = 1..15: `Healthcare Provider Taxonomy Group_n`

`Certification Date`
