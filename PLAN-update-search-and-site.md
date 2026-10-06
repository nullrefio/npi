# Plan update: search on load and marketing site

Companion to `PLAN.md` (that file itself is unchanged).

## Search
- A provider search needs no criterion. An empty search lists every active provider, sorted by last name, with an exact count from the standard `ToPagedModel(cacher)` pattern (no estimates). The old 422 "needs a criterion" rule is removed.
- The website runs the empty search on load. Search is always enabled. "Clear all" (filter panel) and "Clear all filters" (results header / empty state) reset to no filters.
- Open item: the first-load time of the exact unfiltered count on the full 9.55M-row database is not measured yet (plan step 11).

## Site
- Dark only. Indigo `#6252F0` and mint `#5EEAD4` on bg `#0B0B1A`; no light theme or toggle. WCAG AA tested, reduced motion respected.
- Marketing home page: hero, live stats, features, popular searches, API band. "What is an NPI?" copy on the About page. Three-column footer.

## Data
- `ImportRun` gains `TotalProviders`, `IndividualCount`, `OrganizationCount`. The importer writes them when a run succeeds. Migration `AddImportRunProviderCounts` adds the columns, and runner script `040_import_run_counts.sql` back-fills the latest succeeded NPPES run. The home stats strip is hidden while the counts are 0.
- Do not apply the migration or run the runner while an import is running (script 030 drops the staging tables).
