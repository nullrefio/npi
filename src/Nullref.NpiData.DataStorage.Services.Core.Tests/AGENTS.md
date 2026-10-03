# AGENTS.md

## What this is

Service-layer unit tests over an in-memory `DataContext` seeded by `MockData`.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

Folders mirror `Services.Core`.

## Conventions

- `Method_Scenario_Expected` names; real collaborators over mocks.

## Tests

In-memory cannot run `ILIKE` or trigram indexes; those paths are checked by hand against PostgreSQL 16 and recorded in `src/AGENTS.md`.

## Known gaps / verification status

- Empty until step 9.
