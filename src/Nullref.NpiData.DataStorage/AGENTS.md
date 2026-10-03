# AGENTS.md

## What this is

EF Core data layer: entities, configurations, `DataContext`, `DataContextOptionsExtensions` and `SCHEMA.md`.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

`Entity/` (one entity per file), `Configuration/` (relationships only), `DataContext.cs`, `DataContextOptionsExtensions.cs`, `SCHEMA.md`.

## Conventions

Standard sections 3 to 5 apply: `[Indexed]` attributes (no `HasIndex`), `MaxLengthValues` on every entity, `[Required]` on every value type, snake-case names, lazy loading off, case-insensitive ICU collation.

## Tests

Context smoke test in `Services.Core.Tests` builds the context so missing `MaxLength`/`Required` fail fast.

## Known gaps / verification status

- Empty until step 3.
