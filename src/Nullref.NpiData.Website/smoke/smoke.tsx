/**
 * Server-renders every route with a set of URL permutations and fails on a throw, a literal
 * `undefined` / `NaN`, or a suspiciously short render. Query data is seeded into the cache so the
 * real result, detail and error branches render, not just the loading state.
 */
import { renderToString } from 'react-dom/server'
import { Route, Routes } from 'react-router-dom'
import { StaticRouter } from 'react-router-dom/server'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import HomePage from '../src/pages/HomePage'
import SearchPage from '../src/pages/SearchPage'
import ProviderPage from '../src/pages/ProviderPage'
import FacilityPage from '../src/pages/FacilityPage'
import { CountyTopSpecialties, FacilityClinicianChart, LocationInsightsSections, RegistryAtAGlance, SpecialtyInsightsSections, WeeklyChangesChart } from '../src/components/InsightSections'
import OrganizationPage from '../src/pages/OrganizationPage'
import OrganizationsPage from '../src/pages/OrganizationsPage'
import MarketPage from '../src/pages/MarketPage'
import { marketBrief } from '../src/test/marketFixture'
import OwnershipPage from '../src/pages/OwnershipPage'
import StaffingDemandPage from '../src/pages/StaffingDemandPage'
import OwnerPage from '../src/pages/OwnerPage'
import AboutPage from '../src/pages/AboutPage'
import ChangesPage from '../src/pages/ChangesPage'
import SourcesPage from '../src/pages/SourcesPage'
import VerifyPage from '../src/pages/VerifyPage'
import EquipmentSuppliersPage from '../src/pages/EquipmentSuppliersPage'
import EquipmentSupplierPage from '../src/pages/EquipmentSupplierPage'
import PricePage from '../src/pages/PricePage'
import VaFacilityPage from '../src/pages/VaFacilityPage'
import SpecialtyLandingPage from '../src/pages/SpecialtyLandingPage'
import LocationLandingPage from '../src/pages/LocationLandingPage'
import ShortageMapPage from '../src/pages/ShortageMapPage'
import NotFoundPage from '../src/pages/NotFoundPage'
import TermsPage from '../src/pages/TermsPage'
import PrivacyPage from '../src/pages/PrivacyPage'
import DataDisclaimerPage from '../src/pages/DataDisclaimerPage'
import RemovalPage from '../src/pages/RemovalPage'
import { queryKeys } from '../src/lib/queries'
import { EMPTY_SEARCH, parseSearchParams } from '../src/lib/searchParams'

const person = {
  npi: '1508836339', displayName: 'FERRONI, BRYAN R', entityType: 'Individual', lastName: 'FERRONI',
  firstName: 'BRYAN', credential: 'M.D.', primaryTaxonomy: 'Family Medicine', primaryTaxonomyCode: '207Q00000X',
  practiceCity: 'ATLANTA', practiceState: 'GA', practicePostalCode: '303421234', practicePhone: '4045551212',
  isActive: true, enumerationDate: '2006-05-23', lastUpdateDate: '2024-01-02',
}
const org = { ...person, npi: '1003000126', entityType: 'Organization', organizationName: 'ACME CLINIC', displayName: 'ACME CLINIC', credential: null }
const detail = {
  ...person, isActive: true, middleName: 'R', nameSuffix: 'JR', sex: 'Male', otherLastName: 'OLD', otherFirstName: 'BRYAN',
  otherNameType: 'FormerName', practiceAddressLine1: '1 MAIN ST', mailingAddressLine1: 'PO BOX 1', mailingCity: 'ATLANTA',
  mailingState: 'GA', mailingPostalCode: '30301', mailingPhone: '4045550000', certificationDate: '2023-04-05',
  taxonomies: [{ slot: 1, taxonomyCode: '207Q00000X', isPrimary: true, licenseStateCode: 'GA', licenseNumber: 'A1', displayName: 'Family Medicine' }],
}
const enriched = {
  ...detail, offersTelehealth: true, acceptsMedicareAssignment: 'Yes',
  training: { medicalSchool: 'EMORY UNIVERSITY', graduationYear: 2005, yearsSinceGraduation: 21, cmsPrimarySpecialty: 'FAMILY PRACTICE' },
  groups: [{ groupPacId: '2222222222', groupName: 'PEACHTREE FAMILY CARE', groupMemberCount: 12, addressLine1: '100 PEACHTREE ST', city: 'ATLANTA', state: 'GA', phone: '4045550100', acceptsMedicareAssignment: 'Maybe' }],
  facilities: [{ facilityCcn: '110001', facilityType: 'Hospital', facilityName: 'PEACHTREE GENERAL', city: 'ATLANTA', state: 'GA' }, { facilityCcn: '149999', facilityType: 'Other' }],
}
const facility = {
  ccn: '110001', name: 'PEACHTREE GENERAL', facilityType: 'Hospital', hospitalType: 'Acute Care Hospitals', ownership: 'Voluntary non-profit - Private',
  addressLine1: '1 HOSPITAL WAY', city: 'ATLANTA', state: 'GA', postalCode: '30342', phone: '4045550200', overallStarRating: 4, affiliatedProviderCount: 3,
}
const cmsRun = { importRunId: 'r2', fileName: 'dac.csv', fileKind: 'CmsClinicians', status: 'Succeeded', sourceAsOfDate: '2026-09-01', sourceDataYear: null, sourceUrl: 'https://data.cms.gov/provider-data/dataset/mj5m-pzi6' }
const latestRun = {
  importRunId: 'r1', fileName: 'npidata.csv', status: 'Succeeded', startedTimestamp: '2026-10-03T08:00:00',
  finishedTimestamp: '2026-10-03T12:00:00', totalProviders: 9551447, individualCount: 7280346, organizationCount: 1927780,
}
const page = (items: unknown[], totalPages = 1) => ({
  items, totalItems: items.length, pageNumber: 1, pageSize: 25, totalPages, sortableFields: ['LastName', 'PracticeCity'], isLastPage: true,
})

const square = (id: string, name: string, state: string) => ({
  type: 'Feature', properties: { GEOID: id, NAME: name, STUSPS: state },
  geometry: { type: 'Polygon', coordinates: [[[-85, 33], [-84, 33], [-84, 34], [-85, 33]]] },
})
const countyGeo = { type: 'FeatureCollection', features: [square('13121', 'Fulton', 'GA'), square('48201', 'Harris', 'TX')] }
const countySummary = { items: [
  { countyFips: '13121', layer: 'PrimaryCare', designationCount: 2, score: 17 },
  { countyFips: '48201', layer: 'PrimaryCare', designationCount: 1, score: null },
  { countyFips: '13121', layer: 'MedicallyUnderserved', designationCount: 1, score: 48.1 },
  { countyFips: '66010', layer: 'Dental', designationCount: 1, score: 12 },
] }
const countyDetail = {
  countyFips: '13121', countyName: 'Fulton County', activeProviderCount: 1234,
  designations: [{ layer: 'PrimaryCare', designationId: '1139999991', name: 'Fulton County', designationType: 'Geographic', status: 'Designated', score: 17, isRural: false }],
  topSpecialties: [{ taxonomyCode: '207Q00000X', displayName: 'Family Medicine', providerCount: 99 }],
}
const supplyGroups = { items: [{ name: 'Primary care' }, { name: 'Dentistry' }] }
const countySupply = { items: [
  { countyFips: '13121', providerCount: 640, per100k: 60.0 },
  { countyFips: '48201', providerCount: 0, per100k: 0 },
  { countyFips: '01001', providerCount: 3, per100k: null },
] }
const areaCounty = {
  countyFips: '13121', countyName: 'Fulton County',
  demographics: { surveyYear: 2023, population: 1066710, medianHouseholdIncome: 87000, percentUninsured: 11.2, percent65Plus: 12.4 },
  cbsa: { cbsaCode: '12060', cbsaTitle: 'Atlanta-Sandy Springs-Roswell, GA', metroType: 'Metro' },
  supply: [{ taxonomyGroup: 'Primary care', providerCount: 640, per100k: 60.0, statePer100k: 70.5 }],
  wages: [{ socCode: '29-1171', occupationTitle: 'Nurse Practitioners', areaName: 'Atlanta-Sandy Springs-Roswell, GA', year: 2024, annualMedian: 122180 }],
}
const seedShortage = (c: QueryClient) => {
  c.setQueryData(queryKeys.countySummary(), countySummary)
  c.setQueryData(['geo', 'counties'], countyGeo)
  c.setQueryData(['geo', 'states'], { type: 'FeatureCollection', features: [] })
}

const searches = [
  '', '?search=smith', '?lastName=Smith', '?firstName=Jane', '?organizationName=clinic', '?stateFilter=GA&stateFilter=FL',
  '?city=Atlanta', '?postalCode=30301', '?addressType=Mailing&stateFilter=GA', '?phone=4045551212', '?taxonomyFilter=207Q00000X&primaryTaxonomyOnly=true',
  '?licenseStateCode=GA&licenseNumber=A1', '?status=Deactivated&lastName=x', '?enumerationDateFrom=2001-01-01&lastName=x',
  '?lastUpdateDateTo=2022-01-01&lastName=x', '?includeOtherNames=true&lastName=x', '?entityTypeFilter=Organization&lastName=x',
  '?credentialFilter=MD&sexFilter=Female', '?medicalSchool=Emory&graduationYearFrom=1990&graduationYearTo=2010', '?facilityCcnFilter=110001&offersTelehealth=true&acceptsMedicareAssignment=true', '?groupPacId=2222222222', '?exclusionStatus=ExcludedOnly', '?performsHcpcsFilter=27447&performsHcpcsFilter=99214&prescribesInPartD=true', '?medicareEnrolled=true&canOrderAndRefer=true&medicareOptedOut=true', '?lastName=Smith&stateFilter=GA&taxonomyFilter=207Q00000X&pageNumber=2&pageSize=50&order=LastName,Desc',
  '?lastName=Smith&pageNumber=999',
]

function render(url: string, seed?: (c: QueryClient) => void): string {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  seed?.(client)
  return renderToString(
    <QueryClientProvider client={client}>
      <StaticRouter location={url}>
        <Routes>
          <Route path="/" element={<HomePage />} />
          <Route path="/search" element={<SearchPage />} />
          <Route path="/provider/:npi" element={<ProviderPage />} />
          <Route path="/facility/:ccn" element={<FacilityPage />} />
          <Route path="/organization/:npi" element={<OrganizationPage />} />
          <Route path="/organizations" element={<OrganizationsPage />} />
          <Route path="/market" element={<MarketPage />} />
          <Route path="/market/:slug" element={<MarketPage />} />
          <Route path="/market/:slug/metro/:cbsa" element={<MarketPage />} />
          <Route path="/market/:slug/county/:fips" element={<MarketPage />} />
          <Route path="/market/:slug/:state" element={<MarketPage />} />
          <Route path="/ownership" element={<OwnershipPage />} />
          <Route path="/staffing-demand" element={<StaffingDemandPage />} />
          <Route path="/owner/:pacId" element={<OwnerPage />} />
          <Route path="/shortage-areas/:fips?" element={<ShortageMapPage />} />
          <Route path="/price/:hcpcsCode?" element={<PricePage />} />
          <Route path="/va-facility/:id?" element={<VaFacilityPage />} />
          <Route path="/specialty/:slug?/:state?/:city?" element={<SpecialtyLandingPage />} />
          <Route path="/location/:state?/:city?" element={<LocationLandingPage />} />
          <Route path="/changes" element={<ChangesPage />} />
          <Route path="/sources" element={<SourcesPage />} />
          <Route path="/equipment-suppliers" element={<EquipmentSuppliersPage />} />
          <Route path="/equipment-suppliers/:id" element={<EquipmentSupplierPage />} />
          <Route path="/verify" element={<VerifyPage />} />
          <Route path="/about" element={<AboutPage />} />
          <Route path="/terms" element={<TermsPage />} />
          <Route path="/privacy" element={<PrivacyPage />} />
          <Route path="/data-disclaimer" element={<DataDisclaimerPage />} />
          <Route path="/removal" element={<RemovalPage />} />
          <Route path="*" element={<NotFoundPage />} />
        </Routes>
      </StaticRouter>
    </QueryClientProvider>,
  )
}

const failures: string[] = []
let checks = 0
function check(name: string, html: string, min = 80) {
  checks++
  if (/\bundefined\b|\bNaN\b|\[object Object\]/.test(html)) failures.push(`${name}: contains undefined/NaN`)
  if (html.length < min) failures.push(`${name}: suspiciously short (${html.length})`)
}

check('/', render('/'))
check('/ (with the latest import)', render('/', (c) => c.setQueryData(queryKeys.latestImport(), latestRun)), 400)
check('/ (run without counts)', render('/', (c) => c.setQueryData(queryKeys.latestImport(), { ...latestRun, totalProviders: 0, individualCount: 0, organizationCount: 0 })))
check('/about', render('/about'))
check('/about (with the latest import)', render('/about', (c) => c.setQueryData(queryKeys.latestImport(), latestRun)), 400)
check('/terms', render('/terms'), 600)
check('/privacy', render('/privacy'), 600)
check('/data-disclaimer', render('/data-disclaimer'), 1500)
check('/removal', render('/removal'), 600)
const organization = {
  npi: '1000000001', name: 'ACME PRIMARY CARE', addressLine1: '1 Main St', city: 'ATLANTA', state: 'GA', postalCode: '30301',
  clinicianCount: 42, specialtyCount: 2, stateCount: 1,
  specialties: [{ code: '207Q00000X', label: 'Family Medicine', count: 30 }, { code: '208D00000X', label: 'General Practice', count: 12 }],
  credentials: [{ code: 'MD', label: 'MD', count: 40 }, { code: 'DO', label: 'DO', count: 2 }],
  states: [{ code: 'GA', label: 'GA', count: 42 }],
  zips: [{ zip5: '30301', latitude: 33.75, longitude: -84.39, count: 42 }],
  hospitals: [{ ccn: '110001', name: 'PEACHTREE GENERAL', state: 'GA', clinicianCount: 20 }],
  enrollment: null, computedAt: '2026-10-01T00:00:00Z',
}
const orgPage = { items: [{ npi: '1000000001', name: 'ACME PRIMARY CARE', city: 'ATLANTA', state: 'GA', clinicianCount: 42 }], totalItems: 1, pageNumber: 1, pageSize: 25, totalPages: 1, sortableFields: [], noCount: false, noCountLookAhead: 0, isLastPage: true }
check('/organization/1000000001 (loading)', render('/organization/1000000001'), 20)
check('/organization/bad', render('/organization/bad'), 20)
{
  const html = render('/organization/1000000001', (c) => c.setQueryData(queryKeys.organization('1000000001'), organization))
  check('/organization/1000000001', html, 600)
  for (const text of ['Acme Primary Care', 'Family Medicine', 'not who employs them', 'Peachtree General'])
    if (!html.includes(text)) failures.push(`/organization/1000000001: missing "${text}"`)
}
check('/organizations (loading)', render('/organizations'), 200)
check('/organizations', render('/organizations', (c) => c.setQueryData(queryKeys.organizationLeaderboard({ pageNumber: 1, pageSize: 25 }), orgPage)), 600)
check('/organizations (bad parameters)', render('/organizations?state=zz9&taxonomyCode=x&page=-3'), 200)
check('/market (loading)', render('/market'), 100)
check('/market', render('/market', (c) => c.setQueryData(queryKeys.marketSpecialties, { items: [{ slug: 'family-medicine', name: 'Family Medicine', providerCount: 100 }] })), 400)
check('/market/family-medicine (loading)', render('/market/family-medicine'), 20)
check('/market/family-medicine/georgia (malformed)', render('/market/family-medicine/georgia'), 100)
for (const [url, area] of [['/market/family-medicine', {}], ['/market/family-medicine/ga', { state: 'GA' }], ['/market/family-medicine/metro/12060', { cbsa: '12060' }], ['/market/family-medicine/county/13121', { county: '13121' }]] as const) {
  const html = render(url, (c) => c.setQueryData(queryKeys.marketBrief('family-medicine', area), marketBrief()))
  check(url, html, 1200)
  for (const text of ['Family Medicine in', 'never a clinician', 'Download market brief (PDF)', 'Billing is not employment', 'Acme Primary Care'])
    if (!html.includes(text)) failures.push(`${url}: missing "${text}"`)
}
check('/market/family-medicine (no sections)', render('/market/family-medicine', (c) => c.setQueryData(queryKeys.marketBrief('family-medicine', {}), marketBrief({ supply: null, age: null, pipeline: null, demand: null, pay: null, medicare: null, billing: null }))), 400)
const ownSummary = {
  facilityCount: 4, types: [{ facilityType: 'Hospital', count: 3 }, { facilityType: 'Hospice', count: 1 }],
  flags: ['PrivateEquity', 'HoldingCompany', 'Reit', 'ForProfit', 'NonProfit'].flatMap((flag) => [
    { flag, facilityType: 'Hospital', yes: 1, no: 1, notPublished: 1 },
    { flag, facilityType: 'Hospice', yes: 0, no: 0, notPublished: 1 },
  ]),
}
const ownOwners = { items: [{ ownerPacId: '0100000001', name: 'FIXTURE HEALTH HOLDINGS LLC', facilityCount: 3, isPrivateEquity: false, isHoldingCompany: true, isReit: false, isForProfit: true, isNonProfit: false, types: [{ facilityType: 'Hospital', count: 3 }] }], totalItems: 1, pageNumber: 1, pageSize: 25, totalPages: 1, sortableFields: [], noCount: false, noCountLookAhead: 0, isLastPage: true }
const ownOwner = {
  ownerPacId: '0100000001', name: 'FIXTURE HEALTH HOLDINGS LLC', facilityCount: 1, facilitiesTruncated: false, isPrivateEquity: false, isHoldingCompany: true, isReit: false, isForProfit: true, isNonProfit: false,
  types: [{ facilityType: 'Hospital', count: 1 }], states: [{ label: 'GA', count: 1 }], roles: [{ label: 'x', count: 1 }],
  facilities: [{ enrollmentId: 'O1', ccn: '110001', npi: '1', name: 'PEACHTREE GENERAL HOSPITAL', facilityType: 'Hospital', state: 'GA', roleCode: '34', role: '5% OR GREATER DIRECT OWNERSHIP INTEREST', isFinancialInterest: true, ownershipPercent: 60 }],
  points: [{ ccn: '110001', name: 'PEACHTREE GENERAL HOSPITAL', latitude: 33.88, longitude: -84.377 }],
}
check('/ownership (loading)', render('/ownership'), 200)
{
  const html = render('/ownership', (c) => {
    c.setQueryData(queryKeys.ownershipSummary({ facilityType: '', state: '' }), ownSummary)
    c.setQueryData(queryKeys.owners({ flag: '', facilityType: '', state: '' }, 1), ownOwners)
  })
  check('/ownership', html, 600)
  for (const text of ['Private equity company', 'Not published', 'Fixture Health Holdings', 'says nothing about the quality of care'])
    if (!html.includes(text)) failures.push(`/ownership: missing "${text}"`)
}
check('/ownership (bad parameters)', render('/ownership?flag=zz&state=zz9&facilityType=x&page=-3'), 200)
check('/owner/0100000001 (loading)', render('/owner/0100000001'), 20)
check('/owner/bad', render('/owner/bad'), 20)
{
  const html = render('/owner/0100000001', (c) => c.setQueryData(queryKeys.owner('0100000001'), ownOwner))
  check('/owner/0100000001', html, 600)
  for (const text of ['Fixture Health Holdings', 'CMS lists', 'Peachtree General Hospital'])
    if (!html.includes(text)) failures.push(`/owner/0100000001: missing "${text}"`)
}
const staffSummary = {
  state: null,
  hospitals: { reportCount: 10, medianContractLaborShare: 0.035, aboveTwentyPercentCount: 2, outlierCount: 1, totalContractLabor: 5000000, fileYear: 2024, latestFiscalYearEnd: '2025-06-30' },
  nursingHomes: { homeCount: 8, medianContractShare: 0.07, aboveTwentyPercentCount: 1, medianTotalNursingTurnover: 48, quarter: '2026Q2', processingDate: '2026-10-01' },
  states: [{ state: 'GA', hospitalCount: 9, hospitalMedianContractShare: 0.06, nursingHomeCount: 8, nursingHomeMedianContractShare: 0.1, nursingHomeMedianTurnover: 50 }],
}
const staffPage = (items: unknown[]) => ({ items, totalItems: items.length, pageNumber: 1, pageSize: 25, totalPages: 1, sortableFields: [], noCount: false, noCountLookAhead: 0, isLastPage: true })
const staffHospital = (over: object) => ({ rank: 1, ccn: '110001', name: 'PEACHTREE GENERAL HOSPITAL', city: 'ATLANTA', state: 'GA', typeOfControl: 'Voluntary nonprofit, Other', fiscalYearEnd: '2025-06-30', beds: 100, contractLabor: 25000000, contractLaborShare: 0.2487, starRating: 4, privateEquity: true, holdingCompany: false, flaggedOwners: [{ ownerPacId: '0100000002', name: 'FIXTURE CAPITAL PARTNERS' }], isOutlier: false, note: null, ...over })
const staffHome = { rank: 1, ccn: '115100', name: 'FIXTURE NURSING CENTER', state: 'GA', certifiedBeds: 90, chainId: 419, chainName: 'FIXTURE CARE GROUP', staffingRating: 3, totalNursingTurnover: 44.9, quarter: '2026Q2', contractHours: 40, employeeHours: 60, contractShare: 0.4, trend: [{ quarter: '2025Q3', contractShare: 0.2 }, { quarter: '2026Q2', contractShare: 0.4 }], privateEquity: null, holdingCompany: null, reit: null, flaggedOwners: [] }
check('/staffing-demand (loading)', render('/staffing-demand'), 200)
{
  const html = render('/staffing-demand', (c) => {
    c.setQueryData(queryKeys.staffingSummary(''), staffSummary)
    c.setQueryData(queryKeys.staffingHospitals({ state: '', order: '', ownerFlag: '', chainId: 0 }, 1, 25), staffPage([staffHospital({})]))
    c.setQueryData(queryKeys.staffingHospitals({ state: '', order: '', outliers: true }, 1, 50), staffPage([staffHospital({ rank: null, ccn: '050001', name: 'KAISER FIXTURE', contractLaborShare: 0.43, isOutlier: true, note: 'Unusual for this file: check the hospital’s cost report.' })]))
  })
  check('/staffing-demand', html, 800)
  for (const text of ['Contract labor in hospitals and nursing homes', 'Peachtree General Hospital', 'listed apart', 'check the hospital’s cost report', 'Export CSV', 'says nothing about the quality of care'])
    if (!html.includes(text)) failures.push(`/staffing-demand: missing "${text}"`)
}
{
  const html = render('/staffing-demand?tab=nursing-homes', (c) => {
    c.setQueryData(queryKeys.staffingSummary(''), staffSummary)
    c.setQueryData(queryKeys.staffingNursingHomes({ state: '', order: '', ownerFlag: '', chainId: 0 }, 1, 25), staffPage([staffHome]))
  })
  check('/staffing-demand (nursing homes)', html, 800)
  for (const text of ['Fixture Nursing Center', 'Q3 2025 20.0% to Q2 2026 40.0%', 'Median nursing staff turnover'])
    if (!html.includes(text)) failures.push(`/staffing-demand nursing homes: missing "${text}"`)
}
check('/staffing-demand (bad parameters)', render('/staffing-demand?tab=x&state=zz9&sort=q&owner=z&chain=-1&page=-3'), 200)
check('/shortage-areas (loading)', render('/shortage-areas'))
check('/shortage-areas', render('/shortage-areas', seedShortage), 600)
check('/shortage-areas (layers and view)', render('/shortage-areas?discipline=Dental&lng=-98.5&lat=39.8&zoom=3.5', seedShortage), 600)
check('/shortage-areas (bad parameters)', render('/shortage-areas?discipline=Nope&lng=abc&zoom=99', seedShortage), 600)
check('/shortage-areas/13121', render('/shortage-areas/13121', (c) => {
  seedShortage(c)
  c.setQueryData(queryKeys.countyDetail('13121'), countyDetail)
}), 800)
check('/shortage-areas/13121 (no designation)', render('/shortage-areas/13121', (c) => {
  seedShortage(c)
  c.setQueryData(queryKeys.countyDetail('13121'), { ...countyDetail, designations: [], topSpecialties: [], activeProviderCount: 0 })
}), 800)
check('/shortage-areas (supply layer)', render('/shortage-areas?discipline=Supply&supplyGroup=Dentistry', (c) => {
  seedShortage(c)
  c.setQueryData(['area', 'supply-group'], supplyGroups)
  c.setQueryData(queryKeys.countySupply('Dentistry'), countySupply)
}), 800)
check('/shortage-areas (supply layer, unknown field)', render('/shortage-areas?discipline=Supply&supplyGroup=Nope', (c) => {
  seedShortage(c)
  c.setQueryData(['area', 'supply-group'], supplyGroups)
  c.setQueryData(queryKeys.countySupply('Primary care'), countySupply)
}), 800)
const metricResult = (metric: string) => ({
  metric,
  name: 'Family Medicine',
  populationFloor: 5000,
  minimumClinicians: 5,
  nationalPer100k: 30,
  counties: [
    { countyFips: '13121', value: metric === 'RetirementExposure' ? 0.4 : 150, providerCount: 40, population: 1066710 },
    { countyFips: '48201', value: metric === 'RetirementExposure' ? 0.1 : 30, providerCount: 12, population: 4000000 },
    { countyFips: '48453', value: null, providerCount: 2, population: 1290188 },
  ],
})
const seedMarket = (metric: string) => (c: QueryClient) => {
  seedShortage(c)
  c.setQueryData(queryKeys.marketSpecialties, { items: [{ slug: 'family-medicine', name: 'Family Medicine', providerCount: 100 }] })
  c.setQueryData(queryKeys.marketMetric(metric, 'family-medicine', ''), metricResult(metric))
}
for (const metric of ['SupplyGap', 'SupplyPer100k', 'RetirementExposure', 'NewNpiPer100k'])
  check(`/shortage-areas (opportunity, ${metric})`, render(`/shortage-areas?discipline=Market&metric=${metric}&slug=family-medicine`, seedMarket(metric)), 800)
check('/shortage-areas/13121 (opportunity)', render('/shortage-areas/13121?discipline=Market&slug=family-medicine', (c) => {
  seedMarket('SupplyGap')(c)
  c.setQueryData(queryKeys.countyDetail('13121'), countyDetail)
}), 800)
check('/shortage-areas (opportunity, bad parameters)', render('/shortage-areas?discipline=Market&metric=Nope&slug=Not%20A%20Slug', seedShortage), 600)
{
  const html = render('/shortage-areas/13121', (c) => {
    seedShortage(c)
    c.setQueryData(queryKeys.countyDetail('13121'), countyDetail)
    c.setQueryData(queryKeys.areaCounty('13121'), areaCounty)
  })
  check('/shortage-areas/13121 (area data)', html, 800)
  for (const text of ['1,066,710', 'Atlanta-Sandy Springs-Roswell, GA', '60 per 100,000 people (the state: 71)', 'This is not any provider’s pay'])
    if (!html.includes(text)) failures.push(`/shortage-areas/13121 (area data): missing "${text}"`)
}
check('/shortage-areas/bad', render('/shortage-areas/bad', seedShortage), 600)
check('/equipment-suppliers (loading)', render('/equipment-suppliers?state=GA&category=Canes'), 200)
check('/equipment-suppliers/34300001 (loading)', render('/equipment-suppliers/34300001'), 20)
check('/equipment-suppliers/bad', render('/equipment-suppliers/bad'), 100)
const feeSchedule = {
  hcpcsCode: '99213', year: 2026, previousYear: 2025, years: [2026, 2025], description: 'Established patient office or other outpatient visit',
  localities: [
    { carrierNumber: '10212', localityCode: '01', name: 'ATLANTA', state: 'GA', countyCount: 5, nonFacilityAmount: 90, facilityAmount: 55, previousNonFacilityAmount: 88, previousFacilityAmount: 54 },
    { carrierNumber: '04412', localityCode: '99', name: 'REST OF TEXAS', state: 'TX', countyCount: 200, nonFacilityAmount: 85, facilityAmount: null, previousNonFacilityAmount: null, previousFacilityAmount: null },
  ],
}
check('/va-facility (search)', render('/va-facility'), 300)
check('/va-facility/vha_508 (loading)', render('/va-facility/vha_508'), 150)
check('/va-facility/bad id', render('/va-facility/bad-id'), 150)
check('/specialty (hub, loading)', render('/specialty'), 150)
check('/specialty/family-medicine/ga/atlanta (loading)', render('/specialty/family-medicine/ga/atlanta'), 100)
check('/location (hub, loading)', render('/location'), 150)
check('/location/ga (loading)', render('/location/ga'), 100)
check('/shortage-areas?points=hrsa340b,vafacilities', render('/shortage-areas?points=hrsa340b,vafacilities'), 300)
check('/price (no code)', render('/price'), 300)
check('/price/99213 (loading)', render('/price/99213'), 300)
check('/price/bad', render('/price/bad'), 300)
for (const url of ['/price/99213', '/price/99213?setting=Facility', '/price/99213?setting=Nope&year=abc']) {
  const html = render(url, (c) => c.setQueryData(queryKeys.feeSchedule('99213', url.includes('year=abc') ? null : null), feeSchedule))
  check(url, html, 1200)
  for (const text of ['ATLANTA', 'REST OF TEXAS', '$90.00', 'Not paid', 'belong to the American Medical Association'])
    if (!html.includes(text) && !(text === '$90.00' && url.includes('Facility'))) failures.push(`${url}: missing "${text}"`)
}
check('/nope', render('/nope'), 40)
check('/verify (features loading)', render('/verify'), 20)
const verifyOff = render('/verify', (c) => c.setQueryData(queryKeys.features(), { bulkVerify: false, exclusionBanner: false }))
if (!verifyOff.includes('Page not found')) failures.push('/verify (switch off): the page is reachable although the feature is off')
const verifyOn = render('/verify', (c) => c.setQueryData(queryKeys.features(), { bulkVerify: true, exclusionBanner: false }))
check('/verify (switch on)', verifyOn, 600)
if (!verifyOn.includes('not primary-source verification') || !verifyOn.includes('Check list')) failures.push('/verify (switch on): the notice or the form is missing')
const feedItems = [
  { sequence: 12, npi: '1508836339', changeType: 'ExclusionAdded', detectedTimestamp: '2026-09-02T10:00:00Z', summary: 'Exclusion listed (1128b4) dated 2026-08-01' },
  { sequence: 11, npi: '1508836339', changeType: 'PracticeAddressChanged', detectedTimestamp: '2026-09-01T10:00:00Z', summary: 'Practice address changed to Atlanta, GA 30342' },
]
const feedKey = (before: number | null, states: string[] = [], types: string[] = []) =>
  queryKeys.changeFeed({ changeTypes: types as never, states, before, limit: 50 })
check('/sources (loading)', render('/sources'))
check('/sources', render('/sources', (c) => c.setQueryData(['source'], {
  checkedTimestamp: '2026-10-19T00:00:00', sourceCount: 2, loadedCount: 1, freshCount: 1, staleCount: 0,
  groups: [{ title: 'Registry', value: 'registry', sources: [
    { kind: 'NppesFull', name: 'NPPES registry', publisher: 'CMS', group: 'registry', keyedBy: 'Npi', updateSchedule: 'Monthly', coverage: 'Every NPI issued.', officialUrl: 'https://download.cms.gov/nppes/', state: 'Fresh', lastLoadedTimestamp: '2026-10-10T00:00:00', matchedShare: 1 },
    { kind: 'OigLeie', name: 'OIG exclusions', publisher: 'HHS OIG', group: 'registry', keyedBy: 'Npi', updateSchedule: 'Monthly', coverage: 'Excluded people.', state: 'Missing' },
  ] }],
})), 600)
check('/changes (loading)', render('/changes'))
check('/changes', render('/changes', (c) => c.setQueryData(feedKey(null), { items: feedItems, nextAfterSequence: 0, hasMore: true, nextBeforeSequence: 11 })), 600)
check('/changes (empty)', render('/changes', (c) => c.setQueryData(feedKey(null), { items: [], nextAfterSequence: 0, hasMore: false, nextBeforeSequence: null })), 400)
check('/changes (filters, second page)', render('/changes?type=ExclusionAdded&state=GA&before=11&trail=0', (c) => c.setQueryData(feedKey(11, ['GA'], ['ExclusionAdded']), { items: feedItems, nextAfterSequence: 0, hasMore: false, nextBeforeSequence: null })), 600)
check('/changes (bad parameters)', render('/changes?type=Nope&state=Georgia&before=abc&trail=x'))
const withHistory = render('/provider/1508836339', (c) => {
  c.setQueryData(queryKeys.provider('1508836339'), detail)
  c.setQueryData(queryKeys.history('1508836339'), { items: feedItems, totalItems: 2, totalPages: 1, pageNumber: 1, pageSize: 100, isLastPage: true })
})
if (!withHistory.includes('Record history')) failures.push('/provider/person (history): the Record history section is missing')
check('/provider/person (history)', withHistory, 600)
check('/provider/bad', render('/provider/bad'))
check('/provider/unknown (loading)', render('/provider/1234567890'))
check('/provider/person', render('/provider/1508836339', (c) => c.setQueryData(queryKeys.provider('1508836339'), detail)))
{
  const html = render('/provider/1508836339', (c) =>
    c.setQueryData(queryKeys.provider('1508836339'), {
      ...detail,
      areaContext: {
        countyFips: '13121', countyName: 'Fulton County', population: 1066710, populationYear: 2023,
        supplyGroup: 'Primary care', supplyCount: 640, supplyPer100k: 60.0, stateSupplyPer100k: 70.5,
        wage: { socCode: '29-1171', occupationTitle: 'Nurse Practitioners', areaName: 'Atlanta, GA', year: 2024, annualMedian: 122180 },
      },
    }))
  check('/provider/person (area context)', html, 600)
  for (const text of ['Area context', '1,066,710 people, 2023 estimate', 'Primary care providers: 60 per 100,000 people (the state: 71)', '$122,180 a year', '/shortage-areas/13121'])
    if (!html.includes(text)) failures.push(`/provider/person (area context): missing "${text}"`)
}
check('/provider/person (CMS data)', render('/provider/1508836339', (c) => {
  c.setQueryData(queryKeys.provider('1508836339'), enriched)
  c.setQueryData(queryKeys.sourceRun('CmsClinicians'), cmsRun)
}), 600)
const excludedDetail = {
  ...enriched,
  isExcluded: true,
  exclusions: [{ exclusionTypeCode: '1128b4', exclusionTypeText: '1128(b)(4): license revocation, suspension or surrender', exclusionDate: '2024-03-12', isCurrent: true, listedGeneral: 'PHYSICIAN (MD)', listedSpecialty: null }],
}
const bannerOn = { bulkVerify: false, exclusionBanner: true }
const excludedHtml = render('/provider/1508836339', (c) => {
  c.setQueryData(queryKeys.provider('1508836339'), excludedDetail)
  c.setQueryData(queryKeys.features(), bannerOn)
})
if (!excludedHtml.includes('exclusion-banner')) failures.push('/provider/person (excluded, banner on): the banner is missing')
const hiddenHtml = render('/provider/1508836339', (c) => c.setQueryData(queryKeys.provider('1508836339'), excludedDetail))
if (hiddenHtml.includes('exclusion-banner')) failures.push('/provider/person (excluded, banner off): the banner shows although the feature is off')
check('/provider/person (excluded)', render('/provider/1508836339', (c) => {
  c.setQueryData(queryKeys.provider('1508836339'), excludedDetail)
  c.setQueryData(queryKeys.features(), bannerOn)
  c.setQueryData(queryKeys.sourceRun('OigLeie'), { importRunId: 'r3', fileName: 'UPDATED.csv', fileKind: 'OigLeie', status: 'Succeeded', sourceAsOfDate: '2026-09-01', sourceDataYear: null, sourceUrl: null })
}), 800)
const samOnlyHtml = render('/provider/1508836339', (c) => {
  c.setQueryData(queryKeys.provider('1508836339'), {
    ...enriched, isExcluded: true,
    samExclusions: [{ samNumber: 'a', classification: 'Individual', exclusionProgram: 'Reciprocal', exclusionType: 'Prohibition/Restriction', excludingAgency: 'OPM', activeDate: '2022-04-01', terminationDate: null, isIndefinite: true, createdInSamDate: '2022-04-02', isCurrent: true }],
  })
  c.setQueryData(queryKeys.features(), bannerOn)
  c.setQueryData(queryKeys.sourceRun('GsaSamExclusions'), { importRunId: 'r4', fileName: 'GsaSamExclusions.csv', fileKind: 'GsaSamExclusions', status: 'Succeeded', sourceAsOfDate: '2026-10-11', sourceDataYear: null, sourceUrl: null })
})
check('/provider/person (SAM only)', samOnlyHtml, 800)
if (!samOnlyHtml.includes('SAM.gov exclusions list')) failures.push('/provider/person (SAM only): the SAM notice is missing')
if (samOnlyHtml.includes('Listed on the HHS-OIG exclusion list')) failures.push('/provider/person (SAM only): the OIG notice shows for a SAM-only listing')
const stateOnlyHtml = render('/provider/1508836339', (c) => {
  c.setQueryData(queryKeys.provider('1508836339'), {
    ...enriched, isExcluded: true,
    stateMedicaidExclusions: [{ stateCode: 'NY', listName: 'NYS Medicaid Exclusion List', actionText: null, effectiveDate: '2021-05-01', endDate: null, reinstatementDate: null, isCurrent: true }],
  })
  c.setQueryData(queryKeys.features(), bannerOn)
})
check('/provider/person (state list only)', stateOnlyHtml, 800)
if (!stateOnlyHtml.includes('state Medicaid exclusion list')) failures.push('/provider/person (state list only): the state notice is missing')
if (stateOnlyHtml.includes('Listed on the HHS-OIG exclusion list')) failures.push('/provider/person (state list only): the OIG notice shows for a state-only listing')
check('/provider/person (reinstated)', render('/provider/1508836339', (c) => c.setQueryData(queryKeys.provider('1508836339'), { ...enriched, exclusions: [{ exclusionTypeCode: '1128a1', exclusionTypeText: '1128(a)(1): x', exclusionDate: '2019-01-01', reinstatementDate: '2023-06-01', isCurrent: false }] })), 600)
const suppressedHtml = render('/provider/1508836339', (c) => c.setQueryData(queryKeys.provider('1508836339'), {
  ...enriched, addressSuppressed: true, practiceAddressLine1: null, mailingAddressLine1: null, practicePostalCode: '30342', mailingPostalCode: '30301',
}))
check('/provider/person (address withheld)', suppressedHtml, 600)
if (!suppressedHtml.includes('withheld')) failures.push('/provider/person (address withheld): the note is missing')
if (suppressedHtml.includes('1 MAIN ST') || suppressedHtml.includes('PO BOX 1')) failures.push('/provider/person (address withheld): a street line is shown')
check('/provider/person (Medicare)', render('/provider/1508836339', (c) => c.setQueryData(queryKeys.provider('1508836339'), {
  ...enriched,
  medicare: {
    enrolled: true, enrollmentStates: ['GA'], enrollmentTypes: [], canOrderAndRefer: true,
    orderReferring: { partB: true, dme: false, homeHealth: false, powerMobility: false, hospice: false },
    optedOut: true, optOutUntil: '2028-01-31', optOuts: [{ effectiveDate: '2024-01-01', endDate: '2028-01-31', isCurrent: true }],
    revoked: true, revocations: [{ revocationDate: '2023-03-15', reasonDescription: 'x', reenrollmentBarEndDate: null }],
  },
})), 800)
check('/provider/person (activity)', render('/provider/1508836339', (c) => c.setQueryData(queryKeys.provider('1508836339'), {
  ...enriched,
  practiceActivity: {
    medicare: { dataYear: 2023, beneficiaries: null, services: 1980, paymentDollars: 123457 },
    topServicesDataYear: 2023,
    topServices: [{ rank: 1, hcpcsCode: '99213', description: 'Office visit', services: 1200, beneficiaries: null }],
    partD: { dataYear: 2022, claims: 14, beneficiaries: null },
  },
})), 800)
check('/provider/person (no Medicare data)', render('/provider/1508836339', (c) => c.setQueryData(queryKeys.provider('1508836339'), { ...enriched, medicare: null })), 600)
check('/facility/bad', render('/facility/12'))
check('/facility/110001 (loading)', render('/facility/110001'))
check('/facility/110001', render('/facility/110001', (c) => {
  c.setQueryData(queryKeys.facility('110001'), facility)
  c.setQueryData(queryKeys.providerSearch({ ...EMPTY_SEARCH, facilityCcnFilter: ['110001'] }), page([person, org], 1))
}), 600)
check('/facility/110001 (no providers)', render('/facility/110001', (c) => {
  c.setQueryData(queryKeys.facility('110001'), { ...facility, overallStarRating: null, affiliatedProviderCount: 0 })
  c.setQueryData(queryKeys.providerSearch({ ...EMPTY_SEARCH, facilityCcnFilter: ['110001'] }), page([]))
}), 300)
const costReport = {
  fileYear: 2024, fiscalYearBegin: '2023-07-01', fiscalYearEnd: '2024-06-30', isRural: false, beds: 120, fteEmployees: 840.5, internResidentFte: 12.25,
  totalSalaries: 75000000, contractLaborDirectPatientCare: 25000000, contractLaborShare: 0.25, totalPatientRevenue: 400000000, netPatientRevenue: 180000000,
  totalCosts: 90000000, netIncome: -1500000, uncompensatedCareCost: null,
}
const nursingQuarter = (quarter: string) => ({
  quarter, daysReported: 90, meanCensus: 60.5, rnEmployeeHours: 1200, rnContractHours: 300, lpnEmployeeHours: 900, lpnContractHours: 0, aideEmployeeHours: 4000, aideContractHours: 650,
})
const nursingHome = {
  hasProviderInfo: true, ownershipType: 'For profit - Corporation', certifiedBeds: 85, chainId: 419, chainName: 'FIXTURE CARE GROUP', chainFacilityCount: 12, overallRating: 2, staffingRating: 3,
  totalNurseHoursPerResidentDay: 3.9, totalNursingTurnover: 44.9, rnTurnover: 52.1, administratorsLeft: 2, changedOwnershipLast12Months: false, processingDate: '2026-10-01',
  staffing: ['2025Q3', '2025Q4', '2026Q1', '2026Q2'].map(nursingQuarter),
}
for (const [name, value, texts] of [
  ['/facility/110001 (cost report)', { ...facility, costReport }, ['Staffing and finances', 'Self-reported to CMS']],
  ['/facility/110001 (cost report, nothing stated)', { ...facility, costReport: { fileYear: 2024, fiscalYearBegin: '2023-07-01', fiscalYearEnd: '2024-06-30' } }, ['Staffing and finances']],
  ['/facility/110001 (nursing home)', { ...facility, facilityType: 'SkilledNursing', nursingHome }, ['Nursing home staffing', 'Registered nurses', 'FIXTURE CARE GROUP']],
  ['/facility/110001 (nursing home, staffing only)', { ...facility, facilityType: 'SkilledNursing', nursingHome: { hasProviderInfo: false, staffing: [nursingQuarter('2026Q2')] } }, ['Nursing home staffing', 'Care Compare file does not list']],
  ['/facility/110001 (nursing home, no quarters)', { ...facility, facilityType: 'SkilledNursing', nursingHome: { ...nursingHome, staffing: [] } }, ['Nursing home staffing', 'no quarters for this home']],
] as const) {
  const html = render('/facility/110001', (c) => c.setQueryData(queryKeys.facility('110001'), value))
  check(name, html, 400)
  for (const text of texts) if (!html.includes(text)) failures.push(`${name}: missing "${text}"`)
}
const enrollment = {
  enrollmentId: 'O20200101000001', facilityType: 'Hospital', providerType: 'PART A PROVIDER - HOSPITAL', npi: '1003000126', hasProviderProfile: true, pacId: '5000000001',
  organizationName: 'PEACHTREE GENERAL HOSPITAL LLC', doingBusinessAs: 'PEACHTREE GENERAL HOSPITAL', organizationStructure: 'LLC', enrollmentState: 'GA',
  owners: [
    { ownerPacId: '0100000001', ownerType: 'Organization', ownerName: 'FIXTURE HEALTH HOLDINGS LLC', roleCode: '34', role: '5% OR GREATER DIRECT OWNERSHIP INTEREST', ownershipPercent: 60, associationDate: '2015-06-01', isHoldingCompany: true, isPrivateEquity: false, isReit: false, isForProfit: true, isNonProfit: false, otherEnrollmentCount: 1 },
    { ownerPacId: '0100000002', ownerType: 'Organization', ownerName: 'FIXTURE CAPITAL PARTNERS LP', roleCode: '35', role: '5% OR GREATER INDIRECT OWNERSHIP INTEREST', ownershipPercent: 40, associationDate: '2019-02-14', isHoldingCompany: false, isPrivateEquity: true, isReit: false, isForProfit: true, isNonProfit: false, otherEnrollmentCount: 0 },
    { ownerPacId: '0100000010', ownerType: 'Individual', ownerName: 'JANE Q DOE', ownerTitle: 'CHAIR OF THE BOARD', roleCode: '41', role: 'CORPORATE DIRECTOR', associationDate: '2018-09-20', otherEnrollmentCount: 0 },
    { ownerPacId: '0100000011', ownerType: 'Individual', ownerName: null, roleCode: '43', role: 'OPERATIONAL/MANAGERIAL CONTROL', associationDate: null, otherEnrollmentCount: 0 },
  ],
}
for (const [name, html, texts] of [
  ['/facility/110001 (enrollment)', render('/facility/110001', (c) => {
    c.setQueryData(queryKeys.facility('110001'), { ...facility, enrollment })
    c.setQueryData(queryKeys.providerSearch({ ...EMPTY_SEARCH, facilityCcnFilter: ['110001'] }), page([person, org], 1))
  }), ['Enrollment and ownership', 'Fixture Health Holdings Llc', '60%', 'Private equity company', 'Name not published by CMS', '1 other enrollment']],
  ['/facility/110001?owner= (other facilities)', render('/facility/110001?owner=0100000001', (c) => {
    c.setQueryData(queryKeys.facility('110001'), { ...facility, enrollment: { ...enrollment, hasProviderProfile: false } })
    c.setQueryData(queryKeys.providerSearch({ ...EMPTY_SEARCH, facilityCcnFilter: ['110001'] }), page([person, org], 1))
    c.setQueryData(queryKeys.facilitiesByOwner('0100000001'), { items: [{ ccn: '110001', name: 'PEACHTREE GENERAL', facilityType: 'Hospital', city: 'ATLANTA', state: 'GA' }, { ccn: '112002', name: 'DECATUR LTAC', facilityType: 'LongTermCare', city: 'DECATUR', state: 'GA' }], totalItems: 2, pageNumber: 1, pageSize: 25, totalPages: 1 })
  }), ['Other facilities listing owner 0100000001', 'Decatur Ltac', 'no profile loaded for this NPI']],
] as const) {
  check(name, html, 600)
  for (const text of texts) if (!html.includes(text)) failures.push(`${name}: missing "${text}"`)
}
if (render('/facility/110001', (c) => c.setQueryData(queryKeys.facility('110001'), facility)).includes('Enrollment and ownership')) failures.push('/facility/110001: shows an enrollment section without an enrollment')
check('/provider/org', render('/provider/1003000126', (c) => c.setQueryData(queryKeys.provider('1003000126'), { ...detail, ...org, taxonomies: [] })))

for (const q of searches) {
  const url = `/search${q}`
  const state = parseSearchParams(new URLSearchParams(q.replace(/^\?/, '')))
  check(`${url} (loading)`, render(url))
  check(`${url} (results)`, render(url, (c) => c.setQueryData(queryKeys.providerSearch(state), page([person, org], 3))))
  check(`${url} (empty)`, render(url, (c) => c.setQueryData(queryKeys.providerSearch(state), page([]))))
}
const exportHtml = render('/search?lastName=Smith', (c) => c.setQueryData(queryKeys.providerSearch(parseSearchParams(new URLSearchParams('lastName=Smith'))), page([person, org], 3)))
const exportButton = /<button[^>]*>Export CSV<\/button>/.exec(exportHtml)?.[0]
if (!exportButton) failures.push('/search (results): the Export CSV button is missing')
else if (/\sdisabled[=\s>]/.test(exportButton)) failures.push('/search (results): the Export CSV button is disabled')
check('/search (empty state object)', render('/search', (c) => c.setQueryData(queryKeys.providerSearch(EMPTY_SEARCH), page([person]))))

// The chart sections of G7 are lazy on their pages, so they are rendered here directly with seeded data (no stub numbers on a page: these are test rows).
{
  const months = [{ month: '2026-08-01', individuals: 100, organizations: 10 }, { month: '2026-09-01', individuals: 140, organizations: 12 }]
  const rates = [{ countyFips: '13121', providerCount: 50, per100k: 45.5 }]
  const bars = [{ label: 'FAMILY MEDICINE', code: 'family-medicine', value: 900 }]
  const renderSection = (ui: React.ReactElement, seed: (c: QueryClient) => void) => {
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    seed(client)
    return renderToString(<QueryClientProvider client={client}><StaticRouter location="/">{ui}</StaticRouter></QueryClientProvider>)
  }
  check('specialty charts', renderSection(<SpecialtyInsightsSections slug="family-medicine" name="Family Medicine" />, (c) =>
    c.setQueryData(queryKeys.landing('insights', 'specialty', 'family-medicine', ''), { slug: 'family-medicine', counties: rates, graduationBands: { providerCount: 100, knownGraduationYearCount: 90, years0To9: 10, years10To19: 30, years20To29: 25, years30To39: 15, years40Plus: 10 }, registrations: months, billingOrganizations: [{ label: 'ACME', code: '1000000001', value: 4 }], topAreas: [{ label: 'Georgia', code: 'GA', value: 70 }] })), 800)
  check('location charts', renderSection(<LocationInsightsSections state="GA" stateName="Georgia" placeName="Georgia" />, (c) =>
    c.setQueryData(queryKeys.landing('insights', 'location', 'GA', ''), { scope: 'State', topSpecialties: bars, registrations: months, counties: rates })), 600)
  check('home charts', renderSection(<RegistryAtAGlance />, (c) =>
    c.setQueryData(queryKeys.landing('insights', 'registry'), { scope: 'Country', topSpecialties: bars, registrations: months, counties: rates })), 600)
  check('county specialties', renderSection(<CountyTopSpecialties fips="13121" />, (c) =>
    c.setQueryData(queryKeys.landing('insights', 'county', '13121'), { countyFips: '13121', topSpecialties: bars })), 300)
  check('facility clinician specialties', renderSection(<FacilityClinicianChart ccn="110001" />, (c) =>
    c.setQueryData(['facility', '110001', 'clinician-specialties'], { total: 12, items: [{ taxonomyCode: '207Q00000X', name: 'Family Medicine', count: 9 }], otherCount: 3 })), 300)
  check('weekly changes', renderSection(<WeeklyChangesChart />, (c) =>
    c.setQueryData(['provider', 'changes', 'weekly'], { hasRows: true, weeks: [{ weekStart: '2026-10-05', registry: 4, medicare: 1, exclusionsAndLicenses: 2 }] })), 300)
  check('weekly changes (empty)', renderSection(<WeeklyChangesChart />, (c) =>
    c.setQueryData(['provider', 'changes', 'weekly'], { hasRows: false, weeks: [] })), 200)
}

if (failures.length > 0) {
  console.error(failures.join('\n'))
  process.exit(1)
}
console.log(`smoke ok: ${checks} renders`)
