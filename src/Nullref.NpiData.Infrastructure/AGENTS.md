# AGENTS.md

## What this is

Cross-cutting code with no EF dependency: configuration source order, DI installer base, `[AutoTrim]`, the `Validate()` extension for UI models and the NodaTime model binders for query-string binding.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

`StandardConfigExtensions`, `ServiceInstallerBase`, `AutoTrimAttribute`, `ValidatableObjectExtensions`, `NodaTimeModelBinders`, `Geolocation/` (`IZipGeolocationService`, the only class that touches the Nullref Geolocation client; see `Import/AGENTS.md`), `Ops/` (plan W1: `IOpsNotifier` with `WebhookOpsNotifier` / `LogOnlyOpsNotifier`, `OpsNotifier.Create`, `UnmatchedSpike`, `DiskSpace`; no EF, no provider data).

## Conventions

- Copied from `C:\code\jacksontherapy` and renamed. Password, JWT, HireHub, slug and HTML-sanitizer code was **left out** on purpose: this platform has no accounts.
- `ValidatableObjectExtensions.ValidateString` (HTML sanitize) was dropped with `HtmlSanitizer`; add both back together if a free-text input ever needs it.
- `SecureToken` (listed in PLAN.md step 2) was **not** copied: it only served API-key hashing, and decision D1 made the API open.

## Tests

See `Nullref.NpiData.Infrastructure.Tests`.

## Known gaps / verification status

- `NpiValidator` (10 digits + Luhn check digit) is added in step 8.
