# AGENTS.md

## What this is

Optional single-host deployment (plan step 15): PostgreSQL 16, the migration runner, the API, the built website behind nginx (so `/api` is same-origin), and the importer as a one-off profile.

Master rules: [`../AGENTS.md`](../AGENTS.md).

## Known gaps / verification status

- **Not run.** The agent VM has no Docker daemon, so none of these files has been built or started. Treat them as a starting point.
- The Nullref.* packages come from the private feed `C:\code\nullref-nuget`. `Dockerfile.dotnet` expects a copy in `deploy/nullref-nuget` (see `nuget.docker.config`); that folder is not committed.
- `.dockerignore` is not provided; add one excluding `**/bin`, `**/obj` and `**/node_modules` before building.
- The API trusts forwarded headers (`ForwardedHeaders__Enabled=true`) only because nginx sits in front of it; do not publish the API port directly.
