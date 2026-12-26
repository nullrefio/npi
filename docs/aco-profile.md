# ACO participation profile (plan W12.0)

Status: **profiled 2026-10-11. Result: no-go on participant pages; nothing built.**

## Files profiled (data.cms.gov, downloaded through the catalog `data.json`)

| Program | File | Rows | Identifier columns | NPI | CCN | TIN |
|---|---|---|---|---|---|---|
| Medicare Shared Savings Program, PY2026 | `PY2026_Medicare_Shared_Savings_Program_Participants.csv` | 15,370 | `ACO_ID`, `Par_LBN` (participant legal business name), `ACO_Name`, service area, track flags, contact names | **none** | **none** | **none** |
| ACO REACH, PY2024 providers | `ACO_REACH_PY2024_PRVDR_PUF.csv` | 234,886 | `aco_id`, `par_lbn`, `aco_name`, `perf_year`, start and term dates, `prvdr_class`, waiver flags | **none** | **none** | **none** |
| ACO REACH, entities | `ACOREACH_PUFDataset_20260505.csv` | 74 (PY2026) | entity id, legal business name, address, agreement option, service areas | n/a (entity level) | n/a | n/a |

Every column of both participant files was counted. In neither is there a field that is a 10-digit NPI, a 6-character CCN or a TIN. A participant is only a name: for a group practice a business name, but in the REACH file also an **individual practitioner's name** (the second row of the file is a person).

## Rule applied

The plan links a participant to a provider or facility **only by a published NPI or CCN**, never by name. Linked participants are therefore **0% of rows**, under the plan's 10% line, and the plan's own fallback is "ship only the ACO pages".

## Decision: no-go on participant pages

- Without a link, the feature would not tell anyone that *this provider* is in *that ACO*, which is the reason to build it.
- A participant list would put about 250,000 unverifiable names on public pages, many of them individuals, with no way to tie a name to a registry record.
- The part that is clean is the ACO directory itself (511 MSSP and 74 REACH entities: id, name, program, track, service area states, start date). It needs two small tables and one importer. It is **not built**; it is an option if a standalone ACO list is wanted. Ask before building it.

No table, importer or page exists for ACOs.
