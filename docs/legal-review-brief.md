# Legal review brief: NPI Data

Prepared for outside counsel. Status: **draft, not yet sent.** Written from the code as of 2026-10-11 (plan W2.3, decision W-D8). Facts below are what the software does; anything marked **[Operator to complete]** is something the code cannot tell us.

Two things stay switched off until counsel has answered and the outcome is recorded in `src/AGENTS.md`:

- `Features:ExclusionBanner`: the public notice at the top of a provider page for a current HHS-OIG exclusion.
- `Features:BulkVerify`: uploading a list of up to 5,000 NPIs and getting a status file back. **Not built yet** (plan W4.1); it will be built behind the switch.

## 1. What the site is

A free, public, no-account website and open JSON API (nothing to sign in to; requests are rate limited per IP). It copies public registries and public data files into one searchable database and shows each record as the publisher released it. Operator: Nullref.io **[Operator to complete: legal entity name, jurisdiction, contact for legal notices]**.

The site is **not** presented as a credentialing or verification service. The footer, the terms page and the data disclaimer say so and tell users to verify at the primary source.

## 2. What the site shows about a person

Individual providers (NPI Type 1) are people. The data, by source, is on the public page `/data-disclaimer` (the per-source table: what it is, how it is matched, where to correct it). In summary:

| Shown | Source | Matching |
|---|---|---|
| Name, credential, sex, practice and mailing address, practice phone, taxonomy and license number as the provider self-reported, NPI, enumeration and update dates, active or deactivated | CMS NPPES registry | It is the registry itself |
| Medical school, graduation year, group practices, hospital affiliations, telehealth and Medicare assignment flags | CMS Doctors and Clinicians, Facility Affiliation | Exact NPI |
| HHS-OIG exclusion entry: authority, date, category as OIG lists it | HHS-OIG LEIE | **Exact NPI only.** No name matching. An entry without an NPI is never linked to anyone |
| Medicare enrollment, order/referring eligibility, opt-out and revocation records | CMS | Exact NPI |
| Medicare billing totals, top ten services, Part D totals | CMS utilization files | Exact NPI. Counts under 11 are hidden by CMS |
| Industry payment totals by category | CMS Open Payments | Exact NPI. The site says a payment is not evidence of wrongdoing |
| State license status | Texas Medical Board, California DCA | Exact license number and state |
| Shortage-area context | HRSA | County level, through the practice ZIP |

Not collected or not mapped: Social Security numbers, dates of birth, and (from the OIG file) names, UPIN, DOB and address. NPPES does not publish SSN or DOB. Importers map named columns only, so an unmapped column cannot be read.

Corrections are made at the source; the site cannot edit a record. The one in-house action is **display suppression** of a street address for a documented safety reason (see section 6).

### Record history (live, W3)

The profile page and `/changes` list dated changes this site detected when loading new data: deactivation, name, address (city, state and ZIP only, never a street), specialty or license listing, credential, OIG exclusion added or removed, Medicare revocation and opt-out. Entries repeat what a public source published, are kept 24 months, and use neutral wording ("Name changed to ..."). Counsel should read this together with section 2: it is a log of changes to public records, not a finding about a person, and the same FCRA question applies to a client that polls it through the change feed API.

## 3. The exclusion banner (switched off)

Shown only for an exclusion in effect (no reinstatement date) and never for a reinstated provider or an NPI the list does not carry. Exact text as built, with the values filled in from the record:

> **Listed on the HHS-OIG exclusion list**
> Listed since *12 Mar 2024*, type *1128(b)(4)* (*license revocation, suspension or surrender*). OIG lists this entry as *PHYSICIAN (MD)*.
> This NPI matches an entry on the HHS Office of Inspector General list of excluded individuals and entities. Entries are matched by exact NPI only. [Verify on OIG's own search](https://exclusions.oig.hhs.gov/).
> Source: HHS-OIG List of Excluded Individuals/Entities, with the date it was last loaded.

The wording says the NPI appears on the list; it does not say what the person did. A smaller "Excluded" badge also appears in search results and on the provider page header. The plan gates the banner only; **decide whether the badge needs the same gate.**

Questions: Is this wording acceptable for a public site that is not a consumer reporting agency? Does publishing the listing, as opposed to linking to OIG's own search, create exposure for a stale or mismatched record (the file is loaded monthly, and the site shows its as-of date)?

## 4. Bulk verify (planned, not built)

Planned output (plan W4.1), one row per input row: `row`, `npi`, `npi_valid`, `found`, `status` (Active / Deactivated / NotFound), `deactivation_date`, `last_name_match` (Yes / No / NotProvided), `name`, `credential`, `primary_taxonomy`, `excluded`, `exclusion_sources`, `medicare_status`, `license_found`, `license_status`, `license_expiration`, and one `as_of_*` column per source used. Input: `npi` (required), optional `last_name`, `license_state`, `license_number`; up to 5,000 rows; 10 uploads per hour per IP.

Handling: the upload is processed in memory and streamed back. **Nothing is stored; nothing but the row count is logged.** A notice above the upload links to the terms and says it is not primary-source verification.

## 5. Locumfy and other API use

The plan has the API polled by Locumfy: a nightly change feed filtered by a list of candidate NPIs, and the same lookups as the website. **[Operator to complete: what Locumfy is, who its customers are, what decisions its users make with this data (screening candidates for engagements? credentialing?), and whether any result is passed to a third party as a report about an individual.]** Counsel needs those facts to answer section 7.

## 6. Removal and suppression policy (public on `/removal`)

Corrections go to the source. A provider with a documented safety reason can ask us to hide a practice address, a mailing address or both. Then the street lines are `null` in the site, the API and the PDF, and the ZIP is cut to five digits; the provider remains findable by name, NPI, city, ZIP and distance; name, licenses and exclusions are unchanged; the address stays public at NPPES until the provider changes it there. Requests are handled by hand by the operator through a command line tool; there is no public endpoint. The `Reason` is kept internally and is not returned by the API. **[Operator to complete: who reviews requests, what documentation is accepted, how long we take to answer.]** The pages promise a hand review and a reply; confirm that is a commitment the operator will keep.

## 6a. Recruiter signal filters (switched off, executive release V6)

Behind `Features:RecruiterSignals` (off). The search can narrow by: licensed in at least N states, a license issued outside the practice state within the last 30 to 365 days, billing through at least N organizations, a largest group of at most N clinicians, Medicare volume at or above the 50th, 75th or 90th percentile of the same specialty and state, and a practice address change within 30 to 180 days. The provider page then shows a "Licenses and billing" line. Each is a count or a dated fact from a public file, never a score or a prediction. Billing through an organization is not employment, and a missing figure is never shown as a zero. **Counsel to decide** whether filtering a named individual by these facts is acceptable for the intended recruiting use, and whether the line should be shown on the public page.

## 6b. Staffing and finances figures named per facility (executive release V5)

The facility page, `/staffing-demand` and its CSV export show, **by facility name**, figures that the facility reported to CMS: from the hospital Medicare cost report (beds, payroll and resident full-time equivalents, total salaries, **contract labor for direct patient care**) and, for nursing homes, from the Payroll Based Journal (employee and contract nurse hours per quarter) and Care Compare (turnover, administrators who left, staffing rating, chain). The figures are matched by CMS Certification Number only, never by name, and each section shows its fiscal year or quarter and its source.

- **Presentation.** Contract labor is shown in dollars and as a share (contract labor divided by salaries plus contract labor); nursing homes show contract hours as a share of nurse hours. The words are CMS's own ("contract labor", "contract hours"). The site does not say "agency dependence" or any judgment, and does not say a share is high or low. Lists are ordered by share and can be re-ordered by dollars; both are orderings of a file, not ratings.
- **Outlier note.** A hospital whose share is above 25% (a documented constant, set from the distribution of the real 2024 file) is listed apart, **without a rank**, with the note "unusual for this file, check the cost report". The reason is that a cost-report line labelled contract labor can include contracted physician groups, so the largest values (for example the Kaiser Foundation hospitals) say how a health system books its physician arrangements, not how much agency staff it uses.
- **Other limits shown on the page.** Self-reported to CMS, a year or more old, and hospitals file for different fiscal years, so shares are not for the same months. Ownership flags next to a facility are shown as CMS publishes them, and a flag CMS leaves empty is "not published", never "no".

Questions for counsel: whether naming a facility next to a self-reported contract labor share, with the outlier note, creates defamation or unfair-competition exposure; whether the neutral wording and the dated source line are enough; whether the CSV export of the ranked list changes the answer; and what correction process to promise (the facility corrects its cost report or Payroll Based Journal submission with CMS; the site reloads on the next release).

## 7. Open questions for counsel

1. **FCRA.** Is the bulk verify output, or an API response used for screening, a *consumer report*, and is the operator a *consumer reporting agency*? The data is public-record, assembled from registries, and may be furnished to third parties who use it to decide whether to engage a clinician (possibly an employment or engagement purpose). Which uses of this site are in scope, and what would change the answer (no person-level scoring or judgment; exact-ID matching only; as-of dates; the primary-source notice; the terms)? What would be needed if the answer is yes (permissible-purpose certification, accuracy and dispute procedures, adverse-action notices)?
2. **Terms of use** (`/terms`): enforceability and wording of "provided as is", the limit of liability, the acceptable-use rules, and the statement that primary-source verification is the user's responsibility. Whether to restrict stated uses (employment or credit decisions) and whether the API needs an acceptable-use clause beyond the terms.
3. **Privacy** (`/privacy`): the statements about logs (IP, path, status kept 30 days; query strings not logged), no cookies, theme in local storage, uploads not stored. Whether any state privacy law applies to the operator, and whether anything on the page needs to be added (for example data subject request handling).
4. **Public-record sources:** any terms of use of CMS, HHS-OIG, HRSA, Census, the Texas Medical Board and California DCA that limit reuse, redistribution, or presenting the data without a verification notice. OIG describes its online search as the way to verify an exclusion; is a link to it, plus an as-of date, enough?
5. **Suppression:** whether hiding a street address creates any obligation or risk (for example if the same address is shown by another source on the site, such as a group practice address from CMS Doctors and Clinicians, which is **not** covered by suppression today).
6. **Accuracy and defamation exposure** for a mismatched or stale exclusion or revocation listing, and what correction process to promise.

## 8. Not covered by the code (flag to the operator)

- Docker keeps its own copy of the API's console output. The deployment now sends only warnings and errors there, capped at 3 files of 10 MB, so request logs with IPs live in the 30-day file sink. Abuse warnings (rate limit rejections) still carry the IP in docker's log and are not age limited. The privacy page says 30 days for request logs; confirm that is acceptable.
- ZIP searches send the five-digit ZIP to the Nullref geolocation service. The privacy page says nothing else is sent. **[Operator to confirm what that service does with it, and whether it calls a third party.]**
- No removal contact email is published until `VITE_CONTACT_EMAIL` is set at build time; the pages link to nullref.io until then.
