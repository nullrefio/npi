# Plan: market intelligence for executives and medical recruiting

Companion to `PLAN.md`, the enrichment plans, `PLAN-easy-wins.md` and `PLAN-shortage-map.md`. None of those files changes. Read order: `C:\code\standards.md`, `C:\code\jacksontherapy\src\AGENTS.md`, `PLAN.md`, `PLAN-provider-enrichment.md`, `PLAN-provider-enrichment-2.md`, `PLAN-easy-wins.md`, then this file. If this plan and the standard disagree, **stop and ask**.

This is an ideas-and-priorities plan, written 2026-10-28 after a review of the repo and the live npidata.cc source catalog. It answers three questions: what more data can be added, what can be built from the data already loaded, and what would stand out to an executive or a medical recruiting business. Each item gets a phase ID so later work can pick it up. Each new source still starts with a profile run (`docs/profile-<kind>.md`), as in every other plan.

---

## 0. Where the platform stands

### What exists
- 48 source kinds in the catalog, across identity, training, exclusions, licenses, Medicare status and activity, shortage areas, prices, facility ownership, 340B and VA, area context, equipment suppliers and industry payments.
- Pages: search, provider, facility, specialty and location landing pages, shortage map, price lookup, VA facilities, equipment suppliers, change feed, bulk verify, sources, about and the legal pages.
- Search already filters on graduation year, medical school, group PAC ID, facility CCN, HCPCS performed, telehealth, Part D, Medicare status, exclusions, shortage and underserved county, radius and secondary locations.

### What is missing in production (checked against `GET https://npidata.cc/api/v1/source` on 2026-10-28)
33 of 48 sources are loaded. **Not loaded on the live server:** NPPES weekly, practice locations, other names, endpoints, state Medicaid exclusions, Texas and California boards, the fee schedule, facility enrollment, facility owners, 340B, VA, Census ACS, CBSA delineation (state Unknown) and BLS wages. HPSA reads Stale. Open Payments shows only 2,646 rows read, which looks like a partial load and needs checking.

Consequences that matter for this plan:
- **The change feed is empty** (`/api/v1/provider/changes` returns no items) because the weekly NPPES files have never loaded. Every "who moved, who's new" feature below depends on weekly loads running.
- **No area context in production.** Population, per-100k supply, metro areas and wages are all missing, and those are the core of any market report.
- **No ownership data in production.** The private equity, holding company and REIT flags are already modeled in `FacilityOwner`, but nobody can see them.

**Phase A0 (do first): finish the production load.** This is the planned rebuild to Postgres 17 plus `push-db-to-server.bat`, if the local database holds these sources, or `refresh-all` on the server for the ones it doesn't. Then schedule the weekly NPPES update so `ProviderChange` starts filling. Nothing else in this plan is worth showing until that's done.

---

## 1. The idea: from lookup to market intelligence

Today the site answers "who is this provider?" Executives and recruiters ask different questions:

- Where is the demand for a specialty, and where is the supply thin or aging?
- Who employs these clinicians in a market, and who owns those employers?
- Which clinicians are likely open to a move or locum work right now?
- What does the job pay, and what incentives (loan repayment, visa waivers) come with it?
- Which hospitals and nursing homes lean on contract labor, and so buy staffing?

The platform already joins NPI-level facts (specialty, training, billing org, volume, licenses) to place-level facts (county, shortage, population, wages). No free public tool joins them like this. The work below turns those joins into pages, maps and a downloadable brief.

---

## 2. Part A: features from data already in the schema (no new source)

Ranked by how much they would stand out. Each one needs only what's already in the schema, though most need phase A0 for the production data.

### A1. Market brief per specialty and area (top pick)
A page at `/market/:specialty/:state?/:metroOrCounty?`, plus a downloadable PDF "market brief" in the same style as the provider PDF (with the "nullref.io" footer). One screen answers "should we recruit here, and how hard will it be?"

| Section | Built from |
|---|---|
| Supply: active clinicians, per 100k, against the state and national median | `AreaProviderSupply`, `AreaDemographics` |
| Workforce age: distribution of graduation years; share 30+ years out ("retirement exposure") | `ProviderClinicianProfile.GraduationYear` |
| New entrants: NPIs enumerated in the last 12 months in the specialty | `Provider` enumeration date |
| Demand context: population, 65+ share, insurance mix, HPSA and MUA/P designations, health center sites | ACS, `ShortageArea`, `UnderservedArea`, `HealthCenterSite` |
| Pay context: BLS median wage for the matching SOC occupation in the metro | `OccupationWage` |
| Top employers: organizations receiving the most reassignments in the specialty | `MedicareReassignment` + PPEF enrollments |
| Medicare activity: total services and beneficiaries for the specialty in the area | `ProviderPracticeSummary` |
| Ownership: share of facilities with a private equity or holding company owner | `FacilityOwner` |

Every section keeps the existing rules: each figure carries its source and as-of date, and area facts describe the area, never a person.

### A2. Opportunity map (extend the shortage map)
Generalize `/shortage-areas` into `/map` with a **metric selector** and a **specialty selector**, colored by county:
- clinicians per 100k for the chosen specialty;
- retirement exposure (share with graduation year 30 or more years ago);
- new entrants in the last 12 months;
- supply gap: per-100k against the national median, combined with HPSA and MUA/P;
- (after Part B) contract-labor spend, disease prevalence, Medicare Advantage share.

The MapLibre page, county GeoJSON and county panel already exist, so this is mostly an API that returns one number per county for a chosen metric, plus a legend. A "compare two metrics" view (for example supply against 65+ population) makes the strongest executive screenshot.

### A3. Organization pages: employer rosters
A page per billing organization at `/organization/:npiOrPacId`, built from PPEF reassignments, CMS group affiliations (PAC ID) and facility affiliations:
- headcount by specialty and credential, with a map of practice locations;
- the hospitals its clinicians are affiliated with;
- owners and the PE, holding company and REIT flags where the organization is also an enrolled facility;
- **quarter-over-quarter change**: clinicians who joined or left since the last PPEF release (needs A7).

Plus a leaderboard: "largest employers of {specialty} in {metro}". For recruiters this is the target-account list; for executives it is the competitive landscape.

### A4. Ownership and private equity explorer
`/ownership` and `/owner/:pacId`: the portfolio of every owner (all facilities that list the same owner PAC ID), a map of PE-owned and holding-company-owned facilities by type (nursing home, hospice, home health, hospital, rural health clinic), and counts by state. The data is already modeled (`FacilityOwner.IsPrivateEquity`, `IsHoldingCompany`, `IsReit`, ownership percent, association date). Executives, journalists and investors look for exactly this, and the free alternatives are poor. The presentation stays neutral: "CMS lists {owner} as {role}", and a role is not always an ownership stake.

### A5. Recruiter signals: new search filters and presets
All of these come from columns already stored:

| Signal | Source | Why it matters |
|---|---|---|
| Licensed in N states (count of distinct `ProviderTaxonomy.LicenseStateCode`) | NPPES | Clinicians licensed in 3 or more states are locum- and telehealth-ready |
| New state license issued in the last 90 or 180 days | `StateLicense.IssueDate` (WA, DE now; TX, CA once loaded) | A new license in another state is the strongest public sign of a planned move or locum work |
| License expiring soon | `StateLicense.ExpirationDate` | Credentialing and re-engagement |
| Reassigns to 2 or more organizations | `MedicareReassignment` | Works at several places: often contract or locum |
| Solo or small group (group member count) | `ProviderGroupAffiliation` | Independent clinicians; practice-acquisition targets |
| Years in practice band | `GraduationYear` | Early career (open to moves), late career (succession) |
| Recently moved practice address | `ProviderChange` (needs weekly loads) | Just moved: a bad time to recruit, or a sign of a new employer |
| New NPI in the last 90 days | enumeration date | New graduates entering the market, mostly NPs and PAs |
| Medicare volume percentile within specialty and state | `ProviderPracticeSummary` | Productivity proxy for physician recruiting |

Ship as **presets** on the search page ("Locum-ready", "Recently licensed elsewhere", "Independent and late career", "New graduates"), each just a saved set of filters in the URL. Presets show off the data without the user having to know the filters exist.

### A6. Lookalike search
"Find clinicians like this one" on the provider page: same taxonomy, similar years in practice, same credential, similar volume band, within a radius or state, optionally from a different employer. A recruiter who has one good hire can find twenty more. It needs a scored query over existing columns, not machine learning.

### A7. Snapshots and movement over time
Several sources are replaced whole each load (PPEF, Doctors and Clinicians, facility owners). Keep a **diff per load** the way `ProviderChange` does for NPPES, so the site can show:
- employer changes: a clinician's reassignment moved from org X to org Y between quarters;
- ownership changes: a facility's owner set changed (a CHOW signal from our own data, see N7);
- **migration flows**: state-to-state and metro-to-metro moves of clinicians by specialty, as a map with flow lines and a monthly "workforce movement" summary.

New `ProviderChangeTypeConstants` values (append-only): `ReassignmentAdded`, `ReassignmentEnded`, `GroupJoined`, `GroupLeft`, `FacilityOwnerChanged`, `StateLicenseIssued`.

### A8. Compare markets
`/compare?areas=...&specialty=...`: two to four metros or counties side by side using the A1 sections. It answers the executive question "Phoenix or Denver for the next clinic?" in one screen.

### A9. Watch feeds without accounts
The project has no accounts or auth, and this keeps it that way. Any search or list of NPIs gets a **feed URL** (Atom, JSON and CSV) of `ProviderChange` events matching it: the query string is the subscription. Credentialing teams and recruiters can plug it into Slack, email or a spreadsheet. The change feed API already supports cursors; this adds the filter and the formats.

### A10. Monthly "state of the workforce" page
An auto-generated page each month: new NPIs by specialty and state, deactivations, movers, new exclusions and revocations, new PE-owned facilities, shortage designation changes. It is shareable, good for search traffic and a ready-made marketing post. It is built only from `ProviderChange` and `ImportRun` counts.

---

## 3. Part B: new public data sources

Ranked by value to recruiting and executive users. All are free, bulk and public, and published by a federal agency unless noted. Keys are given so the join is clear. **Each needs its own profile step**, because several CMS datasets were reorganized in 2025 and 2026, and some (marked) now show up mainly on data-rescue mirrors.

### N1. Hospital cost reports (HCRIS): the demand signal for staffing (top pick)
- **What:** CMS's "Hospital Provider Cost Report" dataset: one row per hospital per fiscal year, from Form CMS-2552-10.
- **Key:** CCN, which joins to `Facility` and `FacilityEnrollment`.
- **Fields worth taking (from the CMS data dictionary):** number of beds, FTE employees on payroll, intern and resident FTEs, **contract labor: direct patient care**, total salaries, total patient revenue, net income, rural or urban, provider type, type of control (nonprofit, proprietary, government), charity and uncompensated care.
- **Features:** "Hospitals spending the most on contract labor" by state (the buyer list for locum and travel staffing); contract labor as a share of salaries; operating margin; teaching intensity (residents per bed); a hospital panel on the facility page.
- **Profile check:** the dataset's current location and year coverage on data.cms.gov; the full HCRIS raw files are the fallback.

### N2. Nursing home staffing and turnover
- **What:** (a) Payroll Based Journal Daily Nurse Staffing: hours per day by role (RN, LPN, CNA, administrator and others), **split into employee and contract hours**, per facility, quarterly. (b) Nursing home Provider Information (Care Compare): staffing ratings and **nursing staff turnover** and administrator departures.
- **Key:** CCN, which joins to SNF `FacilityEnrollment` and so to `FacilityOwner` (PE flags).
- **Features:** an agency-reliance leaderboard (contract share of nursing hours) by state and owner; turnover by owner; "PE-owned nursing homes and their staffing" (A4 plus N2). This is the clearest public demand signal for nurse staffing firms.

### N3. DOL foreign labor disclosure data (LCA and PERM): real pay offers
- **What:** the Office of Foreign Labor Certification's quarterly disclosure files. Each LCA row carries the employer, the SOC code and job title, the worksite city, state and ZIP, the **offered wage range** and the prevailing wage. PERM adds permanent offers. FY2026 files through Q3 have been released.
- **Key:** employer name and FEIN plus worksite ZIP. No NPI, and no employee names in the fields taken.
- **Features:** physician, NP, PA and nurse **offered salaries by employer and metro**: actual offer data, unlike BLS's all-worker medians; "employers that sponsor visas" for IMG recruiting; a pay panel in the market brief (A1).
- **Rule:** shown as a standalone employer and wage lookup. An employer is linked to an organization page only where the match is exact and reviewed, never by fuzzy name matching (E-D3).

### N4. Recruiting incentives: NHSC, Nurse Corps, J-1 waivers
- **What:** HRSA National Health Service Corps and Nurse Corps approved sites (data.hrsa.gov, profile to confirm the bulk download) plus the **HPSA scores** already in the HPSA file.
- **Features:** badges on organizations, facilities and map counties: "NHSC loan repayment site", "HPSA score {n} (primary care, dental, mental health)". Conrad 30 J-1 waiver eligibility follows from HPSA, MUA/P designations, so the site can say "in a designated area" with a link to the state program. Recruiters lead job ads with these incentives, so this is cheap and high value.

### N5. Disease burden: CDC PLACES
- **What:** CDC PLACES county (and tract) model-based estimates: diabetes, obesity, COPD, CKD, depression, high blood pressure, cancer and others; a 2025 release is published.
- **Key:** county FIPS, which joins straight onto the existing county layer.
- **Features:** need against supply maps, such as diabetes prevalence against endocrinologists per 100k, depression against psychiatrists and psychologists, or CKD against nephrologists. A small checked-in mapping of conditions to taxonomy groups drives a "demand index" in A1 and A2.

### N6. Medicare beneficiaries and Medicare Advantage share
- **What:** CMS Medicare Monthly Enrollment (county: total beneficiaries, original Medicare against MA) and, optionally, the Geographic Variation public use file (spending per beneficiary).
- **Key:** county FIPS.
- **Features:** demand for Medicare-heavy specialties, and MA penetration, which is a strategy number every health system executive tracks.

### N7. Change of ownership (CHOW) files
- **What:** CMS change-of-ownership datasets for hospitals and skilled nursing facilities (SNF CHOW and SNF CHOW owner information; the data dictionaries were updated in January 2026), and similar files for other facility types where published.
- **Key:** CCN and enrollment ID, which join to `FacilityEnrollment`.
- **Features:** an M&A feed: "facilities that changed hands this quarter, by buyer", buyer portfolios over time, and PE acquisitions. Pairs with A4 and A10.

### N8. Market definitions and hospital market share
- **What:** the Dartmouth Atlas ZIP to HSA and HRR crosswalk (the standard health care market definitions) and the CMS Hospital Service Area File (Medicare discharges by hospital CCN by patient ZIP).
- **Features:** market briefs by hospital referral region (how health systems think about markets), and hospital market share maps for executives.
- **Check:** Dartmouth Atlas license terms; HSAF availability.

### N9. Licensure compacts and scope of practice (small reference tables)
- **What:** state membership in the Interstate Medical Licensure Compact, the Nurse Licensure Compact, the PA Compact and the counseling and psychology compacts, plus NP full, reduced or restricted practice authority by state. Hand-maintained, with a source link and as-of date per row (a few dozen rows each).
- **Features:** "An RN with a multistate license from {state} can work in these N states"; "NPs practice independently in {state}". This is one of the most-asked recruiting questions, and it makes A5's multi-state filter much smarter.

### N10. Hospital quality and patient experience
- **What:** Care Compare hospital star ratings (check what `CmsFacility` already stores), HCAHPS patient survey summary and Leapfrog-style public measures where free.
- **Features:** the "4-star hospital" line recruiters put in job ads, and a quality column in the employer leaderboard.

### N11. Population growth
- **What:** Census Bureau county population estimates (yearly, with components of change).
- **Features:** "fastest-growing counties with below-median supply" is a one-line pitch for where to open or recruit next.

### N12. Market Saturation and Utilization (verify first)
- **What:** CMS's county and CBSA saturation measures for home health, hospice, ambulance and other provider types.
- **Check:** the dataset now appears mostly on data-rescue mirrors, so confirm it is still published by CMS before building anything.

### Already planned, still open (no change, decisions pending)
- Payer directories (`PLAN-payer-networks.md`): the P0 gate failed and needs a crawl-strategy decision. A **Practitioner-only first release** (1 to 2 hours per payer) would already give "listed in Humana's, Molina's, Kaiser's and Cigna's directory", which recruiters value for credentialing.
- Texas and California boards, state Medicaid lists: built, but not loaded on production (A0).
- Illinois board (ODbL decision), Colorado (profession-aware key), more states: `docs/state-board-survey.md`.
- NIH RePORTER and ClinicalTrials.gov (research-active clinicians, a distinct academic recruiting segment): `PLAN-research-grants.md`, W13.
- Hospital price transparency and Transparency in Coverage: parked at no-go; leave parked.
- ACO directory (entities only): small, optional (`docs/aco-profile.md`).

### Not available as free public data (so don't plan for it)
Board certification (ABMS), the AMA Physician Masterfile, DEA registrations, residency and fellowship rosters (ACGME has no bulk file), clinician email and mobile numbers, MGMA-style compensation and actual employment status. Commercial vendors sell these; the honest pitch is that npidata.cc covers everything that is public, joined, dated and free.

---

## 4. What an executive would see first

If only a few things get built, build these in this order. They make the best demo and the strongest marketing page:

1. **A0**: production fully loaded, with the weekly change feed running.
2. **A1 market brief and PDF**: the single most "sellable" screen.
3. **A2 opportunity map** with the specialty selector: the screenshot for the home page and the demo video.
4. **A4 ownership and PE explorer**: data no free site presents well.
5. **N1 hospital contract labor and N2 nursing home agency reliance**: the staffing buyer lists.
6. **A5 recruiter presets**, especially "recently licensed in another state" and "locum-ready".
7. **A3 organization pages** with the employer leaderboard.

---

## 5. Suggested phases and rough size

| Phase | Work | Size | Depends on |
|---|---|---|---|
| A0 | Production load complete, weekly NPPES scheduled, Open Payments row count checked | S (mostly running existing scripts) | none |
| A5 | Recruiter filters and presets (license count, new license, multi-reassignment, group size, volume percentile) | S to M | A0 |
| A2 | Map metric API and selectors on the existing map page | M | A0 |
| A1 | Market brief page, API and PDF | M to L | A0, A2's metric queries |
| A4 | Ownership explorer and owner portfolio pages | M | A0 (owners loaded) |
| A3 | Organization pages and employer leaderboard | M | A0 |
| N9 | Compact and scope-of-practice reference tables | S | none |
| N4 | NHSC and Nurse Corps sites, HPSA score badges | S to M | profile |
| N1 | Hospital cost reports | M | profile |
| N2 | PBJ staffing and nursing home provider information | M (PBJ is large: daily rows per facility; store quarterly aggregates only) | profile |
| N5, N6, N11 | County-level PLACES, Medicare enrollment, population estimates | S each (county tables) | profile |
| A7 | Snapshot diffs for PPEF, groups and owners; migration flows | M to L | A0, a second quarterly load |
| N3 | DOL LCA and PERM wages | M (name normalization for employers, no NPI) | profile |
| N7 | CHOW feeds | S to M | profile; A0 (joins to existing enrollments) |
| A6, A8, A9, A10 | Lookalike, compare, watch feeds, monthly report | S to M each | A0, A7 for A9 and A10 |
| N8, N10, N12 | Market definitions, quality, saturation | S to M | license and availability checks |

---

## 6. Rules that still apply

- NPPES is the spine; absent is not negative; every figure carries its source and as-of date; neutral wording.
- **Area facts describe areas.** Demand indexes, shortage, wages and disease burden are never shown as a statement about an individual clinician.
- **Signals on individuals are facts, not predictions.** A5 shows "licensed in Washington since {date}", never "likely to relocate". The presets' names describe the filter, not the person.
- No name matching (E-D3), except under the `PLAN-research-grants.md` rules. N3 employers link to organizations only by exact, reviewed matches.
- No addresses from license, exclusion, ownership or LCA files.
- The removal and suppression path (W2.2) covers every new page that shows an individual.
- `docs/legal-review-brief.md` gets a section for the recruiter signals (A5, A7) and the LCA wage data (N3) before they ship.
- Standard US spelling in all text.
