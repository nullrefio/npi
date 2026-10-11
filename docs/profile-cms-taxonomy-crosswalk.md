# Profile: CMS Medicare Provider and Supplier Taxonomy Crosswalk (plan X3.1)

Profiled and **imported** on 2026-10-11 from `Medicare_Provider_and_Supplier_Taxonomy_Crosswalk_August_2026.csv` (data.cms.gov, dataset listed 2026-08-01), 66,849 bytes, into a scratch PostgreSQL through `import --Source=CmsTaxonomyCrosswalk`.

Header: `MEDICARE SPECIALTY CODE, MEDICARE PROVIDER/SUPPLIER TYPE DESCRIPTION, PROVIDER TAXONOMY CODE, "PROVIDER TAXONOMY DESCRIPTION:  TYPE, CLASSIFICATION, SPECIALIZATION"` (two spaces after the colon).

## Result
566 rows read, 557 stored, 0 rejected, 126 distinct Medicare specialty codes, 459 distinct taxonomy codes.

## Quirks of the real file (all handled)
- **46 specialty codes carry a footnote marker** such as `87[3]`, `A0[7]`, `B4[14]`. The marker is stripped (`footnote_stripped`).
- Taxonomy codes can be followed by spaces and non-breaking spaces (`207WX0009X` plus 10 NBSPs). Trimmed.
- **4 rows have no taxonomy** (a Medicare specialty with no NUCC equivalent). Skipped and counted (`no_taxonomy`); they are not stored, so "no taxonomy" cannot be told apart from "not in the file".
- A specialty and taxonomy pair can repeat with different Medicare type descriptions (`A0` Hospital-General and Hospital-Acute Care both map to `282N00000X`; 5 rows collapse). One is kept, the first by description.
- The plan's `MedicareSpecialtyCode` length of 2 is too short for the raw text; the column is 4 and the stored value is 2 characters after the footnote is stripped.

## Not done
- X3.2 (use): `ITaxonomyService.Resolve` returning Medicare codes, the DAC primary specialty mapping and the harmonized profile list. They need the PPEF specialty codes (X2, not built) to be useful.
- The plan's done-when (every PPEF provider type code in use maps or is listed unmapped) cannot be checked until X2 exists.
- Uniqueness of (taxonomy, specialty) is kept by the importer's merge; the composite index is not a unique index (the index attribute has no composite-unique form).
