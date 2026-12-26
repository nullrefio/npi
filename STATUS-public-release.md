# Status: public GitHub release

## 2026-12-26

**Done**
- `public-copy/` holds a clean copy of this project as its own git repository with one commit, no remote. Nothing was pushed.
  It is excluded here through `.git/info/exclude`.
- Left out: `PLAN*.md`, `STATUS-*.md`, `r1.bundle`, `deploy/local/.env`, `docs/legal-review-brief.md` (and everything untracked,
  including `deploy-private/`).
- Changed in the copy only: `.gitignore` now ignores `deploy/.env` and `deploy/local/.env`, old unrelated lines removed; broken
  `PLAN.md` links removed from `AGENTS.md` and `src/AGENTS.md`; legal-review reference removed from `deploy/AGENTS.md`.
- `dotnet test NpiData.slnx` in the copy: 1,520 passed, 138 skipped, 0 failed.

**Decisions**
- Publish as a fresh repository, not by making this one public (history holds the server address and other names).
  Proposed by Claude; the user agreed to make the copy on 2026-12-26.

**Template test (same day, after Docker Desktop was started)**
- Built and ran under a throwaway name: migrations exit 0; home, search, health, Swagger and provider API answer 200; sample
  taxonomy path not loaded, sample NPPES loaded (14 inserted, 6 rejected test rows). Stack, volume and images removed after.
- Fixed: `/sitemap.xml` returned the web page. Added a sitemap location to `deploy/nginx.conf` (here, uncommitted, and in the copy).
- Removed the Google Analytics tag from the copy's `index.html` only (Claude's decision; the ID is the live site's).

**Still open**
- Privacy page rewritten on 2026-12-26 to disclose Google Analytics (the user asked); not deployed. No cookie consent banner exists.
- Logs show `libgssapi_krb5.so.2` missing in the api and migrate containers; nothing failed because of it.
- HTTPS setup, the backup scripts and `install.ps1` were not tested.
- No `LICENSE` file. Building needs the private `Nullref.*` packages.
- The copy still mentions Locumfy and HireHub, and code comments name the removed plan files.
- The commit author is the local git identity, which becomes public on push.
- Changes made here after 2026-12-26 are not in the copy.

## Later on 2026-12-26 (both asked for by the user)

- Deleted the 15 `PLAN*.md` files and removed the DataScan mentions, here and in the copy. Git history still has both.
- Website checks: types and build pass. `eslint` reports 2 errors (`e2e/tests/directories.spec.ts`, `HomePage.tsx`) and
  vitest fails 4 of 594 (`ExportButton`, `ExternalLink`, `SearchPage`), in files not edited that day.
- Docs and code comments still name some of the deleted plans.

## 2026-12-26: moving Nullref packages to https://nuget.nullref.io (not changed)

Asked by cdavis: confirm the feed can serve the Nullref libraries, and change `nuget.config` if so.

- Feed answers anonymously (NuGet v3, static Sleet feed).
- It holds 12 packages, all only at `2026.1226.1927`. All 12 exact pins in `src/Directory.Packages.props` returned 404.
- Missing entirely: `Nullref.Analyzers.CommandQueryGenerator`, `Nullref.Geolocation.ApiGateway.ApiClient`.
- Decision: `nuget.config` and pins left unchanged, because a restore from this feed alone would fail.
- Open: publish the two missing packages, then bump pins to the feed versions and restore/build/test. Docker files
  (`deploy/`, `deploy/local/`) still use the local folder and need the same change.
- Edge case: the context-core guard blocks piping `curl` output into an interpreter. Save to a file, read, then parse.

### Later the same day: pins moved to the feed (cdavis: "change the version to the newest in the nuget repo")

- 10 `Nullref.*` pins: `2026.1102.2005` -> `2026.1226.1927`. The two packages not on the feed keep their versions.
- `src/nuget.config` and `deploy/local/nuget.docker.config`: feed added for `Nullref*`; local folder mapped to the two
  missing IDs only. `deploy/nuget.docker.config`: feed added (not build-tested).
- Verified: restore into an empty package cache, `dotnet test` (1,520 passed, 138 skipped, 0 failed), Docker `build`
  stage of `deploy/local/Dockerfile`.
- Mistake fixed: `sed` turned `Directory.Packages.props` into LF line endings; restored to CRLF.
- Not done: `public-copy/` still has the old pins and config. Nothing committed.
- `public-copy/` updated with the same package changes (asked by cdavis); tests 1,520 passed, 138 skipped, 0 failed
  with an empty package cache; its single commit amended. Supersedes "Not done: public-copy" above.
- Found while doing it: that commit's author was a different, work address, although the repo's configured email is
  `cdavis@nullref.io` (the address I had reported). Open: cdavis to decide which goes public.
- cdavis approved: copy commit author changed to `cdavis@nullref.io` (amend). Nothing pushed.

## 2026-12-26: history squashed to one commit (asked by cdavis)

- Before: 118 commits on `main`; `executive-phase1`, `executive-release`, `restyle-clinical` all contained in `main`.
- Backup of all old refs: `C:\code\npi-history-backup-2026-12-26.bundle` (verified). It contains the old history; keep private.
- Left out of the new commit, kept on disk: `deploy/local/.env` (has a DB password), `r1.bundle` (old history).
- Not pushed. GitHub still has the old history until a force push; old commits and PR refs can stay reachable there
  after that, so a fresh repository is the sure way before going public.
