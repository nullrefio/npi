# Profile: CMS facility enrollment and All Owners files (plan X6.2)

Profiled on 2026-10-12 from the real files on `data.cms.gov` (all twelve downloads returned 200 from the build VM). Dataset family: "<Type> Enrollments" and
"<Type> All Owners" (PECOS), one pair per facility type, each published quarterly or more often. The newest files at the time:

| Type | Enrollments file (rows) | All Owners file (rows) |
|---|---|---|
| Hospital (incl. critical access and rural emergency hospitals) | `Hospital_Enrollments_2026.07.31.csv` (9,161) | `Hospital_All_Owners_2026.07.31_update.csv` (146,859) |
| Skilled nursing facility | `SNF_Enrollments_2026.07.31.csv` (14,410) | `SNF_All_Owners_2026.07.31_update.csv` (295,083) |
| Home health agency | `HHA_Enrollments_2026.07.17.csv` (11,494) | `HHA_All_Owners_2026.07.17.csv` (101,188) |
| Hospice | `Hospice_Enrollments_2026.07.17.csv` (5,802) | `Hospice_All_Owners_2026.07.17.csv` (70,444) |
| Rural health clinic | `RHC_Enrollments_2026.07.17.csv` (5,596) | `RHC_All_Owners_2026.07.17.csv` (66,807) |
| Federally qualified health center | `FQHC_Enrollments_2026.07.17.csv` (11,154) | `FQHC_All_Owners_2026.07.17.csv` (149,816) |

The catalog (`https://data.cms.gov/data.json`) also lists "Change of Ownership" files for hospitals and SNFs. They are **not** part of X6.2.

## File facts

- **Encoding is not UTF-8.** All twelve files contain a few Windows-1252 bytes (3 to 61 invalid sequences per file, about 170 in all). The importer's reader
  decodes UTF-8 and replaces such a byte with U+FFFD, so an accented letter in a name can show as a replacement character. Nothing fails and no row is lost.
  This is not worked around.
- **Header names are upper case with spaces**, owner columns end in ` - OWNER`. The hospital enrollment file writes `PROPRIETARY NONPROFIT`, the others
  `PROPRIETARY_NONPROFIT`. The header differs per type, so the importer lists every known column as optional and ignores unknown ones:
  - Enrollments: common 20 columns; HHA and hospitals add `PRACTICE LOCATION TYPE`, `LOCATION OTHER TYPE TEXT`; FQHC and RHC add `TELEPHONE NUMBER`; hospitals add the
    `SUBGROUP - *` flags, `REH CONVERSION *` and `CAH OR HOSPITAL CCN`; SNF adds `NURSING HOME PROVIDER NAME`, `AFFILIATION ENTITY NAME`, `AFFILIATION ENTITY ID`.
  - Owners: 38 columns; the SNF file adds `TRUST OR TRUSTEE - OWNER` and `PARENT COMPANY - OWNER` (and drops nothing).
- **Enrollment ID** (`O` + 14 digits, 15 characters) is unique within a file and **never repeats across the six files** (checked). Every owner row's enrollment ID is
  in the matching enrollment file, and every enrollment has at least one owner row.
- **CCN** is unique per enrollment row. It is **not always six characters**: 5 digits (the leading zero was lost: 934 hospitals, 1,226 FQHCs), 6, and a few 7 to 9
  character values with a letter suffix or odd shapes (`220083A`, `24T019A`, `330125001`; hospital file only for 8 and 9). One hospice row has no CCN. The facility lookup
  (`facility.ccn`) holds six characters, so the importer left-pads a **digits-only** value of 4 or 5 characters to six (same rule as `CmsFacility`) and keeps every other value as published.
- **NPI** is always 10 digits and **not unique** (hospitals: 9,161 rows, 8,706 NPIs; FQHC: 11,154 rows, 10,344 NPIs). `MULTIPLE NPI FLAG` is Y on 1,584 rows in all.
- **PAC ID (`ASSOCIATE ID`)** is 8 to 10 digits **with the leading zeros sometimes dropped**, and differently in the two files: `0042127045` in the RHC enrollments file is
  `42127045` in the RHC owners file. Every PAC is left-padded to 10 digits before it is compared or stored.
- **Owner type** `I` (individual) or `O` (organization). An individual row always has a name and never an organization name; an organization row never has a person name
  (zero exceptions in all six files).
- **Roles** (code and text, 12 values; SNF has 17): 25 contracted managing employee, 34 and 35 5% or greater direct and indirect ownership, 36 mortgage, 37 security,
  38 general partnership, 39 limited partnership, 40 corporate officer, 41 corporate director, 42 W-2 managing employee, 43 operational/managerial control, 44 other;
  SNF only: 63 managing control - governing body, 71 trustee of the SNF, 72 ADP of the SNF, 85 direct ownership interest, 86 indirect ownership interest.
  The text is stored as published.
- **`PERCENTAGE OWNERSHIP`** is filled on 22% to 65% of owner rows and is a **decimal** (`7.7`, `33.33`, `80.00`), 0 to 100, never above 100. The plan said whole numbers: it is stored as `numeric(18,4)`.
- **Association date** is always present, `M/d/yyyy` (zero padding varies) or `MM/dd/yyyy`. The importer reads both.
- **Yes/no flags** (`HOLDING COMPANY`, `PRIVATE EQUITY COMPANY`, `REIT`, `FOR PROFIT`, `NON PROFIT`, and others) are filled only on **organization** owners (`Y` or `N`); on individual
  owners they are empty, which is "not applicable", not "no". Stored as nullable booleans. Counts of `Y` among organization owners: private equity 138 (hospital), 744 (HHA), 755 (hospice), 196 (SNF); holding company 2,190 / 4,851 / 3,733 / 10,079.
- **No duplicate** (enrollment ID, owner PAC, role code) in any file.
- **Owners per enrollment**: up to 235 (hospital) and 207 (SNF); the 99th percentile is 48 and 72. An owner PAC can appear on hundreds of enrollments (the most-listed organization owner: 320 hospital, 385 SNF).
- Organization names are at most 70 characters, a person's full name at most 41, titles at most 35.

## What the importer keeps and what it never reads

Kept (enrollments): enrollment ID, provider type text, CCN, NPI, PAC ID, organization name, doing-business-as name, organization structure, enrollment state.
Kept (owners): enrollment ID, owner PAC ID, type, owner name (an organization's name, or first + middle + last for an individual), the owner's title, role code and text, percentage, association date, and
the five flags above.

**Never mapped, so unreadable by the importer (X-D6): every owner address column** (`ADDRESS LINE 1/2`, `CITY`, `STATE`, `ZIP CODE` of the owner), the owner's doing-business-as name, and the facility's own address and telephone (NPPES has them).
Also not kept: incorporation date and state, proprietary/nonprofit code, the hospital subgroup flags, the other organization type flags.

## Joins

- Enrollment ID links the two files of a type. Owners are loaded **after** their enrollments: an owner row whose enrollment ID is not in `facility_enrollment` is counted (`owner_without_enrollment`) and skipped, because the facility type comes from the enrollment.
- CCN links an enrollment to the facility page (`facility.ccn`, hospitals only for now).
- NPI links the enrollment to the organization's provider profile; the API reports whether a provider with that NPI is loaded.
- Owner PAC ID links an owner to every other enrollment that lists the same PAC (`GET api/v1/facility?ownerPacId=`). It is a filter, not an owner page.

## Real import results (2026-10-12)

All twelve files were loaded with the importer, enrollments first, then owners.

- 57,617 enrollments stored (hospital 9,161; SNF 14,410; HHA 11,494; hospice 5,802; RHC 5,596; FQHC 11,154 = 57,617).
- 889,969 owner rows stored. 25,725 of them are SNF rows with no owner name. CMS publishes them that way, so they are kept with a null name rather than rejected.
- 1 SNF owner row was rejected by the SSN guard (SSN-like text in `TITLE`). It is counted as a rejected row and not stored.
- CCN shape among stored enrollments: 57,240 six characters, 376 other shapes (kept as published), 1 null (the hospice row with no CCN).
- No owner row was skipped for a missing enrollment.

Not verified: the facility page was not opened in a browser, and only hospitals have a facility page, so the other five types are stored and returned by the API but not shown.
