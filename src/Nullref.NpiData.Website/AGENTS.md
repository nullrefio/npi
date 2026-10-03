# AGENTS.md

## What this is

The public React 18 + TypeScript + Vite site for the NPI registry: look up a provider by NPI, or search across every dimension the API supports. No login, no accounts. Not part of `NpiData.slnx`.

Master rules: [`../AGENTS.md`](../AGENTS.md). Stack and config copied from `C:\code\jacksontherapy\src\Nullref.JacksonTherapy.Website`.

## Layout

- `src/lib/api.ts`: the only code that calls `fetch`. Wire types come from `src/lib/api-schema.d.ts` (generated, do not edit).
- `src/lib/queries.ts`: TanStack Query hooks and the single `queryKeys` factory.
- `src/lib/searchParams.ts`: search state <-> URL. Every filter, page, page size and sort is a query parameter, named like the API's.
- `src/pages/` lazy-loaded routes, `src/components/` shared UI, `src/index.css` design tokens (`:root` + `[data-theme='dark']`).
- `openapi.json`: the committed API contract, written by `RestApi.Tests/ApiSpecTest`.

## Commands

```
npm run dev          # Vite on :5173, proxies /api to http://localhost:6240 (VITE_API_TARGET overrides)
npm run verify       # typecheck, lint, test, build, smoke
npm run api:types    # regenerate src/lib/api-schema.d.ts from openapi.json
```

## Conventions

- Components never call `fetch`; they use hooks from `queries.ts`.
- Colours only through `var(--color-*)`.
- The API requires `addressType`, `primaryTaxonomyOnly`, `status`, `includeOtherNames`, `pageNumber`, `pageSize` on every search; `toApiQuery` always sends them.
- Never show stub data on error.

## Known gaps / verification status

- Built and tested in the agent VM only against the in-memory API tests and a 300k-row database; not verified against the full 9.55M-row database.
