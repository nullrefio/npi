import type { HealthSource, ImportRun } from './api'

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
    coverage: 'Clinicians who bill Medicare. A provider the file does not list may still practice.',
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
    coverage: 'Medicare enrollment by state. Not being listed does not mean not enrolled.',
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
    coverage: 'The center of a ZIP code, so distances are approximate.',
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
    kind: 'HrsaMuaP',
    name: 'Medically Underserved Areas and Populations',
    publisher: 'HRSA',
    cadence: 'Weekly',
    coverage: 'County level and approximate: many designations cover only part of a county or one population group.',
  },
  {
    kind: 'StateBoardTx',
    name: 'Texas Medical Board license data',
    publisher: 'Texas Medical Board',
    cadence: 'Daily at the board, loaded monthly',
    coverage: 'Matched by license number, not NPI. Texas licenses only.',
  },
  {
    kind: 'StateBoardCa',
    name: 'California Department of Consumer Affairs license data',
    publisher: 'California Department of Consumer Affairs',
    cadence: 'Monthly',
    coverage: 'Matched by license number, not NPI. California licenses only.',
  },
  {
    kind: 'CmsOpenPayments',
    name: 'Open Payments',
    publisher: 'CMS',
    cadence: 'Yearly',
    coverage: 'Totals only, by category. Reporting is required by law; a payment is not evidence of wrongdoing.',
  },
]

/** One card on the home page: what a family of sources adds to a profile, in plain words. `kinds` are `SOURCES` kinds (a test keeps them in step). */
export interface DataGroup {
  title: string
  /** The value to the person looking: what question this data answers. */
  value: string
  /** Who publishes it, short. */
  from: string
  /** How it stays current, short. */
  updated: string
  kinds: string[]
}

export const DATA_GROUPS: DataGroup[] = [
  {
    title: 'Identity and practice',
    value: 'The registry itself: name, credentials, specialties, practice and mailing address, phone and state license numbers for every NPI.',
    from: 'CMS NPPES registry, NUCC specialty codes',
    updated: 'Weekly updates, monthly full file',
    kinds: ['NppesFull'],
  },
  {
    title: 'Training and affiliations',
    value: 'Where a clinician went to medical school and graduated, which group practices they belong to, and which hospitals they are affiliated with.',
    from: 'CMS Doctors and Clinicians, Facility Affiliation, Hospital General Information',
    updated: 'Monthly (hospitals quarterly)',
    kinds: ['CmsClinicians', 'CmsFacilityAffiliation', 'CmsFacility'],
  },
  {
    title: 'Exclusions and licenses',
    value: 'A clear notice when a provider is on the federal exclusion list, plus the state board\u2019s own license status and expiry for Texas and California.',
    from: 'HHS Office of Inspector General, Texas Medical Board, California DCA',
    updated: 'Monthly',
    kinds: ['OigLeie', 'StateBoardTx', 'StateBoardCa'],
  },
  {
    title: 'Medicare status and activity',
    value: 'Whether a provider is enrolled in Medicare, can order and refer, opted out or was revoked, and what they bill most often.',
    from: 'CMS Medicare enrollment, utilization and Part D files',
    updated: 'Enrollment monthly, activity yearly',
    kinds: ['CmsPublicEnrollment', 'CmsOrderReferring', 'CmsOptOut', 'CmsRevoked', 'CmsUtilizationByProvider', 'CmsUtilizationByService', 'CmsPartDByProvider'],
  },
  {
    title: 'Distance and shortage areas',
    value: 'Find providers within a radius of any ZIP code, and see whether a practice is in a county with a primary care, mental health or dental shortage designation. The shortage map adds medically underserved areas, county by county.',
    from: 'Nullref Geolocation, US Census Bureau, HRSA',
    updated: 'New ZIP codes after each registry load, shortage and underserved areas weekly',
    kinds: ['NullrefGeolocation', 'CensusZctaCounty', 'HrsaHpsa', 'HrsaMuaP'],
  },
  {
    title: 'Industry payments',
    value: 'Totals a provider was reported to receive from drug and device companies, by category. Shown collapsed and neutral: a payment is not evidence of wrongdoing.',
    from: 'CMS Open Payments',
    updated: 'Yearly',
    kinds: ['CmsOpenPayments'],
  },
]

export interface SourceRow extends SourceInfo {
  /** The date the publisher states, else the day we loaded it; empty when never loaded. */
  asOf: string
  loaded: boolean
  /** True only when the health check monitors this source and says it is older than its refresh cadence. Never true for an unmonitored source. */
  stale: boolean
}

/**
 * Joins the static descriptions with the last successful load of each source (`GET import-run/sources`) and the health check's
 * stale flag (`GET health`). A source that never loaded has no date, never a guess; one the health check does not monitor is
 * never marked stale.
 */
export function sourceRows(runs: readonly ImportRun[] | undefined, health?: readonly HealthSource[]): SourceRow[] {
  return SOURCES.map((info) => {
    const run = runs?.find((r) => r.fileKind === info.kind)
    const asOf = run?.sourceAsOfDate ?? run?.finishedTimestamp ?? run?.startedTimestamp ?? ''
    const stale = health?.some((h) => h.fileKind === info.kind && h.state === 'Stale') ?? false
    return { ...info, asOf, loaded: !!run, stale }
  })
}
