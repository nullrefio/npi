# AGENTS.md

## What this is

Direct unit tests for `Infrastructure`: pure functions, no database and no host.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

Mirrors the folders of `Infrastructure`.

## Conventions

- Names follow `Method_Scenario_Expected`; xUnit; no FluentAssertions.

## Tests

Run with `dotnet test` from `src/`.

## Known gaps / verification status

- Empty until step 8.
