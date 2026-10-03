# AGENTS.md

## What this is

Controller integration tests (`*ControllerIT`), `ApiSpecTest`, `ServiceInstallerTests`, abuse-protection tests (429, CORS), middleware tests.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

Mirrors `RestApi`. `CustomWebApplicationFactory` seeds `MockDataSeeder` into an in-memory DB; `RateLimitedWebApplicationFactory` uses 3 permits per minute.

## Conventions

- Test parallelisation is disabled (Serilog static logger).
- `ApiSpecTest` writes `Nullref.NpiData.Website/openapi.json` (the website's source of truth). On Linux set `NPI_SRC_DIR` to the `src` folder. It runs `npm run generate:test` only once the website has a `package.json`.
- Anonymous-access convention replaces the 401 convention: every IT class proves an unauthenticated request succeeds.

## Tests

107 tests, all passing at step 10/11.

## Known gaps / verification status

- Tests run on the EF in-memory provider, so ILIKE/trigram behaviour is not exercised here.
