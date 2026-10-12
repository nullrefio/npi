# State board survey (plan X5.3)

Running list of which state licensing boards are loaded into `state_license`. Criteria to accept a state (plan X5.3): free bulk download, license number and status in the file, terms allow republication, no sign-in. **Only the four states below have been looked at.** Every other state is **not surveyed**, which is not the same as "has no list".

| State | Board / publisher | Kind | Status | Notes |
|---|---|---|---|---|
| TX | Texas Medical Board public license file | `StateBoardTx` 18 | Loaded (physicians only) | CSV; discipline flag and text mapped; names unreachable. |
| CA | California DCA license file | `StateBoardCa` 19 | Loaded | CSV; discipline flag; names unreachable. |
| WA | Washington State Department of Health, "Health Care Provider Credential Data" (data.wa.gov `qxh8-f4bd`) | `StateBoardWa` 28 | Loaded (2,459,900 rows) | Covers nurses, therapists, counselors and many registrations. No NPI column. Linked by profession code plus 8 digits (`docs/profile-state-board-wa.md`). `BirthYear` is never mapped although 1,723 rows still carry one. Status values stored as written (32 values). |
| FL | Florida DOH MQA licensee data download | `StateBoardFl` 27 (held, unused) | **Not loaded** | The download needs a sign-in (302 to a login; 403 from floridahealth.gov). Not worked around. Needs a decision from the owner: an MQA account and a hand-dropped file, or no Florida. |
| all others | | | Not surveyed | |

## Deviations from the plan (do not fix back)
- `state_license` has no `Profession`, `ProfessionCode` or `Npi` columns. The board's profession name is the existing `LicenseType`; WA's two-character profession code is part of the normalized key. No loaded board publishes an NPI, so an `Npi` column would be empty.
- No `LicenseStatus` filter. Boards use different status words (Active, Current, Expired, Retired Active, Active Not Renewable, With Restrictions...), and which of them count as "current" is a policy choice, not something the data decides. Status is shown as the board writes it.

## Adding a state
A `StateBoardXx` kind (next free number), a mapper class in `Import/Sources/StateBoardSource.cs`, a sample file, a license-number normalization rule in `NpiNormalization.LicenseNumberNormalized(state, number)` (checked against how NPPES writes that state's numbers), the board entry in the website's `BOARDS` and `legal.ts`, then a profile doc.
