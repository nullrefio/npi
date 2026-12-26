# Status: ops hardening, source catalog, and the five follow-ups (2026-10-19)

Companion to `STATUS-easy-wins.md` and `STATUS-enrichment-2.md`. This records what was done for the five suggestions after the completeness review, with what was and was not verified. Spelling is standard US.

## Summary

| # | Suggestion | Result |
|---|---|---|
| 1 | Close the verification and ops gaps | Done in code; the full-scale load and the real server backup are **not** done (runbook written). |
| 2 | Source catalog page and API | Done: `GET api/v1/source`, `GET api/v1/source/{kind}`, `/sources` page. |
| 3 | Payer directory endpoint survey (P0) | Done. **The plan's 48-hour gate failed**; stop and decide before P1. |
| 4 | Unblock PPEF (X2) | Unblocked: all five files found and profiled. The importer is not built. |
| 5 | More state sources (not Florida) | Delaware loaded. Colorado, Illinois and Texas nurses surveyed and held, with reasons. |

Tests, run one project at a time against a local PostgreSQL 16: Import.Tests 514, Services.Core.Tests 570, RestApi.Tests 237, RestApi.ValidatorTests 32, Infrastructure.Tests 85, all passing. Website: `tsc`, `eslint`, 146 smoke renders and the production build pass; vitest passes 408 of 409. The one failure, `ExternalLink.test.tsx`, fails the same way on a clean checkout in this environment and is untouched by these changes.
(Two test runs against one database at once cause foreign-key failures in `Import.Tests`; run them one at a time.)

## 1. Ops gaps

- **NPPES mass-change guard** (`NppesMassChangeGuard`, wired into `NppesImporter`, `NppesUpdater`, `DeactivationApplier`, `--AcceptMassChange=true`). Checks run before the first batch is written, because NPPES commits per batch. Rules and thresholds are in `src/Nullref.NpiData.Import/AGENTS.md`. Rule tests and Postgres tests are in `NppesMassChangeGuardTests` and `DeactivationApplierTests`.
- **Cadences** now set for all 43 monitored sources in both `appsettings.json` files, with a test that they match and cover every registered source. Consequence: `/api/health` reads Degraded on a fresh install until every source has loaded once.
- **Pre-existing break fixed:** 289 `Services.Core.Tests` failed because `TestBase` omitted a constructor argument (`FeeScheduleService`). Fixed; the suite passes.
- **`deploy/backup.sh` bug fixed:** with `pipefail`, an empty backup directory made the prune step fail and stop the script. The backup and restore-test logic ran once in a cloud container against a local PostgreSQL 16 with a stand-in for `docker compose exec`. **Not verified:** the real compose stack, cron and the backup mount on the server.
- **Not done:** a full 9.5 million row NPPES load (disk and network in the cloud container), `EXPLAIN` timings at scale. `docs/full-load-runbook.md` is the checklist to run on the real machine.
- **Browser check:** Chromium (software WebGL) against the real API and the Vite dev server on a 14-provider database: `/`, `/search`, `/shortage-areas` (canvas present), `/changes`, `/documentation`, `/about`, `/sources` and a phone-width `/sources` loaded with no console or network errors and no horizontal overflow. Real data volume and real GPUs were not checked.

## 2. Source catalog

- API: `SourceController`, `SourceService`, `SourceCatalog` (44 entries, one per source kind), `SourceKeyConstants`. Per source: publisher, group, what it is matched by, refresh schedule, coverage, official URL, freshness against the monitored cadence, last load, and the last load's rows read, rejected, unmatched and match share. Failed and running runs are not counted as loads. An unknown name is 422.
- Website: `/sources` with search and a freshness filter, linked from the footer and the About page, in the sitemap, with vitest and smoke coverage. `openapi.json`, `api-schema.d.ts` and the generated ApiClient are regenerated.
- **Drift risk, accepted:** the catalog texts are written twice (API and `lib/sources.ts` for the About page). `SourceCatalogTests` fails when a source kind has no entry, but cannot compare the two copies' wording.

## 3. Payer directories (P0)

Details and numbers in `docs/payer-endpoint-survey.md`; `tools/probe_payer_fhir.py` repeats the survey.

- Working with no login: Cigna, Humana, Molina, Kaiser Permanente (FHIR R4, Plan-Net style, `Bundle.link[next]` paging). Anthem requires registration. UnitedHealthcare/Optum returned 502 from the test network (retry from the server). Aetna and Centene: no production base URL found on their public pages.
- The NPI is on the Practitioner for Humana, Molina and Kaiser (Cigna also has it on the role), and Molina writes it as an identifier type `NPI` with no system, so the mapper needs both forms.
- **Gate failed:** a full PractitionerRole crawl on one connection is about 172 hours (Humana, 16.3 million roles), 187 hours (Molina, 16.9 million), about 56 hours (Kaiser, 0.55 million); Cigna's total is not published. Decision needed: a small fixed concurrency per payer, state or specialty slices, or a Practitioner-only first release (1 to 2 hours per payer, no network or location detail).

## 4. PPEF (X2)

CMS's data API lists every file of a release (`/data-api/v1/dataset/<uuid>/resources`), so no browser was needed. All five Q3 2026 files were downloaded and profiled: 2,978,925 enrollments, 3,899,791 reassignments (4,052 individual to individual), 1,086,921 practice-location rows, 484,637 secondary specialties, 128,435 additional NPIs (474 point at an enrollment not in the file). See `docs/profile-cms-ppef.md`. **Not built:** the four tables, the five-file single-transaction import, the API fields and the website parts (`PLAN-provider-enrichment-2.md` X2.1 to X2.3).

## 5. State sources

- **Delaware** `StateBoardDe` 54: public domain, 354,952 rows read, 354,719 stored, 0 rejected, 14 seconds. 95% of 760 sampled real NPPES Delaware license strings match. **The file's `disciplinary_action` is `N` on every row, including 600 Suspended and 427 Revoked licenses, so the flag is deliberately not read**; status is shown as written. Wired through the registry, `refresh-all`, cadence, catalog, bulk verify, website source lists, About and Documentation text. `docs/profile-state-board-de.md`.
- **Held:** Colorado (the file stores bare digits plus a profession code, while NPPES writes `PA.0007909`; needs a profession-aware key and a check on real cells), Illinois (4.97 million rows, a good key fit, but the dataset is under the ODbL and needs a license decision), Texas nurses (NPPES writes bare digits that other professions also use, so keys would be ambiguous). All in `docs/state-board-survey.md`. Every other state is still not surveyed. Florida skipped as asked.

## Left for you

1. Run `docs/full-load-runbook.md` on the real machine: full NPPES load, `refresh-all`, `EXPLAIN` checks, then `backup.sh` and `restore-test.sh` once by hand.
2. Decide the payer crawl approach (section 3) before any P1 work.
3. Decide whether to build X2 now that its files are findable, and whether Illinois' ODbL terms are acceptable.
4. `deploy-out` in the repo still holds large leftover tarballs from earlier work (gitignored); deleting them needs the delete permission on the folder.
