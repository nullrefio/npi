# Plan: research funding (NIH RePORTER)

A separate project. Companion to `PLAN.md` and the enrichment plans. Read order: `C:\code\standards.md`, `C:\code\jacksontherapy\src\AGENTS.md`, `PLAN.md`, `PLAN-provider-enrichment.md`, then this file. If this plan and the standard disagree, **stop and ask**.

**Prerequisite:** enrichment E1 (generalised importer) is done. E2 (training, groups) and X2 (PPEF reassignment) are recommended first, because they improve matching.

---

## 1. What it is and the value it adds

### The data
NIH RePORTER is the free public record of NIH-funded research: project title, principal investigator(s), funded organisation, fiscal year, award amount, institute, and linked publications. It is available through a public JSON API (refreshed weekly) and through **ExPORTER** bulk CSV files (annual project files; the weekly ExPORTER project updates were retired in 2021 in favour of the API).

### Value
- **Profile depth for academic clinicians:** "NIH-funded investigator: 3 active grants in cardiology" shows research leadership that NPPES, CMS and licence data never reveal.
- **Search:** find clinicians active in research on a topic or at an institution ("NIH-funded oncologists in Boston").
- **Locumfy:** identify academic and research-active clinicians, a distinct recruiting segment.
- **Marketing:** another integrated federal source with clear, positive information.

### The core difficulty: no NPI
RePORTER identifies investigators by an NIH **PI profile ID** and name, not by NPI. Linking needs **name-based matching**, which the other plans forbid for negative facts (E-D3). This plan allows it **only for this positive, informational section**, under the strict rules in §3. Many investigators are PhD scientists with no NPI; they are simply never linked.

---

## 2. What it involves

| Area | Work |
|---|---|
| Ingest | Annual ExPORTER project files for a chosen window, plus the API for the current fiscal year. Moderate size (hundreds of thousands of project-years). |
| Matching | A deterministic, scored matcher between RePORTER investigators and NPPES individuals using name, location, organisation and specialty signals; a hand-labelled validation set to set thresholds. |
| Presentation | Only high-confidence links are published, labelled as matched by name and location, with a way to report a wrong match. |
| Maintenance | Weekly API refresh of the current year; matcher re-run after each NPPES load. |

Effort estimate: medium. The matcher and its validation are most of the work.

---

## 3. Decisions to confirm

| # | Decision | Recommendation |
|---|---|---|
| R-D1 | Name matching allowed here | Yes, only for this section, only above the confidence threshold, never feeding any filter or flag outside the research section. Say no to drop the plan. |
| R-D2 | Window | Projects active in the last 10 fiscal years. |
| R-D3 | Investigators | Contact PI and other PIs (multi-PI awards). Not co-investigators (not published as such). |
| R-D4 | Threshold | Publish only matches the validation set shows to be ≥ 98% precise. Report recall alongside. |
| R-D5 | Wrong-match reports | A "Report a wrong match" link opening a prefilled email to a project address (no accounts, no forms storing data). Confirmed reports go into `ResearchMatchOverride` (block or force). |
| R-D6 | Abstracts | Not stored. Title, institute, years, amount and a link to the RePORTER project page only. |
| R-D7 | Other agencies (e.g. ClinicalTrials.gov investigators) | Out of scope; the matcher is reusable later. |
| R-D8 | Kind | `NihReporter` 38 (confirm free). |

---

## 4. Data model

| Table | Key fields | Notes |
|---|---|---|
| `ResearchInvestigator` | `PiProfileId` 20 (unique), `FirstName` 35, `MiddleName` 20?, `LastName` 35, `LatestOrganization` 200?, `LatestCity` 40?, `LatestState` 2? | From project PI lists |
| `ResearchProject` | `ProjectNumber` 30 (unique per FY), `CoreProjectNumber` 20 `[Indexed]`, `FiscalYear` int, `Title` 300, `Institute` 20, `ActivityCode` 5, `OrganizationName` 200, `OrganizationCity` 40, `OrganizationState` 2, `ProjectStart` / `ProjectEnd` DateTime?, `AwardAmountDollars` long?, `Terms` string? 1000 (NIH-provided keywords, for search) | One row per project-year |
| `ResearchProjectInvestigator` | `ResearchProjectId`, `ResearchInvestigatorId`, `IsContactPi` bool | |
| `ProviderResearchLink` | `ProviderId` (FK, Cascade, `[Indexed]`), `ResearchInvestigatorId` `[Indexed]`, `Score` int (0–100), `MatchMethod` 50, `MatchedOn` 200 (which signals agreed), `MatcherVersion` 20 | Only rows ≥ threshold are written |
| `ResearchMatchOverride` | `PiProfileId`, `Npi`, `Action` (`Block` / `Force`), `Reason` 500, `Date` | Applied after scoring; survives re-runs |

`ResearchProject` and investigators are snapshot-replaced per import; links are recomputed by the matcher.

---

## 5. Matching rules

Candidates: NPPES **individuals** whose last name matches exactly (normalised: case, diacritics, hyphen/space, suffix removed) and first name matches exactly or by initial.

Signals and example weights (tuned on the validation set):

| Signal | Example |
|---|---|
| Middle initial agrees | + |
| PI organisation city/state = NPPES practice or mailing city/state, or any X1 secondary location | ++ |
| Organisation name matches a PPEF billing-through group (X2) or E2 group / facility affiliation | +++ |
| Credential is MD/DO/PhD-compatible with an investigator role | + |
| Taxonomy/specialty consistent with the institute or terms (e.g. NCI ↔ oncology) | + |
| More than one NPPES candidate within the same state with the same full name | − (ambiguity penalty; ties never match) |

Hard rules: no match if two candidates score within 10 points of each other; no match on name alone; organisation-only signals never match without a location or affiliation agreement.

Validation: `docs/research-match-validation.csv`, at least 300 investigator → NPI pairs labelled by hand from institution faculty pages and RePORTER profiles, including true negatives. Precision and recall per matcher version recorded in `Import/AGENTS.md`.

---

## 6. Phases

### Phase R0: Profile and measure
Profile the ExPORTER files and the API (fields, PI ID stability, multi-PI encoding). Build the validation set. Run a first matcher prototype and record precision/recall. **Stop and report** if ≥ 98% precision can't be reached with useful recall (target ≥ 50% of investigators who have an NPI).

### Phase R1: Import
`import --source NihReporter --dir <ExPORTER folder>` for past years; `--api --fiscal-year <yyyy>` for the current year through the API (paged, rate-limited, per NIH's API guidance). Snapshot replace of projects and investigators.

### Phase R2: Matcher
`match-research` command, run after each RePORTER import and each NPPES load. Writes `ProviderResearchLink` with matcher version; applies overrides; records counts on the `ImportRun`.

### Phase R3: Services, API, website
- `ProviderModel.Research`: active and past projects (title, institute, years, amount, link), totals, and the match wording "Matched to NIH investigator profile by name and location".
- Filters: `HasNihFunding` (bool?), `NihActiveOnly` (bool), `ResearchTerm` (text, contains over `Terms` and `Title` of linked projects).
- Endpoint: `GET api/v1/research/project?term=&state=&institute=` (paged), anonymous.
- Website: "Research funding" profile section with the report-a-wrong-match link; filter-panel options; About page row describing the source, the matching method and the measured precision.

---

## 7. Tests
- Name normalisation and candidate selection; each signal; ambiguity rule; overrides (block and force) surviving a re-run.
- Validation-set test that fails the build if precision for the current matcher version drops below the threshold.
- Import of ExPORTER sample files and recorded API responses.
- Service, API binding, anonymous-access and website component tests; smoke render with and without research data.

## 8. Definition of done
- [ ] Validation set committed; precision ≥ threshold and recall recorded per matcher version.
- [ ] 10-year window imported; current year refreshed weekly through the API.
- [ ] Research data never affects any filter, flag or badge outside the research section.
- [ ] Every linked section shows the match wording and the report link; About page explains the method and precision.
- [ ] Deviations recorded with "do not fix back": name-based matching allowed only for this positive section; overrides table; abstracts not stored.
