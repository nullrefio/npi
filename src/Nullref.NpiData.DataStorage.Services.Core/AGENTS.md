# AGENTS.md

## What this is

The feature-sliced service layer: `Features/<Noun>/{Models,Services,Utilities}`, `ServiceBase`/`IServiceConfiguration`, `DbExtensions`. `Nullref.Analyzers.CommandQueryGenerator` generates the MediatR requests and handlers.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

`Features/Provider`, `Features/Taxonomy`, `Features/ImportRun` (added in steps 7 and 8).

## Conventions

Standard sections 8 to 12 apply. There is no caller identity: the API is open and `UserContextService` is always anonymous (it only carries `TrackingId`).

## Tests

See `…Services.Core.Tests`.

## Known gaps / verification status

- Empty until step 7.
