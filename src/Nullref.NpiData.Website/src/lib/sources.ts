import type { HealthSource, ImportRun } from './api'
import { realDate } from './format'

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
    kind: 'NppesPracticeLocation',
    name: 'NPPES practice locations',
    publisher: 'CMS',
    cadence: 'Monthly full file, weekly updates',
    coverage: 'Secondary practice locations a provider lists beyond the main address. Self-reported, and not every provider lists any.',
  },
  {
    kind: 'NppesOtherName',
    name: 'NPPES other names',
    publisher: 'CMS',
    cadence: 'Monthly full file, weekly updates',
    coverage: 'Additional names of organizations (doing business as, former legal business name). People’s former names are in the main NPPES file.',
  },
  {
    kind: 'NppesEndpoint',
    name: 'NPPES endpoints',
    publisher: 'CMS',
    cadence: 'Monthly full file, weekly updates',
    coverage: 'Electronic addresses (such as Direct messaging or FHIR) providers chose to publish. Shown as written, never tested.',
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
    kind: 'GsaSamExclusions',
    name: 'SAM.gov Exclusions public extract',
    publisher: 'General Services Administration (SAM.gov)',
    cadence: 'Daily',
    coverage: 'Matched by exact NPI only, and the extract carries an NPI on about one entry in nine, so not being shown here does not mean not on SAM.gov.',
  },
  {
    kind: 'StateMedicaidExclusion',
    name: 'State Medicaid exclusion lists',
    publisher: 'State Medicaid agencies (Arizona, Iowa, Maryland, Massachusetts, New York so far)',
    cadence: 'Monthly or as each state updates',
    coverage: 'Only the states named here are loaded, matched by exact NPI only. Most lists carry an NPI for some entries only, so not being shown does not mean not on a state list.',
  },
  {
    kind: 'CmsPublicEnrollment',
    name: 'Medicare Public Provider Enrollment',
    publisher: 'CMS',
    cadence: 'Monthly',
    coverage: 'Medicare enrollment by state. Not being listed does not mean not enrolled.',
  },
  {
    kind: 'CmsPpefReassignment',
    name: 'Medicare reassignments of benefits (PPEF)',
    publisher: 'CMS',
    cadence: 'Quarterly',
    coverage: 'Which enrolled clinicians reassign their Medicare payments to which organization. It says where a clinician bills, not who employs them.',
  },
  {
    kind: 'CmsPpefPracticeLocation',
    name: 'Medicare enrollment practice locations (PPEF)',
    publisher: 'CMS',
    cadence: 'Quarterly',
    coverage: 'City, state and ZIP code of each Medicare enrollment’s practice locations. No street address is published.',
  },
  {
    kind: 'CmsPpefSecondarySpecialty',
    name: 'Medicare secondary specialties (PPEF)',
    publisher: 'CMS',
    cadence: 'Quarterly',
    coverage: 'Further Medicare provider types of each enrollment, beyond the primary one.',
  },
  {
    kind: 'CmsPpefAdditionalNpi',
    name: 'Medicare additional NPIs (PPEF)',
    publisher: 'CMS',
    cadence: 'Quarterly',
    coverage: 'Further NPIs an enrollment bills under.',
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
    kind: 'CmsOtpProviders',
    name: 'Opioid Treatment Program Providers',
    publisher: 'CMS',
    cadence: 'Weekly',
    coverage: 'Programs enrolled in Medicare, by NPI. A program not in the file has no data here, which is not a statement that it is not a program.',
  },
  {
    kind: 'CmsMipsClinician',
    name: 'Clinician MIPS performance (public reporting)',
    publisher: 'CMS',
    cadence: 'Yearly',
    coverage: 'Final and category scores of the latest performance year, per reporting source. A clinician not in the file has no data here. A score is not a full measure of quality.',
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
    kind: 'CmsPhysicianFeeSchedule',
    name: 'Medicare Physician Fee Schedule',
    publisher: 'CMS',
    cadence: 'Yearly, with quarterly updates from CMS',
    coverage: 'What Medicare allows for a service in each payment locality, computed from CMS\u2019s relative values and locality factors. Not what a provider charges and not what a patient owes. Descriptions of procedure codes belong to the American Medical Association and are not included.',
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
    kind: 'HrsaHealthCenterSites',
    name: 'Health Center Service Delivery and Look-Alike Sites',
    publisher: 'HRSA',
    cadence: 'Weekly',
    coverage: 'Where the sites are, not who works at them. Counted within 10 miles of the center of a practice ZIP code.',
  },
  {
    kind: 'CmsFacilityEnrollment',
    name: 'Medicare facility enrollments (hospital, nursing home, home health, hospice, rural health clinic, health center)',
    publisher: 'CMS',
    cadence: 'Quarterly or more often',
    coverage: 'The organization, NPI, PAC ID and CCN of each Medicare-enrolled facility, one file per type. A facility not in the file has no data here.',
  },
  {
    kind: 'CmsFacilityOwners',
    name: 'Medicare facility owners (All Owners files)',
    publisher: 'CMS',
    cadence: 'Quarterly or more often',
    coverage: 'Owners, officers, directors and managers CMS lists for each enrollment, with the role and, for ownership interests, a percentage. A role is not always an ownership stake, owner addresses are not shown, and CMS publishes some owners without a name.',
  },
  {
    kind: 'CmsHospitalCostReport',
    name: 'Hospital cost reports',
    publisher: 'CMS',
    cadence: 'Yearly',
    coverage: 'One report per hospital from the latest fiscal year in the yearly file: beds, employees, salaries, contract labor, revenue, costs and net income as the hospital reported them. Self-reported, and the fiscal year differs between hospitals.',
  },
  {
    kind: 'CmsPbjNurseStaffing',
    name: 'Nursing home nurse staffing (Payroll Based Journal)',
    publisher: 'CMS',
    cadence: 'Quarterly',
    coverage: 'Nurse hours each nursing home reported from payroll, summed per quarter: average residents, registered nurse, practical nurse and aide hours, and how many came from contract staff. The latest four quarters are kept.',
  },
  {
    kind: 'CmsNursingHomeProviderInfo',
    name: 'Nursing home ratings and turnover (Care Compare)',
    publisher: 'CMS',
    cadence: 'Monthly',
    coverage: 'Ownership type, certified beds, chain, overall and staffing star ratings, reported nurse hours per resident per day and nursing turnover for each Medicare and Medicaid nursing home. Star ratings are CMS\u2019s and partly self-reported.',
  },
  {
    kind: 'Hrsa340B',
    name: '340B Drug Pricing Program covered entities',
    publisher: 'HRSA Office of Pharmacy Affairs',
    cadence: 'Quarterly',
    coverage: 'Which entities HRSA lists as covered entities. Listing says nothing about quality or about any provider. The export has no map coordinates, so the map places an entity at the center of its ZIP code.',
  },
  {
    kind: 'VaFacilities',
    name: 'VA health facilities',
    publisher: 'US Department of Veterans Affairs (Lighthouse Facilities API)',
    cadence: 'Monthly',
    coverage: 'VA medical centers and clinics with the address VA publishes. A separate lookup: VA facilities are not linked to providers in the NPI registry.',
  },
  {
    kind: 'CensusAcs',
    name: 'American Community Survey, 5-year estimates',
    publisher: 'US Census Bureau',
    cadence: 'Yearly',
    coverage: 'County population, age, income, insurance, disability and language, as survey estimates with a margin of error. Describes the county, never a provider.',
  },
  {
    kind: 'CensusCbsaDelineation',
    name: 'Metropolitan and micropolitan area delineation',
    publisher: 'US Census Bureau (OMB)',
    cadence: 'When OMB revises the areas',
    coverage: 'Which metro or micro area a county belongs to. A rural county may belong to none.',
  },
  {
    kind: 'BlsOews',
    name: 'Occupational Employment and Wage Statistics',
    publisher: 'US Bureau of Labor Statistics',
    cadence: 'Yearly',
    coverage: 'Wages by occupation and metro area, for all workers in the occupation. It is not what any provider earns, and a figure BLS withholds is left blank.',
  },
  {
    kind: 'CmsPendingPhysician',
    name: 'Pending Initial Logging and Tracking: Physicians',
    publisher: 'CMS',
    cadence: 'Twice a week',
    coverage: 'Providers whose initial Medicare enrollment application is pending. The file gives no date or outcome, and a provider leaves it when the application is finished.',
  },
  {
    kind: 'CmsPendingNonPhysician',
    name: 'Pending Initial Logging and Tracking: Non-Physicians',
    publisher: 'CMS',
    cadence: 'Twice a week',
    coverage: 'Non-physician practitioners and suppliers whose initial Medicare enrollment application is pending. No date or outcome.',
  },
  {
    kind: 'CmsRevalidationDue',
    name: 'Revalidation Due Date List',
    publisher: 'CMS',
    cadence: 'Monthly',
    coverage: 'CMS publishes a due date for only about one enrollment in ten, and dates already past are not shown here: the file does not say whether the enrollment was revalidated since.',
  },
  {
    kind: 'CmsDmeSuppliers',
    name: 'Medical Equipment Suppliers',
    publisher: 'CMS',
    cadence: 'Loaded monthly; CMS states no schedule',
    coverage: 'Equipment suppliers that accept Medicare, by location. The file has no NPI, so a supplier is never linked to a provider.',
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
    kind: 'StateBoardWa',
    name: 'Washington Health Care Provider Credential Data',
    publisher: 'Washington State Department of Health',
    cadence: 'Daily at the Department, loaded monthly',
    coverage: 'Matched by license number, not NPI. Washington licenses only: nurses, therapists, counselors and other health professions. Names and birth years in the file are never loaded.',
  },
  {
    kind: 'StateBoardDe',
    name: 'Delaware Professional and Occupational Licensing',
    publisher: 'Delaware Division of Professional Regulation',
    cadence: 'Daily at the Division, loaded monthly',
    coverage: 'Matched by license number, not NPI. Delaware licenses only: physicians, nurses and other health professions. Names and addresses in the file are never loaded.',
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
    kinds: ['NppesFull', 'NppesPracticeLocation', 'NppesOtherName', 'NppesEndpoint'],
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
    value: 'A clear notice when a provider is on the federal exclusion lists (HHS-OIG and SAM.gov), plus the state board\u2019s own license status and expiry for Texas, California and Washington.',
    from: 'HHS Office of Inspector General, SAM.gov, Texas Medical Board, California DCA, Washington DOH',
    updated: 'Monthly',
    kinds: ['OigLeie', 'GsaSamExclusions', 'StateMedicaidExclusion', 'StateBoardTx', 'StateBoardCa', 'StateBoardWa', 'StateBoardDe'],
  },
  {
    title: 'Medicare status and activity',
    value: 'Whether a provider is enrolled in Medicare, has an enrollment application pending, can order and refer, opted out or was revoked, when revalidation is due, and what they bill most often.',
    from: 'CMS Medicare enrollment, utilization and Part D files',
    updated: 'Enrollment monthly, activity yearly',
    kinds: ['CmsPublicEnrollment', 'CmsPpefReassignment', 'CmsPpefPracticeLocation', 'CmsPpefSecondarySpecialty', 'CmsPpefAdditionalNpi', 'CmsOrderReferring', 'CmsOptOut', 'CmsOtpProviders', 'CmsMipsClinician', 'CmsRevoked', 'CmsPendingPhysician', 'CmsPendingNonPhysician', 'CmsRevalidationDue', 'CmsUtilizationByProvider', 'CmsUtilizationByService', 'CmsPartDByProvider'],
  },
  {
    title: 'Distance and shortage areas',
    value: 'Find providers within a radius of any ZIP code, and see whether a practice is in a county with a primary care, mental health or dental shortage designation. The shortage map adds medically underserved areas, county by county.',
    from: 'Nullref Geolocation, US Census Bureau, HRSA',
    updated: 'New ZIP codes after each registry load, shortage and underserved areas weekly',
    kinds: ['NullrefGeolocation', 'CensusZctaCounty', 'HrsaHpsa', 'HrsaMuaP', 'HrsaHealthCenterSites'],
  },
  {
    title: 'Medicare prices',
    value: 'What Medicare allows for a service in every payment locality and county, for office and facility settings, next to the previous year. The same rate appears beside a provider\u2019s most frequent services.',
    from: 'CMS Physician Fee Schedule',
    updated: 'Yearly',
    kinds: ['CmsPhysicianFeeSchedule'],
  },
  {
    title: 'Facility enrollment and ownership',
    value: 'Who CMS lists as owner, officer, director or manager of a hospital, and the other facilities that list the same owner. The same enrollment files cover nursing homes, home health agencies, hospices, rural health clinics and health centers, for facilities as they are added.',
    from: 'CMS Medicare facility enrollment and All Owners files (PECOS)',
    updated: 'Quarterly',
    kinds: ['CmsFacilityEnrollment', 'CmsFacilityOwners'],
  },
  {
    title: 'Staffing and finances',
    value: 'What a hospital reports to CMS about its beds, employees, salaries, contract labor, revenue and costs, and what a nursing home reports about its nurse hours, contract staff, star ratings and turnover. Shown on the facility page next to the ownership.',
    from: 'CMS hospital cost reports, Payroll Based Journal and Care Compare',
    updated: 'Hospital yearly, nursing homes quarterly or monthly',
    kinds: ['CmsHospitalCostReport', 'CmsPbjNurseStaffing', 'CmsNursingHomeProviderInfo'],
  },
  {
    title: '340B and VA facilities',
    value: 'Whether a hospital is listed as a 340B covered entity, a lookup of VA medical centers and clinics, and optional map layers for both. The provider page counts the VA facilities within 25 miles of a practice.',
    from: 'HRSA, US Department of Veterans Affairs',
    updated: '340B quarterly, VA monthly',
    kinds: ['Hrsa340B', 'VaFacilities'],
  },
  {
    title: 'Area context',
    value: 'The county around a practice: population, how many providers in the same field per 100,000 people compared with the state, and the median wage for the occupation in the metro area. A fact about the place, not the provider.',
    from: 'US Census Bureau, US Bureau of Labor Statistics, the NPPES registry',
    updated: 'Census and wages yearly, provider counts after each registry load',
    kinds: ['CensusAcs', 'CensusCbsaDelineation', 'BlsOews'],
  },
  {
    title: 'Equipment suppliers',
    value: 'Medicare equipment suppliers by location, state and the kinds of equipment they carry. A separate lookup: the CMS file has no NPI, so suppliers are not part of a provider\u2019s record.',
    from: 'CMS Medical Equipment Suppliers',
    updated: 'Monthly',
    kinds: ['CmsDmeSuppliers'],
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
    const asOf = realDate(run?.sourceAsOfDate) ?? realDate(run?.finishedTimestamp) ?? realDate(run?.startedTimestamp) ?? ''
    const stale = health?.some((h) => h.fileKind === info.kind && h.state === 'Stale') ?? false
    return { ...info, asOf, loaded: !!run, stale }
  })
}
