# AGENTS.md

## What this is

Tests for the importer: header contract, normaliser, row mapping, hash stability, the weekly updater (page parser, planning, history), the deactivation report reader and applier.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

`Samples/nppes-sample.csv` carries the real NPPES header and about 20 synthetic rows. `Samples/npi-files-page.html` is a copy of the real CMS download page (September 2026) that the page parser test reads; refresh it if CMS changes the page.

## Conventions

- No Testcontainers (outside the standard test stack; ask first).

## Tests

The merge SQL needs a real PostgreSQL and is checked by hand.

## Known gaps / verification status

- Empty until step 5a.
