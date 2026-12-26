import { SOURCES, type SourceInfo } from './sources'

/** Shown at the top of each legal page. Change it whenever the text of a legal page changes. */
export const LEGAL_UPDATED = '2026-12-26'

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
  NppesPracticeLocation: {
    match: NPI,
    correct: 'The provider updates their own record in NPPES.',
    correctUrl: 'https://nppes.cms.hhs.gov/',
  },
  NppesOtherName: {
    match: NPI,
    correct: 'The provider updates their own record in NPPES.',
    correctUrl: 'https://nppes.cms.hhs.gov/',
  },
  NppesEndpoint: {
    match: NPI,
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
  GsaSamExclusions: {
    match: 'Exact NPI only. An entry with no NPI is never linked to anyone, and no entry is matched by name. The extract sometimes carries an NPI that belongs to someone other than the excluded person.',
    correct: 'With SAM.gov (GSA), which keeps the list, or with the agency that excluded the entry.',
    correctUrl: 'https://sam.gov/search/?index=ex',
  },
  StateMedicaidExclusion: {
    match: 'Exact NPI only. An entry with no NPI, or with a value that is not a ten digit NPI, is never linked to anyone, and no entry is matched by name.',
    correct: 'With the state Medicaid agency that publishes the list.',
  },
  CmsPublicEnrollment: {
    match: NPI,
    correct: 'Through the provider’s Medicare enrollment record (PECOS).',
    correctUrl: 'https://pecos.cms.hhs.gov/',
  },
  CmsPpefReassignment: {
    match: 'Exact enrollment ID, tied to an NPI through the Medicare enrollment file. Never matched by name. A reassignment says where a clinician bills Medicare, not who employs them.',
    correct: 'Through the provider’s Medicare enrollment record (PECOS).',
    correctUrl: 'https://pecos.cms.hhs.gov/',
  },
  CmsPpefPracticeLocation: {
    match: 'Exact enrollment ID, tied to an NPI through the Medicare enrollment file. Never matched by name.',
    correct: 'Through the provider’s Medicare enrollment record (PECOS).',
    correctUrl: 'https://pecos.cms.hhs.gov/',
  },
  CmsPpefSecondarySpecialty: {
    match: 'Exact enrollment ID, tied to an NPI through the Medicare enrollment file. Never matched by name.',
    correct: 'Through the provider’s Medicare enrollment record (PECOS).',
    correctUrl: 'https://pecos.cms.hhs.gov/',
  },
  CmsPpefAdditionalNpi: {
    match: 'Exact enrollment ID, tied to an NPI through the Medicare enrollment file. Never matched by name.',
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
  CmsOtpProviders: {
    match: NPI,
    correct: 'With CMS, through the program’s Medicare enrollment record (PECOS).',
    correctUrl: 'https://pecos.cms.hhs.gov/',
  },
  CmsMipsClinician: {
    match: NPI,
    correct: 'With CMS, through the Quality Payment Program (QPP) help desk, which publishes the scores.',
    correctUrl: 'https://qpp.cms.gov/',
  },
  CmsRevoked: {
    match: NPI,
    correct: 'With CMS or the provider’s Medicare Administrative Contractor, which issue revocations.',
  },
  CmsPendingPhysician: {
    match: NPI,
    correct: 'Through the provider’s Medicare enrollment record (PECOS), which CMS publishes this file from.',
    correctUrl: 'https://pecos.cms.hhs.gov/',
  },
  CmsPendingNonPhysician: {
    match: NPI,
    correct: 'Through the provider’s Medicare enrollment record (PECOS), which CMS publishes this file from.',
    correctUrl: 'https://pecos.cms.hhs.gov/',
  },
  CmsRevalidationDue: {
    match: NPI,
    correct: 'Through the provider’s Medicare enrollment record (PECOS), or with the provider’s Medicare Administrative Contractor.',
    correctUrl: 'https://pecos.cms.hhs.gov/',
  },
  CmsDmeSuppliers: {
    match: 'Not tied to a person or an NPI. A supplier location is a lookup of its own.',
    correct: 'With CMS, through the Provider Data Catalog.',
    correctUrl: 'https://data.cms.gov/provider-data/',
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
  CmsPhysicianFeeSchedule: {
    match: 'Not tied to a person. A rate is for a code in a payment locality; a provider\u2019s practice ZIP code is linked to a county, and the county to its locality. It is Medicare\u2019s allowed amount, not the provider\u2019s charge.',
    correct: 'With CMS, which publishes the fee schedule.',
    correctUrl: 'https://www.cms.gov/medicare/payment/fee-schedules/physician',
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
  HrsaHealthCenterSites: {
    match: 'A count of sites within 10 miles of the center of the practice ZIP code, in a straight line. No provider is linked to any site.',
    correct: 'With HRSA, through the health center or the state Primary Care Office.',
    correctUrl: 'https://data.hrsa.gov/',
  },
  CmsFacilityEnrollment: {
    match: 'Exact CMS Certification Number only: a facility page shows the enrollment that lists the same CCN. The organization\u2019s NPI links to its provider profile when that NPI is loaded. Never matched by name.',
    correct: 'With CMS, through the facility\u2019s Medicare enrollment record (PECOS).',
    correctUrl: 'https://pecos.cms.hhs.gov/',
  },
  CmsFacilityOwners: {
    match: 'By the enrollment ID in the CMS file, and between facilities by the owner\u2019s PAC ID. Owner addresses are never imported or shown, and an owner is never linked to a provider profile.',
    correct: 'With CMS, through the facility\u2019s Medicare enrollment record (PECOS), which lists its owners.',
    correctUrl: 'https://pecos.cms.hhs.gov/',
  },
  CmsHospitalCostReport: {
    match: 'Exact CMS Certification Number only: a facility page shows the report that lists the same CCN. The hospital\u2019s name and address in the file are never read. Never matched by name.',
    correct: 'With the hospital, which files the cost report with its Medicare Administrative Contractor, or with CMS.',
    correctUrl: 'https://data.cms.gov/provider-compliance/cost-report/hospital-provider-cost-report',
  },
  CmsPbjNurseStaffing: {
    match: 'Exact CMS Certification Number only: a facility page shows the staffing that lists the same CCN. Only quarterly totals are kept, never the daily rows, and no employee is named in the file.',
    correct: 'With the nursing home, which submits its payroll data to CMS, or with CMS.',
    correctUrl: 'https://data.cms.gov/quality-of-care/payroll-based-journal-daily-nurse-staffing',
  },
  CmsNursingHomeProviderInfo: {
    match: 'Exact CMS Certification Number only: a facility page shows the Care Compare row that lists the same CCN. The home\u2019s name, address, inspection results and fines are never read.',
    correct: 'With CMS, through Care Compare, or with the nursing home.',
    correctUrl: 'https://www.medicare.gov/care-compare/',
  },
  Hrsa340B: {
    match: 'Exact CMS Certification Number only: a hospital page shows a 340B entity that lists the same CCN. Never matched by name, and never tied to a provider.',
    correct: 'With HRSA, through the 340B OPAIS registration of the entity.',
    correctUrl: 'https://340bopais.hrsa.gov/',
  },
  VaFacilities: {
    match: 'Not tied to a person. A practice ZIP code is compared with the VA facility coordinates to count facilities within 25 miles.',
    correct: 'With the Department of Veterans Affairs.',
    correctUrl: 'https://www.va.gov/find-locations/',
  },
  CensusAcs: {
    match: 'Not tied to a person. A practice ZIP code is linked to a county, and the county to its Census figures.',
    correct: 'With the US Census Bureau.',
    correctUrl: 'https://www.census.gov/programs-surveys/acs',
  },
  CensusCbsaDelineation: {
    match: 'Not tied to a person. A county is linked to the metro area it belongs to.',
    correct: 'With the US Census Bureau and the Office of Management and Budget.',
    correctUrl: 'https://www.census.gov/programs-surveys/metro-micro.html',
  },
  BlsOews: {
    match: 'Not tied to a person. A wage is for an occupation in a metro area, matched from a provider’s specialty. It is not that provider’s pay.',
    correct: 'With the US Bureau of Labor Statistics.',
    correctUrl: 'https://www.bls.gov/oes/',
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
  StateBoardWa: {
    match: 'Exact license: the profession code and the 8 digits of the license a provider lists in NPPES, in the Department’s old or new number format, are looked up in the Department’s file. Never by name. A number listed without a profession code is not matched.',
    correct: 'With the Washington State Department of Health.',
    correctUrl: 'https://doh.wa.gov/licenses-permits-and-certificates',
  },
  StateBoardDe: {
    match: 'Exact license number and state: the license a provider lists in NPPES is looked up in the Division’s file. Never by name.',
    correct: 'With the Delaware Division of Professional Regulation.',
    correctUrl: 'https://dpr.delaware.gov/',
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
