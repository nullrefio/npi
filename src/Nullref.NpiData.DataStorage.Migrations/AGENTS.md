# AGENTS.md

## What this is

PostgreSQL design-time host, the EF migrations, and the migration runner (migrate, then the embedded `Scripts/Always/*.sql`). Never run from the API start-up.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

`Program.cs` (runner), `DesignTimeDbContextFactory`, `Migrations/`, `Scripts/Always/`, `appsettings.json` (empty connection string).

## Conventions

Standard section 6 applies. The generated `.Designer.cs` is deleted and its attributes moved onto the migration class.

## Tests

The runner is verified by hand against PostgreSQL 16 (see Known gaps).

## Known gaps / verification status

- Placeholder `Program.cs` until step 4.
