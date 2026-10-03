# AGENTS.md

## What this is

Console importer for the NPPES monthly CSV and the NUCC taxonomy CSV: `profile`, `import`, `import-taxonomy`.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

`Program.cs` and the importer classes (step 5).

## Conventions

**Deliberate deviation, do not fix back:** the importer writes with Npgsql binary `COPY` and set-based SQL, not EF `SaveChanges` or the service layer, because the file has about 9.5 million providers.

## Tests

See `Nullref.NpiData.Import.Tests`.

## Known gaps / verification status

- Placeholder `Program.cs` until step 5.
