# Payer directory endpoint survey (P0)

Date: 2026-10-19. Scope: `PLAN-payer-networks.md` phase P0. Method: `tools/probe_payer_fhir.py` (read-only: `metadata` plus one page of each resource) and timed paging samples of 400 to 1,500 records, run from a cloud container with one connection per payer, as P-D7 requires. No payer was crawled beyond a sample.

## Verdict: stop and decide before P1

The plan's P0 stop rule says to stop and report when the full crawl of the largest payer exceeds 48 hours. It does, by a wide margin, for three of the four payers that work without a login. NPI fill rate and terms are not the problem. Volume per request is.

| Payer | Base URL | Login needed | FHIR | `metadata` | Roles (PractitionerRole) | Practitioners | NPI where | Speed (sample) | Full role crawl, one connection |
|---|---|---|---|---|---|---|---|---|---|
| Cigna | `https://fhir.cigna.com/ProviderDirectory/v1` | No | 4.0.1 | 200 | no total offered (`_summary=count` answers 400) | no total | on the role (20 of 20) and on the practitioner | 28 s per 1,000 (1,500 records, page size 100) | unknown; about 8 hours per million roles |
| Humana | `https://fhir.humana.com/api` | No | 4.0.1 | 200 | 16,340,207 | 1,061,307 | practitioner only (0 of 500 roles carry it; 500 of 500 practitioners do) | 37.8 s per 1,000 roles; 5.6 s per 1,000 practitioners | about 172 hours (7 days); practitioners about 1.6 hours |
| Molina | `https://api.interop.molinahealthcare.com/providerdirectory` | No | 4.0.1 | 200 | 16,873,792 | 578,505 | practitioner only, as an identifier typed `NPI` with no system (20 of 20) | 39.8 s per 1,000 roles | about 187 hours (7.8 days) |
| Kaiser Permanente | `https://kpx-service-bus.kp.org/service/hp/mhpo/healthplanproviderv1rc` | No | 4.0.1 | 200 | 546,630 | 302,055 | practitioner only (20 of 20) | about 370 s per 1,000 roles (a 100-record page timed out after 120 s; 20 per page took 7.4 s) | about 56 hours, roughly |
| UnitedHealthcare / Optum | `https://flex.optum.com/fhirpublic/R4` | Stated as not required for public endpoints | not seen | 502 | not seen | not seen | not seen | not measured | not measured. The Azure gateway answered 502 to every request from the test network, so this needs a retry from the production host. |
| Anthem / Elevance | `https://totalview.healthos.elevancehealth.com/resources/unregistered/api/v1/fhir/cms_mandate/mcd/` | **Yes**: registration, then OAuth client credentials | n/a | not tried | n/a | n/a | n/a | n/a | out of scope: the plan is for no-login sources |
| Aetna, Centene / Ambetter | developer portals only; no production base URL found on their public pages | unknown | n/a | n/a | n/a | n/a | n/a | n/a | not assessed. Their portals need JavaScript, so a person must read them. |

Other facts:

- Every working endpoint is HL7 Da Vinci Plan-Net style FHIR R4 (4.0.1) and pages with `Bundle.link[next]`. Page size 100 is honored on Cigna, Humana and Molina.
- The role carries the network (extension mentions seen on Cigna, Humana, Molina and Kaiser) and, on Cigna and Molina, a new-patients extension. Humana's role mentions network on every sampled record.
- The NPI is on the **Practitioner** for Humana, Molina and Kaiser, so a crawl needs both resources and a join on the role's practitioner reference. Only Cigna also puts it on the role. The mapper must accept an identifier by system `http://hl7.org/fhir/sid/us-npi` **or** by type code `NPI` (Molina uses the type only).
- No rate limit or usage terms were stated on any payer page I could read (UnitedHealthcare's page gives none; Anthem's document says none). Read each payer's developer terms before P1.
- Latency is the limit, not bandwidth: 5 to 40 seconds per 1,000 records, rising for roles because the server resolves references.

## What the numbers mean for P-D7 ("2 requests per second, never parallel")

A page of 100 records takes 2.8 to 4 seconds on these servers, so a single connection already runs below 1 request per second. The 2-requests-per-second budget is never the constraint, and the "never parallel" half of the rule is what makes the crawl take days. Two options keep within the spirit of the rule:

1. **Allow a small fixed concurrency per payer** (for example 4 connections, still capped at 2 requests per second per payer in total). Humana would drop to about 2 days and Molina to about 2 days. This changes P-D7 and needs your decision.
2. **Crawl in slices** (by state through the location resource, or by specialty) and start with the states the site's users care about. This keeps one connection, gives useful data in hours, and fits "snapshot replace per payer" only if each slice is its own payer-state snapshot. This changes the data model in section 4.

A third path, **Practitioner only** (1.06 million on Humana, 0.58 million on Molina, 0.30 million on Kaiser), takes 1 to 2 hours per payer and gives "this NPI appears in {payer}'s directory" but not which network or location. That is a smaller promise than the plan's, and it is cheap to ship first.

## Recommendation

- **Do not start P1 as written.** The plan's own gate failed (full role crawl over 48 hours for Humana, Molina and Kaiser).
- Suggested path: build the framework with Cigna first (NPI on the role, simplest, unknown size), add a Practitioner-only mode for Humana, Molina and Kaiser, and decide on option 1 or 2 for roles after a day-long Cigna crawl gives a real count.
- Retry UnitedHealthcare from the production host, and have a person read the Aetna and Centene portals, before fixing the P-D1 list. Anthem needs registration and stays out unless you want to register.

## How to repeat the survey

```
python tools/probe_payer_fhir.py cigna=https://fhir.cigna.com/ProviderDirectory/v1 humana=https://fhir.humana.com/api
```

One JSON object per payer: `metadata` status, FHIR version, resource types, and for each of four resources the status, seconds, entries, total, whether a next page exists and the NPI count.
