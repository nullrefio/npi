# AGENTS.md

## What this is

Reflection convention tests that turn the standard into failing tests (standard section 25).

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

Copied from jacksontherapy and pointed at this assembly (`ControllerValidationTests`, `ModelValidationTests`, `ServiceValidationTests`).

## Conventions

The jacksontherapy "AllowAnonymous" test is replaced by two: every action has `[HasPermissionSkipValidate]`, and no controller requires authentication or carries `[AllowAnonymous]`. The "IT has a 401 test" convention is replaced by "IT has an anonymous-access test" (in `RestApi.Tests`).

## Tests

34 tests, all passing. Run with `dotnet test`.

## Known gaps / verification status

- None known.
