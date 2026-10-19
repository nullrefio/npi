# Profile: Delaware Professional and Occupational Licensing (`StateBoardDe` 54)

Profiled 2026-10-19 from the real file, exported with `https://data.delaware.gov/api/views/pjnv-eaih/rows.csv?accessType=DOWNLOAD` (52,132,801 bytes). Publisher: Delaware Department of State, Division of Professional Regulation. Dataset license: Public Domain. Updated daily at the source.

## Layout
Header: `last_name, first_name, combined_name, license_no, profession_id, license_type, City, State, Zip Code, Country, issue_date, expiration_date, disciplinary_action, license_status, Count`. Dates are `MM/dd/yyyy` in the download. The SODA `.csv` endpoint writes ISO timestamps (`2021-10-18T00:00:00.000`) that the importer rejects, so use the download link.

Mapped: `license_no`, `license_type`, `license_status`, `issue_date`, `expiration_date`, and `profession_id` as the board. **Never mapped, so unreadable:** `last_name`, `first_name`, `combined_name`, `City`, `State`, `Zip Code`, `Country`, `Count`, and `disciplinary_action`.

## Findings
- 354,952 rows; 354,719 stored after the importer keeps one row per state, number and type (233 repeats, latest expiry wins); 0 rejected. Import took 14 seconds.
- Every profession the Division licenses is present: Nursing 90,194, Medical Practice 37,879, Charitable Gaming 32,594, Real Estate 31,042, Electrical 27,166, Cosmetology 24,985, Controlled Substances 19,522, Accountancy 15,124, Pharmacy 12,898, and 29 more. Health boards (nursing, medical, pharmacy, therapy, dental, psychology, social work, veterinary, optometry, podiatry, chiropractic and others) are roughly 55% of the rows. Non-health rows are stored and never match an NPPES license; they cost space, not correctness.
- Status values (17): Expired 200,024; Active 118,139; Closed 30,890; Deceased 1,582; Inactive 1,203; Deactivated 978; Terminated 673; Suspended 600; Revoked 427; Annulled 96; Probation 85; and six rarer ones. Stored as the Division writes them.
- **`disciplinary_action` is `N` on all 354,952 rows**, including the Suspended, Revoked and Probation licenses. Reading it would show "no public discipline" for a license the Division itself suspended. It is not read: `has_public_discipline` stays null (no discipline line is shown) and the status carries the fact. Revisit only if the Division starts filling it.
- Blank issue date 31 rows; blank expiration date 10,331 rows (stored as null). Longest values: license number 15, license type 57, profession 30, status 27; all fit the columns.
- Number shapes for medical and nursing rows: `C1-0024514` style (letter, digit, dash, 7 digits) on 109,191 rows, two-letter prefix (`CS-0000648`) on 13,621, three-letter on 1,404.

## Linking
NPPES writes Delaware numbers in the same shape (`C5-0011425`, `L1-0044333`), so the general normalization rule applies and no Delaware-specific key was added. Check against the NPPES public API (version 2.1, state DE; physicians, registered nurses, nurse practitioners, physical therapists and pharmacists; 760 distinct license strings): **721 match the loaded file (95%)**. The unmatched strings are mostly numbers written with a different prefix (`Ji-0001072`, `A1-003407`), bare digits (`1732`, `0013203`) and placeholders (`0000000000`). The sample is the first 200 API results per specialty, not a random sample, so treat 95% as a rough figure; the 50%-sample measurement used for Washington needs a full NPPES load.

## Limits shown on the site
Matched by state and license number, never by name. A number the file does not hold is shown as "not found", which does not mean invalid.
