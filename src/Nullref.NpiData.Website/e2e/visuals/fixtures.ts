export const facility = {
  ccn: '110001', name: 'PEACHTREE GENERAL', facilityType: 'Hospital', hospitalType: 'Acute Care Hospitals', ownership: 'Voluntary non-profit - Private',
  addressLine1: '1 HOSPITAL WAY', city: 'ATLANTA', state: 'GA', postalCode: '30342', phone: '4045550200', overallStarRating: 4, affiliatedProviderCount: 3,
}
export const cmsRun = { importRunId: 'r2', fileName: 'dac.csv', fileKind: 'CmsClinicians', status: 'Succeeded', sourceAsOfDate: '2026-09-01', sourceDataYear: null, sourceUrl: 'https://data.cms.gov/provider-data/dataset/mj5m-pzi6' }
export const latestRun = {
  importRunId: 'r1', fileName: 'npidata.csv', status: 'Succeeded', startedTimestamp: '2026-10-03T08:00:00',
  finishedTimestamp: '2026-10-03T12:00:00', totalProviders: 9551447, individualCount: 7280346, organizationCount: 1927780,
}
export const page = (items: unknown[], totalPages = 1) => ({
  items, totalItems: items.length, pageNumber: 1, pageSize: 25, totalPages, sortableFields: ['LastName', 'PracticeCity'], isLastPage: true,
})
export const countySummary = { items: [
  { countyFips: '13121', layer: 'PrimaryCare', designationCount: 2, score: 17 },
  { countyFips: '48201', layer: 'PrimaryCare', designationCount: 1, score: null },
  { countyFips: '13121', layer: 'MedicallyUnderserved', designationCount: 1, score: 48.1 },
  { countyFips: '66010', layer: 'Dental', designationCount: 1, score: 12 },
] }
export const countyDetail = {
  countyFips: '13121', countyName: 'Fulton County', activeProviderCount: 1234,
  designations: [{ layer: 'PrimaryCare', designationId: '1139999991', name: 'Fulton County', designationType: 'Geographic', status: 'Designated', score: 17, isRural: false }],
  topSpecialties: [{ taxonomyCode: '207Q00000X', displayName: 'Family Medicine', providerCount: 99 }],
}
export const supplyGroups = { items: [{ name: 'Primary care' }, { name: 'Dentistry' }] }
export const countySupply = { items: [
  { countyFips: '13121', providerCount: 640, per100k: 60.0 },
  { countyFips: '48201', providerCount: 0, per100k: 0 },
  { countyFips: '01001', providerCount: 3, per100k: null },
] }
export const areaCounty = {
  countyFips: '13121', countyName: 'Fulton County',
  demographics: { surveyYear: 2023, population: 1066710, medianHouseholdIncome: 87000, percentUninsured: 11.2, percent65Plus: 12.4 },
  cbsa: { cbsaCode: '12060', cbsaTitle: 'Atlanta-Sandy Springs-Roswell, GA', metroType: 'Metro' },
  supply: [{ taxonomyGroup: 'Primary care', providerCount: 640, per100k: 60.0, statePer100k: 70.5 }],
  wages: [{ socCode: '29-1171', occupationTitle: 'Nurse Practitioners', areaName: 'Atlanta-Sandy Springs-Roswell, GA', year: 2024, annualMedian: 122180 }],
}
export const organization = {
  npi: '1000000001', name: 'ACME PRIMARY CARE', addressLine1: '1 Main St', city: 'ATLANTA', state: 'GA', postalCode: '30301',
  clinicianCount: 42, specialtyCount: 2, stateCount: 1,
  specialties: [{ code: '207Q00000X', label: 'Family Medicine', count: 30 }, { code: '208D00000X', label: 'General Practice', count: 12 }],
  credentials: [{ code: 'MD', label: 'MD', count: 40 }, { code: 'DO', label: 'DO', count: 2 }],
  states: [{ code: 'GA', label: 'GA', count: 42 }],
  zips: [{ zip5: '30301', latitude: 33.75, longitude: -84.39, count: 42 }],
  hospitals: [{ ccn: '110001', name: 'PEACHTREE GENERAL', state: 'GA', clinicianCount: 20 }],
  enrollment: null, computedAt: '2026-10-01T00:00:00Z',
}
export const orgPage = { items: [{ npi: '1000000001', name: 'ACME PRIMARY CARE', city: 'ATLANTA', state: 'GA', clinicianCount: 42 }], totalItems: 1, pageNumber: 1, pageSize: 25, totalPages: 1, sortableFields: [], noCount: false, noCountLookAhead: 0, isLastPage: true }
export const ownSummary = {
  facilityCount: 4, types: [{ facilityType: 'Hospital', count: 3 }, { facilityType: 'Hospice', count: 1 }],
  flags: ['PrivateEquity', 'HoldingCompany', 'Reit', 'ForProfit', 'NonProfit'].flatMap((flag) => [
    { flag, facilityType: 'Hospital', yes: 1, no: 1, notPublished: 1 },
    { flag, facilityType: 'Hospice', yes: 0, no: 0, notPublished: 1 },
  ]),
}
export const ownOwners = { items: [{ ownerPacId: '0100000001', name: 'FIXTURE HEALTH HOLDINGS LLC', facilityCount: 3, isPrivateEquity: false, isHoldingCompany: true, isReit: false, isForProfit: true, isNonProfit: false, types: [{ facilityType: 'Hospital', count: 3 }] }], totalItems: 1, pageNumber: 1, pageSize: 25, totalPages: 1, sortableFields: [], noCount: false, noCountLookAhead: 0, isLastPage: true }
export const ownOwner = {
  ownerPacId: '0100000001', name: 'FIXTURE HEALTH HOLDINGS LLC', facilityCount: 1, facilitiesTruncated: false, isPrivateEquity: false, isHoldingCompany: true, isReit: false, isForProfit: true, isNonProfit: false,
  types: [{ facilityType: 'Hospital', count: 1 }], states: [{ label: 'GA', count: 1 }], roles: [{ label: 'x', count: 1 }],
  facilities: [{ enrollmentId: 'O1', ccn: '110001', npi: '1', name: 'PEACHTREE GENERAL HOSPITAL', facilityType: 'Hospital', state: 'GA', roleCode: '34', role: '5% OR GREATER DIRECT OWNERSHIP INTEREST', isFinancialInterest: true, ownershipPercent: 60 }],
  points: [{ ccn: '110001', name: 'PEACHTREE GENERAL HOSPITAL', latitude: 33.88, longitude: -84.377 }],
}
export const costReport = {
  fileYear: 2024, fiscalYearBegin: '2023-07-01', fiscalYearEnd: '2024-06-30', isRural: false, beds: 120, fteEmployees: 840.5, internResidentFte: 12.25,
  totalSalaries: 75000000, contractLaborDirectPatientCare: 25000000, contractLaborShare: 0.25, totalPatientRevenue: 400000000, netPatientRevenue: 180000000,
  totalCosts: 90000000, netIncome: -1500000, uncompensatedCareCost: null,
}
export const nursingQuarter = (quarter: string) => ({
  quarter, daysReported: 90, meanCensus: 60.5, rnEmployeeHours: 1200, rnContractHours: 300, lpnEmployeeHours: 900, lpnContractHours: 0, aideEmployeeHours: 4000, aideContractHours: 650,
})
export const nursingHome = {
  hasProviderInfo: true, ownershipType: 'For profit - Corporation', certifiedBeds: 85, chainId: 419, chainName: 'FIXTURE CARE GROUP', chainFacilityCount: 12, overallRating: 2, staffingRating: 3,
  totalNurseHoursPerResidentDay: 3.9, totalNursingTurnover: 44.9, rnTurnover: 52.1, administratorsLeft: 2, changedOwnershipLast12Months: false, processingDate: '2026-10-01',
  staffing: ['2025Q3', '2025Q4', '2026Q1', '2026Q2'].map(nursingQuarter),
}
export const enrollment = {
  enrollmentId: 'O20200101000001', facilityType: 'Hospital', providerType: 'PART A PROVIDER - HOSPITAL', npi: '1003000126', hasProviderProfile: true, pacId: '5000000001',
  organizationName: 'PEACHTREE GENERAL HOSPITAL LLC', doingBusinessAs: 'PEACHTREE GENERAL HOSPITAL', organizationStructure: 'LLC', enrollmentState: 'GA',
  owners: [
    { ownerPacId: '0100000001', ownerType: 'Organization', ownerName: 'FIXTURE HEALTH HOLDINGS LLC', roleCode: '34', role: '5% OR GREATER DIRECT OWNERSHIP INTEREST', ownershipPercent: 60, associationDate: '2015-06-01', isHoldingCompany: true, isPrivateEquity: false, isReit: false, isForProfit: true, isNonProfit: false, otherEnrollmentCount: 1 },
    { ownerPacId: '0100000002', ownerType: 'Organization', ownerName: 'FIXTURE CAPITAL PARTNERS LP', roleCode: '35', role: '5% OR GREATER INDIRECT OWNERSHIP INTEREST', ownershipPercent: 40, associationDate: '2019-02-14', isHoldingCompany: false, isPrivateEquity: true, isReit: false, isForProfit: true, isNonProfit: false, otherEnrollmentCount: 0 },
    { ownerPacId: '0100000010', ownerType: 'Individual', ownerName: 'JANE Q DOE', ownerTitle: 'CHAIR OF THE BOARD', roleCode: '41', role: 'CORPORATE DIRECTOR', associationDate: '2018-09-20', otherEnrollmentCount: 0 },
    { ownerPacId: '0100000011', ownerType: 'Individual', ownerName: null, roleCode: '43', role: 'OPERATIONAL/MANAGERIAL CONTROL', associationDate: null, otherEnrollmentCount: 0 },
  ],
}

// ---- Landing, insight, changes and facility fixtures (synthetic rows for screenshots and the mocked-API tests; not registry data). ----

export const specialtyPage = {
  specialty: { taxonomyCode: '207Q00000X', name: 'Family Medicine', slug: 'family-medicine' },
  providerCount: 112345,
  topStates: [
    { state: 'CA', stateName: 'California', providerCount: 11200 },
    { state: 'TX', stateName: 'Texas', providerCount: 8100 },
    { state: 'GA', stateName: 'Georgia', providerCount: 3400 },
  ],
  isIndexable: true,
}
export const specialtyStatePage = {
  specialty: specialtyPage.specialty, state: 'GA', stateName: 'Georgia', providerCount: 3400,
  topCities: [{ citySlug: 'atlanta', cityName: 'ATLANTA', providerCount: 410 }, { citySlug: 'decatur', cityName: 'DECATUR', providerCount: 120 }],
  supply: { taxonomyGroup: 'Primary care', statePer100k: 71, nationalPer100k: 79 }, isIndexable: true,
}
export const locationStatePage = {
  state: 'GA', stateName: 'Georgia', providerCount: 52000,
  topCities: [{ citySlug: 'atlanta', cityName: 'ATLANTA', providerCount: 9000 }],
  topSpecialties: [{ slug: 'family-medicine', name: 'Family Medicine', taxonomyCode: '207Q00000X', providerCount: 3400 }],
  isIndexable: true,
}

/** Counties with a deterministic rate per 100,000 so every quintile of the ramp is used. */
export function countyRates(fipsList: string[], scale = 1): { countyFips: string; providerCount: number; per100k: number }[] {
  return fipsList.map((countyFips) => {
    const seed = Number(countyFips) % 997
    const per100k = Math.round(((seed % 97) / 97) * 120 * scale * 10) / 10
    return { countyFips, providerCount: Math.round(per100k * 3), per100k }
  })
}

export function monthsBack(count: number): { month: string; individuals: number; organizations: number }[] {
  const out = []
  const start = new Date(Date.UTC(2026, 9, 1))
  for (let i = count; i >= 1; i--) {
    const d = new Date(Date.UTC(start.getUTCFullYear(), start.getUTCMonth() - i, 1))
    const wave = Math.sin(i / 5) * 0.2 + 1
    out.push({
      month: d.toISOString().slice(0, 10),
      individuals: Math.round(26000 * wave - i * 40),
      organizations: Math.round(5200 * wave - i * 10),
    })
  }
  return out
}

export const graduationBands = { providerCount: 3400, knownGraduationYearCount: 3100, years0To9: 520, years10To19: 910, years20To29: 760, years30To39: 640, years40Plus: 270 }

export const weeklyChanges = {
  hasRows: true,
  weeks: Array.from({ length: 26 }, (_, i) => {
    const d = new Date(Date.UTC(2026, 3, 27 + i * 7))
    return { weekStart: d.toISOString().slice(0, 10), registry: 900 + ((i * 37) % 300), medicare: 40 + ((i * 11) % 30), exclusionsAndLicenses: 15 + ((i * 7) % 20) }
  }),
}

/** A market brief as the API answers it (synthetic figures): family medicine in Georgia. */
export const marketBrief = (area: { level: string; code: string | null; name: string; state: string | null; countyCount: number }) => ({
    specialty: { slug: 'family-medicine', name: 'Family Medicine', taxonomyCode: '207Q00000X', classification: 'Family Medicine', specialization: null },
    supply: {
      providerCount: 420,
      population: 1066710,
      per100k: 39.4,
      statePer100k: 31.2,
      nationalPer100k: 27.8,
      countiesWithSupply: 1,
      countiesWithPopulation: 1,
      populationYear: 2023,
      asOf: '2026-09-01T00:00:00',
      source: 'NPPES (computed) and Census ACS',
    },
    age: {
      providerCount: 420,
      knownGraduationYearCount: 300,
      years0To9: 60,
      years10To19: 80,
      years20To29: 70,
      years30To39: 60,
      years40Plus: 30,
      unknown: 120,
      retirementExposure: 0.3,
      knownShare: 0.7143,
      asOf: '2026-09-01T00:00:00',
      source: 'CMS Doctors and Clinicians (Medicare billers only)',
    },
    pipeline: { newNpiLast90Days: 12, newNpiLast12Months: 41, newShare: 0.0976, asOf: '2026-09-01T00:00:00', source: 'NPPES enumeration dates' },
    demand: {
      population: 1066710,
      percent65Plus: 12.4,
      percentUninsured: 10.3,
      medianHouseholdIncome: 87000,
      medianHouseholdIncomeIsAverage: false,
      surveyYear: 2023,
      designationDiscipline: 'PrimaryCare',
      hpsaCounties: 1,
      muaCounties: 1,
      healthCenterSites: 7,
      asOf: '2026-08-01T00:00:00',
      source: 'Census ACS; HRSA shortage and underserved areas and health center sites',
    },
    pay: {
      socCode: '29-1215',
      occupationTitle: 'Family Medicine Physicians',
      areaName: 'Atlanta-Sandy Springs-Roswell, GA',
      year: 2024,
      employment: 1850,
      annualP10: 98200,
      annualP25: 150000,
      annualMedian: 232180,
      annualP75: 250000,
      annualP90: 263400,
      source: 'BLS OEWS (metro areas)',
    },
    medicare: { dataYear: 2023, providerCount: 380, services: 1980000, beneficiaries: 412000, source: 'CMS Provider Utilization' },
    billing: {
      organizations: [
        { npi: '1000000001', name: 'ACME PRIMARY CARE', city: 'ATLANTA', state: 'GA', clinicianCount: 22 },
        { npi: '1000000002', name: 'PEACHTREE FAMILY CARE', city: 'ATLANTA', state: 'GA', clinicianCount: 12 },
      ],
      asOf: '2026-07-21T00:00:00',
      source: 'CMS PPEF reassignments',
    },
    area,
})

export const marketSpecialties = { items: [{ slug: 'family-medicine', name: 'Family Medicine', providerCount: 120000 }, { slug: 'nurse-practitioner', name: 'Nurse Practitioner', providerCount: 90000 }] }

/** A county metric for the opportunity map: synthetic values spread over the whole range, with some counties left without one (too small to say anything). */
export function marketMetric(metric: string, fipsList: string[], slug: string | null = 'family-medicine') {
  const national = 38.4
  return {
    metric,
    slug,
    group: slug ? null : 'Primary care',
    name: slug ? 'Family Medicine' : 'Primary care',
    nationalPer100k: national,
    populationFloor: 5000,
    minimumClinicians: 5,
    asOf: '2026-09-01T00:00:00',
    source: 'NPPES (computed), CMS Doctors and Clinicians and Census ACS',
    counties: fipsList.map((countyFips) => {
      const seed = Number(countyFips) % 997
      const rate = Math.round(((seed % 97) / 97) * 120 * 10) / 10
      const providerCount = Math.round(rate * 3)
      const shown = seed % 11 !== 0
      const value =
        !shown ? null
        : metric === 'SupplyGap' ? Math.round((rate / national) * 1000) / 10
        : metric === 'RetirementExposure' ? Math.round(((seed % 53) / 53) * 0.6 * 1000) / 1000
        : metric === 'LocumReadyShare' ? Math.round(((seed % 29) / 29) * 0.3 * 1000) / 1000
        : metric === 'NewNpiPer100k' ? Math.round((rate / 9) * 100) / 100
        : rate
      return { countyFips, value, providerCount, population: 20000 + seed * 900 }
    }),
  }
}
