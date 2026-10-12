# Profile: NPPES side files (plan X1)

Profiled 2026-10-12 from the real monthly files (`..._20050523-20260913`, the 2026-09 full dump) and the real weekly files (`..._20260928-20261004`), both from the CMS NPPES download pages. Each zip carries `npidata`, `pl` (practice location), `othername`, `endpoint` and a `_fileheader` per file.

## The three files

| File | Monthly rows | Weekly rows | Notes |
|---|---|---|---|
| `pl_pfile` | 1,259,509 | 12,438 | Secondary practice locations. 8 columns read; the fax column is not mapped, so it is unreadable. |
| `othername_pfile` | 862,485 | 2,875 | Only organization additional names: `Provider Other Organization Name` plus a type code (3 doing business as, 4 former legal business name, 5 other). A person's former name stays in the main file. |
| `endpoint_pfile` | 605,622 | 3,868 | 497,591 NPIs. Types: DIRECT 359,599, CONNECT 94,778, SOAP 57,066, FHIR 47,777, OTHERS 45,727, REST 675. |

- Monthly names end `_20050523-YYYYMMDD`; any other start date is a weekly file. `NppesSideFile.IsWeekly(fileName)` implements that.
- The endpoint file has 20+ columns. **Not mapped (unreadable):** the affiliation's address, content type and description, "other use". Only the endpoint type and description, the endpoint itself, use code and description, affiliation flag and the affiliation's legal business name are kept.
- Longest values seen: `Endpoint` 1,000 characters, `Endpoint Description` 980. Columns are sized 1000 for both.

## Weekly versus monthly replacement

- A monthly file lists every provider's rows, so the importer replaces **all** rows of the table.
- A weekly file lists only the NPIs that changed that week, so it replaces the rows of the NPIs **it lists** (`@partial` in the merge SQL, bound from `ISnapshotImportSource.ReplacesOnlyListedProviders(fileName)`).
- **Known limitation:** an NPI that removed its last secondary location, name or endpoint in a week has no row in the weekly file, so the weekly import cannot see the removal. The old rows stay until the next monthly file replaces everything. Not fixable from the files alone.
- The side files are imported by the `update` command right after the main file (weekly and full), not by `refresh-all`. A failed side file does not undo the main import; the run prints `SIDE_FILES_FAILED=<names>` and exits with code 1.

## What was stored

Real-file import on the test database. The weekly `npidata` had been loaded first, so only **43,000 providers** existed to match, which is why the stored counts are small:

| File | Read | Stored | Rejected |
|---|---|---|---|
| pl | 1,259,509 | 8,706 | 0 |
| othername | 862,485 | 1,719 | 2 (SSN guard) |
| endpoint | 605,622 | 2,879 | 24 (SSN guard) |

Rows for an NPI that is not in `provider` are skipped by design (matched share, not a failure). 26 rows in total were rejected because an SSN-shaped value was in a text column; they are not stored or logged.

## Caveats

- **Matched share.** The stored counts above say nothing about a full load. The importers have not been run against a full NPPES load plus the full side files. Expect roughly the full read counts minus rows for NPIs absent from the main file.
- **Endpoints are personal-looking sometimes.** DIRECT endpoint values are messaging addresses and can look like a person's e-mail. They are shown on the profile under "Electronic contact", as written, never as a link, and there is no search on the address text (plan X-D3). The filter is by endpoint type only.
- Secondary locations follow the same display suppression as the main address: with a practice-address suppression the street lines are withheld and ZIP+4 is cut, in the profile, the list's matched location, and the exports.
- No country filter: secondary locations outside the US are stored with their country code and never match a ZIP or distance search (no `PostalCode5`).
