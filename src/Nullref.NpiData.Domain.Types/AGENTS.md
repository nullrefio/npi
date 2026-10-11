# AGENTS.md

## What this is

The bottom of the dependency graph: every persisted or wire enum of the NPI platform, plus `DatabaseConstantValues`. No project or package references.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

One file per type at the project root, namespace `Nullref.NpiData.Domain.Types`. Table of types: see `src/AGENTS.md` (Enums).

## Conventions

- Every enum is `int`-backed, starts with `Unknown = 0`, and carries `[Display]`/`[Description]` on each member. Values are append-only; never renumber or reuse.
- Names end in `Constants` and are unique across the platform.
- `ProviderSearchAddressConstants` and `ProviderStatusFilterConstants` are search filters only; they are never stored.

## Tests

No project of its own. The API convention tests scan this assembly for unique enum names.

## Places and slugs (plan W9)

`UsStates.All` (56 entries: the states, DC and the territories, each with its FIPS code; `Find(code)` ignores case) and `Slugs` (`Make`, `ForTaxonomy`, `MaxLength` 80, and `LandingRules`: the indexing threshold of 5 and the county split limits). The slug is a pure function of the words, so a URL does not change between loads.

## Known gaps / verification status

- Not compiled against a database. Nothing enforces the `[Display]`/`[Description]` attributes automatically; they are held by review.
