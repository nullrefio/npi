# Profile: SAM.gov Exclusions public extract (plan X4.0, part 1)

Profiled on 2026-10-12 from the real file `SAM_Exclusions_Public_Extract_V2_26284.ZIP` (CSV inside, 78.6 MB, 11.9 MB zipped, dated Oct 11 2026). The download worked from the build VM without a key:
the file list is `https://sam.gov/api/prod/fileextractservices/v1/api/listfiles?domain=Exclusions/Public%20V2&privacy=Public` and the file itself is
`.../api/download/Exclusions/Public%20V2/<file>?privacy=Public`. A new file is published every day (the number in the name is the day of the year).
The importer's default source URL is the public data-services page, `https://sam.gov/data-services/Exclusions/Public%20V2?privacy=Public`.

## File facts

- 169,033 data rows, 31 columns, UTF-8 (no invalid bytes), comma-separated, every row the same width. `Record Status` is `Active` on every row: the extract holds active entries only.
- Columns: Classification, Name, Prefix, First, Middle, Last, Suffix, Address 1-4, City, State / Province, Country, Zip Code, Open Data Flag (empty), Blank (Deprecated) (empty),
  Unique Entity ID, Exclusion Program, Excluding Agency, CT Code, Exclusion Type, Additional Comments, Active Date, Termination Date, Record Status, Cross-Reference, SAM Number, CAGE, NPI, Creation_Date.
- **Classification**: Individual 133,782; Special Entity Designation 25,564; Firm 8,365; Vessel 1,322.
- **Exclusion Program**: Reciprocal 159,889; NonProcurement 9,112; Procurement 32.
- **Exclusion Type**: Prohibition/Restriction 135,945; Ineligible (Proceedings Completed) 28,907; Ineligible (Proceedings Pending) 2,604; Ineligible (Proceedings Complete) 1,363 (sic, two spellings); Voluntary Exclusion 214.
- **Excluding Agency** (55 values, up to 5 characters): HHS 70,194; OFAC 41,712; OPM 41,010; DOJ 3,220; empty 2,443; HUD 2,363; EPA 2,148; and others. Most of the file is not health care (OFAC sanctions, procurement bars).
- **SAM Number** is a 36-character GUID on every row and unique (the plan said 20 characters; the column is 40).
- **Dates** are `yyyy-MM-dd`. `Active Date` is empty on 11,016 rows. `Termination Date` is the word `Indefinite` on 159,656 rows and a date on 9,377 (the next ones are 2101-01-04, 2029-08-12, 2027-01-04). `Creation_Date` is always filled.
- No SSN-shaped value in any column.

## The NPI column

- Filled on 19,997 rows (11.8%): HHS 16,935, OPM 3,052, empty agency 10. Classification Individual 19,739, Firm 258. All values are 10 digits.
- **`0000000000` is on 12,454 of those rows** (HHS 12,065, OPM 389). It is a placeholder, not an NPI. The importer treats it, like blank, as "no NPI" (the LEIE importer does the same).
- That leaves **7,543 rows with a usable NPI, 5,066 distinct NPIs**: 2,771 NPIs on one row, 2,171 on two, 96 on three, a few on up to 14.
- 170 of the 7,543 rows repeat another row's NPI, classification, program, type, agency and dates under a different SAM number. They are stored as published (one row per SAM number); the API model shows one line per distinct listing.
- Of the usable rows: agency HHS 4,870, OPM 2,663, empty 10; type Prohibition/Restriction 7,540, Ineligible (Proceedings Pending) 2, Ineligible (Proceedings Complete) 1; program Reciprocal 7,543; indefinite 7,542; a dated termination 1; no active date 0. None is already terminated.
- 12 distinct usable NPIs fail the NPI check digit. They are kept (the match against NPPES decides) and will simply be unmatched.

## Risk to know about: an NPI shared by several names

47 usable NPIs appear on rows with different names (case ignored). Examples: `1366533390` as "authur bell" and "arthur bell" (a typo), but also `1023187499` on 13 rows with 12 different people, and `1982713020` with three. These look like an NPI of a clinic or
an employer entered for several excluded employees. The importer links by exact NPI only (plan E-D3: no name matching anywhere), so such a listing would show on the provider that owns that NPI although the excluded person is somebody else.
The same can happen in the OIG LEIE file. Names are never mapped, so the importer cannot detect it. Mitigation in the product: the website line says that the list names this NPI and links to SAM.gov for verification; nothing says that the provider is the listed person.

## What the importer keeps and what it never reads

Kept: SAM number, classification, exclusion program, exclusion type, excluding agency, active date, termination date (null and `IsIndefinite` for `Indefinite`), creation date.
Never mapped, so unreadable (principle 1 of the plan): name parts, every address column, Unique Entity ID, CAGE, CT code, Additional Comments, Cross-Reference, Open Data Flag, Record Status.

## Import check

`profile --Source=GsaSamExclusions` on the real file: 169,033 rows, 0 rejected, 7,543 stage rows, counter `no_npi` 161,490 (blank plus all-zero).
The matched share against a real NPPES load was **not** measured (no real NPPES data on the build VM).
