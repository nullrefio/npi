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
import AboutPage from '../src/pages/AboutPage'
import NotFoundPage from '../src/pages/NotFoundPage'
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
const latestRun = {
  importRunId: 'r1', fileName: 'npidata.csv', status: 'Succeeded', startedTimestamp: '2026-10-03T08:00:00',
  finishedTimestamp: '2026-10-03T12:00:00', totalProviders: 9551447, individualCount: 7280346, organizationCount: 1927780,
}
const page = (items: unknown[], totalPages = 1) => ({
  items, totalItems: items.length, pageNumber: 1, pageSize: 25, totalPages, sortableFields: ['LastName', 'PracticeCity'], isLastPage: true,
})

const searches = [
  '', '?search=smith', '?lastName=Smith', '?firstName=Jane', '?organizationName=clinic', '?stateFilter=GA&stateFilter=FL',
  '?city=Atlanta', '?postalCode=30301', '?addressType=Mailing&stateFilter=GA', '?phone=4045551212', '?taxonomyFilter=207Q00000X&primaryTaxonomyOnly=true',
  '?licenseStateCode=GA&licenseNumber=A1', '?status=Deactivated&lastName=x', '?enumerationDateFrom=2001-01-01&lastName=x',
  '?lastUpdateDateTo=2022-01-01&lastName=x', '?includeOtherNames=true&lastName=x', '?entityTypeFilter=Organization&lastName=x',
  '?credentialFilter=MD&sexFilter=Female', '?lastName=Smith&stateFilter=GA&taxonomyFilter=207Q00000X&pageNumber=2&pageSize=50&order=LastName,Desc',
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
          <Route path="/about" element={<AboutPage />} />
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
check('/nope', render('/nope'), 40)
check('/provider/bad', render('/provider/bad'))
check('/provider/unknown (loading)', render('/provider/1234567890'))
check('/provider/person', render('/provider/1508836339', (c) => c.setQueryData(queryKeys.provider('1508836339'), detail)))
check('/provider/org', render('/provider/1003000126', (c) => c.setQueryData(queryKeys.provider('1003000126'), { ...detail, ...org, taxonomies: [] })))

for (const q of searches) {
  const url = `/search${q}`
  const state = parseSearchParams(new URLSearchParams(q.replace(/^\?/, '')))
  check(`${url} (loading)`, render(url))
  check(`${url} (results)`, render(url, (c) => c.setQueryData(queryKeys.providerSearch(state), page([person, org], 3))))
  check(`${url} (empty)`, render(url, (c) => c.setQueryData(queryKeys.providerSearch(state), page([]))))
}
check('/search (empty state object)', render('/search', (c) => c.setQueryData(queryKeys.providerSearch(EMPTY_SEARCH), page([person]))))

if (failures.length > 0) {
  console.error(failures.join('\n'))
  process.exit(1)
}
console.log(`smoke ok: ${searches.length * 3 + 11} renders`)
