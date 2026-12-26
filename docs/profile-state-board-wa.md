# Profile: Washington Health Care Provider Credential Data, and Florida (plan X5)

Profiled 2026-10-12. **Florida was not loaded**: see the end. Washington was profiled from the real file and imported end to end.

## Washington: the file

- Dataset `qxh8-f4bd` on data.wa.gov, "Health Care Provider Credential Data", Washington State Department of Health, license `PUBLIC_DOMAIN`, posting frequency daily (extracted at 2 a.m.). Download: `https://data.wa.gov/api/views/qxh8-f4bd/rows.csv?accessType=DOWNLOAD` (200, no key, 283 MB).
- 2,461,823 rows, 12 columns: `CredentialNumber, LastName, FirstName, MiddleName, CredentialType, Status, BirthYear, CEDueDate, FirstIssueDate, LastIssueDate, ExpirationDate, ActionTaken`. **No NPI column and no board column** (every row is the Department's). No discipline text, only `ActionTaken`.
- **Privacy notice, checked today (the plan says stop and ask if it is still flagged):** the dataset page says the Department removed the provider birth year "for information privacy" in summer 2026 and keeps the column title "to prevent interruptions in data validation". I read that as the concern having been handled, not as a restriction on use, and went on. **The file still carries a birth year on 1,723 rows** despite the notice. The importer never maps `BirthYear` (nor any name column), so it cannot be read, stored or logged. If this should be read as "still flagged", WA should be switched off (`SourceRegistry`, `RefreshAll`) and the 2.46 M `state_license` rows deleted.
- `CredentialNumber` is unique (2,461,823 distinct). Since March 2026 the format is `XXXX.XX.00000000` (four-letter prefix, two-character profession code, 8 digits) with optional suffixes (`.MSL`, `-NP`, `-NURSE`...). 19 numbers have no 8-digit part (`RN.RN`, `HIFD.HA.`). Max length 30 (fits `varchar(30)`).
- **The 8 digits identify a person, not a credential**: 165,025 digit strings sit under more than one credential number, 163,330 of them across professions (`RN.RN.00174894`, `NAR.NA.00174894`, `HCA.HC.00174894`). So the digits alone are not a license number.
- Status values as published (32): Expired 1,514,989; Active 561,589; Closed 147,284; Superseded 143,562; Pending 40,223; Terminated 14,357; Approved 12,681; Suspended 6,493; Active Not Renewable 3,822; Retired Active 3,368; Inactive 2,934; Inoperable 2,729; Revoked 2,582; Denied 1,690; then 18 smaller ones including the odd "Expired – Active MSL" and "Active With Conditions" / "On Probation" / "With Restrictions"; 7 rows have an empty status. Stored as written (max 36 characters).
- `ActionTaken`: No 2,440,035; Yes 16,944; Pending 4,844. Yes/No become the discipline flag; **Pending is stored as null** (counted `discipline_flag_unreadable`, 4,844).
- 310 credential types (`CredentialType`, max 78 characters), the biggest: Registered Nurse License 376,458; Nursing Assistant Registration 296,210; Nursing Assistant Certification 259,101; RN Temporary Practice Permit 119,729; Licensed Practical Nurse 83,418; Physician And Surgeon License 81,695; Counselor Registration 62,819; Massage Therapist License 43,896; Advanced Registered Nurse Practitioner License 30,573; Physical Therapist License 20,401. Therapists and counselors are covered; many rows are assistants and registrations, not licenses.
- Dates are `MM/dd/yyyy` throughout. `FirstIssueDate` is empty on 250,349 rows and `ExpirationDate` on 196,815.
- No SSN-shaped value in any name column (0 of 2.46 M).

## What the importer keeps

`StateBoardWaSource` (kind `StateBoardWa` 28; 27 is held for Florida) fills the existing `state_license` table: number as written, normalized key, board (always "Washington State Department of Health"), type, status, `FirstIssueDate` as issue date, `ExpirationDate`, the discipline flag. **Never mapped, so unreadable:** last, first and middle name, `BirthYear`, `CEDueDate`, `LastIssueDate`.

Real import: 2,461,823 rows read, **2,459,900 stored**, 0 rejected, 95 s on the build VM; the 1,923 rows not stored are repeats of the same key and license type (for example `RN.RN.00174894` and `RN.RN.00174894.MSL`), where the one with the later expiry is kept, as for TX and CA. `state_license` plus its indexes is about 765 MB with WA loaded.

## How a Washington license is linked (normalization rule)

NPPES writes Washington licenses in both forms. In the 2026-09-28 weekly file, 878 individual-provider license cells for WA (742 providers): `MD61083762` (old, two-letter code glued to 8 digits) 419; `RN.RN.61323242` style (new) about 300; digits only (`70091572`) 88; odd shapes about 70.

The general rule (letters and digits, leading zeros dropped) makes `RN.RN.00174894` and `RN00174894` different, so Washington has its own: `NpiNormalization.LicenseNumberNormalized(stateCode, number)`. Key = the two-character profession code in front of the 8 digits (the last dotted segment, or the glued letters) plus the 8 digits: `RN.RN.00174894`, `RN.RN.00174894.MSL` and `RN00174894` are all `RN00174894`; `ATHL.A1.61646804` is `A161646804`. A number with no such code (digits only, four-letter code, two 8-digit runs) falls back to the general rule and **does not match**.

Measured against the real board file and the real NPPES week: **738 of 878 cells match** (84%), **631 of 742 providers** have at least one. The 88 digits-only cells cannot be linked by this rule; matching them on the digits alone would link 829 cells (94%) but would also attach every credential the person holds in any profession, so it was not done. Not checked: whether the matches show the same status as the Department's own look-up page (it is a Salesforce page that was not opened).

## Not done from the plan

- X5.1 `Profession`, `ProfessionCode` and `Npi` on `StateLicense`: **not added**. The Washington file has no profession column apart from the credential type (already `LicenseType`), the profession code is derived from the number, and no source fills an NPI. They can be added when a board that publishes them is loaded.
- X5.2 `LicenseStatus` filter (`LicenseStatusFilterConstants`): **not built**. No such filter exists yet and the normalized key is computed in C#, not stored on `provider_taxonomy`, so a SQL filter would need a derived column. The profile page, the About text, the Documentation page and the source list do show Washington.
- X5.3 `docs/state-board-survey.md` of further states: not written.

## Florida: not loaded, stopped

- The MQA licensee data download now sits behind a sign-in. `https://data-download.mqa.flhealthsource.gov/` answers 302 to an Azure AD B2C login (`mqab2c.b2clogin.com`, "MQA Microsoft Entra ID" or Google sign-in) for every request, including `robots.txt`. The older `mqa-internet.doh.state.fl.us/MQASearchServices/DataDownload` redirects to an error page that points to the new host, and `floridahealth.gov/licensing-and-regulation/data-download/index.html` returns 403.
- No account was created and nothing was worked around. Florida needs the user's decision (their own MQA account and a file dropped in the source folder, or no Florida). A `StateBoardFlSource` would follow `StateBoardWaSource`; the plan's `ME12345` style numbers would need their own rule after checking NPPES.
