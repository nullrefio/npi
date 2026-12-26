# AGENTS.md

## What this is

The PostgreSQL design-time host, the EF migrations (`MigrationsAssembly`) and the migration **runner**
(`Program.cs`): apply every pending EF migration, then the embedded `Scripts/Always/*.sql` the model cannot
express. Deploys run it before the API starts. **The API never migrates and never seeds.**
Master rules: [`../AGENTS.md`](../AGENTS.md). Standard section 6.

## Layout

```
Program.cs                    runner: StandardConfig, Serilog, [--Recreate=true], MigrateAsync, SqlScripts.RunAlways
SqlScripts.cs                 runs the embedded Scripts/Always/*.sql in file-name order, one transaction each
DatabaseRecreator.cs          --Recreate=true: DROP DATABASE ... WITH (FORCE) then CREATE DATABASE (local host only)
DesignTimeDbContextFactory.cs reads POSTGRES_CONNECTION_STRING for `dotnet ef`
Migrations/                   InitialCreate, AddImportRunProviderCounts, AddImportRunSourceFields + DataContextModelSnapshot (generated; never hand-edit the snapshot)
Scripts/Always/               010_extensions.sql, 020_trigram_indexes.sql (GIN trigram indexes on facility, VA facility, medical school and other-name tables; none on provider), 025_provider_prefix_indexes.sql (provider name btrees, created only after a finished full NPPES load; the importer creates them at the end of the first load), 030_stage_tables.sql, 040_import_run_counts.sql (back-fills provider counts on the latest succeeded NPPES run; never run the runner while an import is running, 030 drops the staging tables)
appsettings.json              Serilog config and an EMPTY ConnectionStrings:Default
```

## Commands

```
# from src/
$env:ConnectionStrings__Default = "Host=localhost;Database=npidata;Username=postgres;Password=postgres"
dotnet run --project Nullref.NpiData.DataStorage.Migrations                      # apply migrations + scripts
dotnet run --project Nullref.NpiData.DataStorage.Migrations -- --Recreate=true   # DROP + CREATE the database first (DESTRUCTIVE)
$env:POSTGRES_CONNECTION_STRING = "Host=localhost;Database=npidata;Username=postgres;Password=postgres"
dotnet ef migrations add <PascalName> -p Nullref.NpiData.DataStorage.Migrations -s Nullref.NpiData.DataStorage.Migrations
dotnet ef migrations has-pending-model-changes -p Nullref.NpiData.DataStorage.Migrations -s Nullref.NpiData.DataStorage.Migrations
```

`rebuild-db.bat` at the repo root wraps `--Recreate=true` behind a "type YES" prompt.

## Conventions

- Add a migration, then follow the standard's workflow: copy the `[DbContext]` and `[Migration]` attributes from the generated `.Designer.cs` onto the migration class, delete the `.Designer.cs`, use a file-scoped namespace and `#nullable disable`. **Read the generated SQL** before committing (snake-case names, unique `ix_provider_npi`, composite indexes, no `numeric` columns).
- Scripts are **idempotent** and embedded (`Scripts\**\*.sql`). A new script gets the next number and `IF NOT EXISTS`. A `CREATE` that finds its object already there (SqlState 42710) is logged and skipped.
- `030_stage_tables.sql` **drops and recreates** the staging tables on every run, so a column added to `provider` can never leave a stale staging shape. **Never run the runner while an import is running.**
- `--Recreate=true` refuses any host other than the local machine unless `--AllowRemote=true` is also passed.
- No `HasData`, no permission rows, no seeding in migrations.
- **Deliberate deviation, do not fix back:** one data context, so there is no migration-context subclass with its own history table (standard section 6 describes one per context). The default `__EFMigrationsHistory` is used, as in the reference project.

## Tests

None of its own. Verified by hand against PostgreSQL 16 (below). `Services.Core.Tests/DataContextSmokeTests` covers the model.

## Known gaps / verification status

- Verified on PostgreSQL 16.15 (PGDG build, Linux): the runner builds `npidata` from empty, a second run is a no-op for the migration and re-runs the scripts cleanly, and `dotnet ef migrations has-pending-model-changes` reports no changes.
- The runner is not run in CI (there is no CI).
- Trigram index usage is not yet confirmed with `EXPLAIN` (needs loaded data; step 11).
