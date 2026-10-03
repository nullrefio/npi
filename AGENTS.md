# AGENTS.md

## What this is

**Nullref.NpiData**: the NPI provider registry broken out of Locumfy into its own platform. It has
a PostgreSQL database loaded from the public CMS NPPES file, a CSV import tool, a feature-sliced
service layer, a versioned REST API that is **open** (no authentication), and a public React
website where anyone can look up an NPI or search providers across many dimensions.

## Start here

**The coding standard is `C:\code\standards.md`** (outside this repo). The deliberate exceptions
are listed in `src/AGENTS.md` under **Deliberate deviations from the standard**.

Read order when arriving cold: `C:\code\standards.md`, then [`src/AGENTS.md`](src/AGENTS.md), then
`src/Nullref.NpiData.DataStorage/SCHEMA.md`, then the `AGENTS.md` of each project you touch.
[`PLAN.md`](PLAN.md) is the implementation plan; if the plan and the standard disagree, stop and ask.

Everything that builds lives in `src/`. Nothing builds from the root.

## Layout

```
PLAN.md            The implementation plan (status of each step is in src/AGENTS.md).
docs/              npi-profile.md: the full scan of the real NPPES file the schema is built from.
rebuild-db.bat     Drops and recreates the npidata database, then runs the migration runner (step 4).
update-npi.bat     Weekly update: downloads the new CMS weekly files and the monthly deactivation report and applies them.
schedule-weekly-update.bat  Registers update-npi.bat as a Windows scheduled task (Mondays 09:00).
src/               The platform: .NET 10 projects plus the React website.
```
