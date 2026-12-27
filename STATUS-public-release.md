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
- Force-pushed `main` and deleted `restyle-clinical` on GitHub (approved by cdavis). PR refs 1-4 still hold old commits
  there, so use a fresh repository before going public.

## 2026-12-26: README rewritten for visitors (asked by cdavis, audience: potential employers)

- Added a demo video link and thumbnail (`docs/screenshots/demo-video.png`, links to https://npidata.cc/demo/demo.mp4),
  who it is for, a capability table, engineering highlights and "Designed and built by Chris Davis".
- GitHub removes `target="_blank"`, so a README cannot force a new tab or pop-up.
- `public-copy/` commit amended with it. The private original has the edit uncommitted. Nothing pushed.
- Open: create the new public repository; preview the page there; optionally upload the MP4 in GitHub's editor for an
  inline player.

### README figures (asked by cdavis: highlight sources, raw data and database size)

- 49 public datasets: `SourceCatalog` has 51 entries; not counted: NPPES weekly (same data as the full file) and the
  Nullref geolocation service. cdavis had estimated about 26.
- Raw files: `D:\npi` is 28-29 GB, unpacked, including a little that is not a source (`jc-market`). NPPES CSV 11 GB,
  Open Payments general 8.6 GB, utilization by service 3.1 GB.
- Database: `pg_database_size` = 22 GB on local PostgreSQL 17.7, 9,797,327 providers. 42 file kinds there show a
  successful run, so a load of every catalog entry may be somewhat larger.

### License (chosen by cdavis, 2026-12-26)

- PolyForm Noncommercial 1.0.0, "all other rights reserved", commercial contact `cdavis@nullref.io`, holder "Chris Davis".
- Text downloaded (approved by cdavis) from polyformproject/polyform-licenses, tag 1.0.0, unchanged below two notice lines.
- Added to `LICENSE` and a README section, in this repo and in `public-copy/` (commit amended).
- Note: this license lets charities, schools, health organizations and government bodies use the code free.

### Commit and push (asked by cdavis, 2026-12-27)

- The README rewrite, thumbnail, license and this record are committed here and pushed to `origin/main` (private repo).
  This replaces the "uncommitted" and "not pushed" notes above for this repo. `public-copy/` is still unpublished.

### Library update (asked by cdavis, 2026-12-27)

- `Nullref.Common.*` (9 packages) and `Nullref.EFCore.Extensions` -> 2026.1227.1929; `Nullref.Analyzers.CommandQueryGenerator`
  -> 2026.1227.2027, now on the web feed, so it no longer comes from the local folder. EFCore.Extensions was not named but
  ships at the same version as Common.
- `Nullref.Geolocation.ApiGateway.ApiClient` stays at 2026.914.1757 from `C:\code\nullref-nuget`: it is not on the web feed.
- Verified: restore into an empty cache, build (0 errors, 6 warnings), tests 1,520 passed / 138 skipped / 0 failed, and the
  `deploy/local/Dockerfile` build stage with `--no-cache`. `deploy/nuget.docker.config` was not build-tested.
- Committed and pushed to `origin/main` at cdavis's request. `public-copy/` still has the old pins.

### Geolocation client from the public feed (asked by cdavis, 2026-12-27)

- `Nullref.Geolocation.ApiGateway.ApiClient` 2026.914.1757 -> 2026.1227.2106, now on https://nuget.nullref.io. Common,
  generator and EFCore.Extensions were already newest.
- Edge case: the new client needs `NodaTime` >= 3.3.7 (restore failed NU1109 at 3.3.4). Pin raised to 3.3.7.
- Removed the local package folder from both `src/nuget.config` and Docker configs, both compose files, the local Dockerfile,
  `install.ps1`, the `.env.example` files and docs (Claude, since nothing restores from it now). The API client project still
  *packs* to `C:\code\nullref-nuget`; unchanged.
- Verified with an empty cache: build 0 errors / 6 warnings, tests 1,520 passed / 138 skipped, both Docker builds
  (`deploy/local/Dockerfile`, `deploy/Dockerfile.dotnet`), both compose files parse. A full `docker compose up` was not run.
- A test run made right after a failed restore uses old binaries and still reports passed: check restore and build first.
