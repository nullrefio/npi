# AGENTS.md

## What this is

Reflection convention tests that turn the standard into failing tests (standard section 25).

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

Copied from the reference project and pointed at this assembly (`ControllerValidationTests`, `ModelValidationTests`, `ServiceValidationTests`).

## Conventions

The reference project's authorization conventions (AllowAnonymous, 401 tests) were removed: this API has no accounts.

## Tests

32 tests, all passing. Run with `dotnet test`.

## Known gaps / verification status

- None known.
