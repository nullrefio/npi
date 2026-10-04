import type { ImportRun } from './api'

/** What the About page's sources table says about one data source. Cadence is how often the publisher refreshes it, and how often we plan to load it. */
export interface SourceInfo {
  /** The API's `ImportFileKindConstants` name, to find the last load. */
  kind: string
  name: string
  publisher: string
  cadence: string
  /** What the data can and cannot say, in plain words. */
  coverage: string
}

/** In the order the provider page shows them. */
export const SOURCES: SourceInfo[] = [
  {
    kind: 'NppesFull',
    name: 'NPPES registry',
    publisher: 'CMS',
    cadence: 'Monthly full file, weekly updates',
    coverage: 'Every NPI issued. Self-reported by providers, so it can be out of date.',
  },
  {
    kind: 'CmsClinicians',
    name: 'Doctors and Clinicians',
    publisher: 'CMS',
    cadence: 'Monthly',
    coverage: 'Clinicians who bill Medicare. A provider the file does not list may still practise.',
  },
  {
    kind: 'CmsFacilityAffiliation',
    name: 'Facility Affiliation',
    publisher: 'CMS',
    cadence: 'Monthly',
    coverage: 'Hospital and facility links for the clinicians above only.',
  },
  {
    kind: 'CmsFacility',
    name: 'Hospital General Information',
    publisher: 'CMS',
    cadence: 'Quarterly',
    coverage: 'Hospitals only: the lookup behind the affiliation numbers.',
  },
  {
    kind: 'OigLeie',
    name: 'List of Excluded Individuals and Entities',
    publisher: 'HHS Office of Inspector General',
    cadence: 'Monthly',
    coverage: 'Matched by exact NPI only. Entries without an NPI are not linked to anyone.',
  },
  {
    kind: 'CmsPublicEnrollment',
    name: 'Medicare Public Provider Enrollment',
    publisher: 'CMS',
    cadence: 'Monthly',
    coverage: 'Medicare enrolment by state. Not being listed does not mean not enrolled.',
  },
  {
    kind: 'CmsOrderReferring',
    name: 'Medicare Order and Referring',
    publisher: 'CMS',
    cadence: 'Monthly',
    coverage: 'Who may order and refer Medicare services.',
  },
  {
    kind: 'CmsOptOut',
    name: 'Medicare Opt Out Affidavits',
    publisher: 'CMS',
    cadence: 'Monthly',
    coverage: 'Providers who opted out of Medicare for a period.',
  },
  {
    kind: 'CmsRevoked',
    name: 'Medicare Revoked Providers',
    publisher: 'CMS',
    cadence: 'Monthly',
    coverage: 'Revocations as the file states them.',
  },
  {
    kind: 'CmsUtilizationByProvider',
    name: 'Medicare Physician and Other Practitioners: by Provider',
    publisher: 'CMS',
    cadence: 'Yearly',
    coverage: 'Medicare fee-for-service only. Counts under 11 are hidden. Not a measure of quality.',
  },
  {
    kind: 'CmsUtilizationByService',
    name: 'Medicare Physician and Other Practitioners: by Provider and Service',
    publisher: 'CMS',
    cadence: 'Yearly',
    coverage: 'The ten most frequent services per provider.',
  },
  {
    kind: 'CmsPartDByProvider',
    name: 'Medicare Part D Prescribers: by Provider',
    publisher: 'CMS',
    cadence: 'Yearly',
    coverage: 'Totals only. Medicare Part D only.',
  },
  {
    kind: 'NullrefGeolocation',
    name: 'ZIP code locations',
    publisher: 'Nullref Geolocation service',
    cadence: 'After each registry load, for new ZIP codes',
    coverage: 'The centre of a ZIP code, so distances are approximate.',
  },
  {
    kind: 'CensusZctaCounty',
    name: 'ZCTA to county relationship file',
    publisher: 'US Census Bureau',
    cadence: 'Each census vintage',
    coverage: 'The county holding most of a ZIP code. A ZIP code can cross county lines.',
  },
  {
    kind: 'HrsaHpsa',
    name: 'Health Professional Shortage Areas',
    publisher: 'HRSA',
    cadence: 'Weekly',
    coverage: 'County level and approximate: many designations cover only part of a county.',
  },
  {
    kind: 'StateBoardTx',
    name: 'Texas Medical Board licence data',
    publisher: 'Texas Medical Board',
    cadence: 'Daily at the board, loaded monthly',
    coverage: 'Matched by licence number, not NPI. Texas licences only.',
  },
  {
    kind: 'StateBoardCa',
    name: 'California Department of Consumer Affairs licence data',
    publisher: 'California Department of Consumer Affairs',
    cadence: 'Monthly',
    coverage: 'Matched by licence number, not NPI. California licences only.',
  },
  {
    kind: 'CmsOpenPayments',
    name: 'Open Payments',
    publisher: 'CMS',
    cadence: 'Yearly',
    coverage: 'Totals only, by category. Reporting is required by law; a payment is not evidence of wrongdoing.',
  },
]

export interface SourceRow extends SourceInfo {
  /** The date the publisher states, else the day we loaded it; empty when never loaded. */
  asOf: string
  loaded: boolean
}

/** Joins the static descriptions with the last successful load of each source (`GET import-run/sources`). A source that never loaded has no date, never a guess. */
export function sourceRows(runs: readonly ImportRun[] | undefined): SourceRow[] {
  return SOURCES.map((info) => {
    const run = runs?.find((r) => r.fileKind === info.kind)
    const asOf = run?.sourceAsOfDate ?? run?.finishedTimestamp ?? run?.startedTimestamp ?? ''
    return { ...info, asOf, loaded: !!run }
  })
}
