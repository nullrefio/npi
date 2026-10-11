import { SOURCES, type SourceInfo } from './sources'

/** Shown at the top of each legal page. Change it whenever the text of a legal page changes. */
export const LEGAL_UPDATED = '2026-10-11'

/** The operator's public site. Always shown; it is the contact route when no address is configured. */
export const CONTACT_URL = 'https://nullref.io'

/** An address for removal requests, set at build time with VITE_CONTACT_EMAIL. Empty means none is published yet. */
export const CONTACT_EMAIL: string = ((import.meta.env?.VITE_CONTACT_EMAIL as string | undefined) ?? '').trim()

export interface SourceLegalNote {
  /** How a record of this source is tied to a provider. Never by name. */
  match: string
  /** Where a correction is made. We do not change source data. */
  correct: string
  correctUrl?: string
}

const NPI = 'Exact NPI match.'

/** Per source: how it is matched and where to get a record corrected (plan W2.1). Keyed by the API's source name. */
export const SOURCE_LEGAL_NOTES: Record<string, SourceLegalNote> = {
  NppesFull: {
    match: 'This is the registry itself: one row per NPI.',
    correct: 'The provider updates their own record in NPPES.',
    correctUrl: 'https://nppes.cms.hhs.gov/',
  },
  CmsClinicians: {
    match: NPI,
    correct: 'Through the provider’s Medicare enrollment record (PECOS), which CMS publishes this file from.',
    correctUrl: 'https://pecos.cms.hhs.gov/',
  },
  CmsFacilityAffiliation: {
    match: `${NPI} The facility is linked by its CMS Certification Number.`,
    correct: 'Through the provider’s Medicare enrollment record (PECOS).',
    correctUrl: 'https://pecos.cms.hhs.gov/',
  },
  CmsFacility: {
    match: 'Not tied to a person. A hospital is linked to a provider only through a facility affiliation.',
    correct: 'With CMS, through the Provider Data Catalog.',
    correctUrl: 'https://data.cms.gov/provider-data/',
  },
  OigLeie: {
    match: 'Exact NPI only. An entry with no NPI is never linked to anyone, and no entry is matched by name.',
    correct: 'With the HHS Office of Inspector General, which keeps the list.',
    correctUrl: 'https://oig.hhs.gov/exclusions/',
  },
  CmsPublicEnrollment: {
    match: NPI,
    correct: 'Through the provider’s Medicare enrollment record (PECOS).',
    correctUrl: 'https://pecos.cms.hhs.gov/',
  },
  CmsOrderReferring: {
    match: NPI,
    correct: 'Through the provider’s Medicare enrollment record (PECOS).',
    correctUrl: 'https://pecos.cms.hhs.gov/',
  },
  CmsOptOut: {
    match: NPI,
    correct: 'With the provider’s Medicare Administrative Contractor, which holds the opt-out affidavit.',
  },
  CmsRevoked: {
    match: NPI,
    correct: 'With CMS or the provider’s Medicare Administrative Contractor, which issue revocations.',
  },
  CmsUtilizationByProvider: {
    match: NPI,
    correct: 'CMS publishes these totals from Medicare claims. Questions go to CMS.',
    correctUrl: 'https://data.cms.gov/',
  },
  CmsUtilizationByService: {
    match: NPI,
    correct: 'CMS publishes these totals from Medicare claims. Questions go to CMS.',
    correctUrl: 'https://data.cms.gov/',
  },
  CmsPartDByProvider: {
    match: NPI,
    correct: 'CMS publishes these totals from Medicare Part D claims. Questions go to CMS.',
    correctUrl: 'https://data.cms.gov/',
  },
  CmsOpenPayments: {
    match: NPI,
    correct: 'A provider disputes a payment record in the CMS Open Payments system, within the review period CMS sets.',
    correctUrl: 'https://www.cms.gov/priorities/key-initiatives/open-payments',
  },
  NullrefGeolocation: {
    match: 'Not tied to a person. A practice ZIP code is looked up for its center point, used for distance search.',
    correct: 'Not about a person. Report a wrong ZIP location to us.',
  },
  CensusZctaCounty: {
    match: 'Not tied to a person. A practice ZIP code is linked to the county holding most of it.',
    correct: 'With the US Census Bureau.',
    correctUrl: 'https://www.census.gov/',
  },
  HrsaHpsa: {
    match: 'County-level area link: a provider’s practice ZIP code is linked to a county, and the county to the designations covering it. A designation can cover only part of a county.',
    correct: 'With HRSA or the state Primary Care Office, which maintain designations.',
    correctUrl: 'https://data.hrsa.gov/',
  },
  HrsaMuaP: {
    match: 'County-level area link, as for shortage areas. A designation can cover one population group or part of a county.',
    correct: 'With HRSA or the state Primary Care Office, which maintain designations.',
    correctUrl: 'https://data.hrsa.gov/',
  },
  StateBoardTx: {
    match: 'Exact license number and state: the license a provider lists in NPPES is looked up in the board’s file. Never by name.',
    correct: 'With the Texas Medical Board.',
    correctUrl: 'https://www.tmb.state.tx.us/',
  },
  StateBoardCa: {
    match: 'Exact license number and state: the license a provider lists in NPPES is looked up in the board’s file. Never by name.',
    correct: 'With the California Department of Consumer Affairs.',
    correctUrl: 'https://www.dca.ca.gov/',
  },
}

const FALLBACK: SourceLegalNote = {
  match: 'See the source description on the About page.',
  correct: 'With the source’s publisher.',
}

export interface DisclaimerRow {
  source: SourceInfo
  note: SourceLegalNote
}

/** Every source the site shows, with its legal note. A source with no note falls back to a generic one. */
export function disclaimerRows(): DisclaimerRow[] {
  return SOURCES.map((source) => ({ source, note: SOURCE_LEGAL_NOTES[source.kind] ?? FALLBACK }))
}
