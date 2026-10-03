# AGENTS.md

## What this is

The versioned, **open** REST API (`/api/v1`): no authentication, per-IP rate limiting, capped page sizes. Every action is one `IMediator.Send`.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

`Controllers/`, `ServiceInstallers/`, middleware, `DefaultApiResponses` (step 10).

## Conventions

**Deliberate deviation, do not fix back:** every action is `[HasPermissionSkipValidate]`, there are no 401/403 documented responses and no 401 tests (anonymous-access tests instead).

## Tests

See `RestApi.Tests` and `RestApi.ValidatorTests`.

## Known gaps / verification status

- Placeholder `Program.cs` until step 10.
