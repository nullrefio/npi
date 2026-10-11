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
import AboutPage from '../src/pages/AboutPage'
import ChangesPage from '../src/pages/ChangesPage'
import VerifyPage from '../src/pages/VerifyPage'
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
          <Route path="/shortage-areas/:fips?" element={<ShortageMapPage />} />
          <Route path="/changes" element={<ChangesPage />} />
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
function check(name: string, html: string, min = 80) {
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
check('/shortage-areas/bad', render('/shortage-areas/bad', seedShortage), 600)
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

if (failures.length > 0) {
  console.error(failures.join('\n'))
  process.exit(1)
}
console.log(`smoke ok: ${searches.length * 3 + 38} renders`)
