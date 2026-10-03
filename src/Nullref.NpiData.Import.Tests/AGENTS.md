# AGENTS.md

## What this is

Tests for the importer: header contract, normaliser, row mapping, hash stability.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

`Samples/nppes-sample.csv` carries the real NPPES header and about 20 synthetic rows.

## Conventions

- No Testcontainers (outside the standard test stack; ask first).

## Tests

The merge SQL needs a real PostgreSQL and is checked by hand.

## Known gaps / verification status

- Empty until step 5a.
