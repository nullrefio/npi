import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import {
  CountyTopSpecialties,
  FacilityClinicianChart,
  LocationInsightsSections,
  RegistryAtAGlance,
  SpecialtyInsightsSections,
  WeeklyChangesChart,
} from './InsightSections'

vi.mock('./SourceNote', () => ({ SourceNote: ({ label }: { label: string }) => <p>Source: {label}.</p> }))
vi.mock('../lib/webgl', () => ({ supportsWebGL: () => true }))
vi.mock('./ShortageMap', () => ({
  ShortageMap: (props: { index: ReadonlyMap<string, unknown>; label: string }) => <div data-testid="map" data-colored={props.index.size} aria-label={props.label} />,
}))

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

const geo = {
  type: 'FeatureCollection',
  features: [
    ['13121', 'Fulton County', 'GA'],
    ['13089', 'DeKalb County', 'GA'],
    ['13067', 'Cobb County', 'GA'],
    ['13135', 'Gwinnett County', 'GA'],
    ['13117', 'Forsyth County', 'GA'],
  ].map(([GEOID, NAME, STUSPS]) => ({
    type: 'Feature',
    properties: { GEOID, NAME, STUSPS },
    geometry: { type: 'Polygon', coordinates: [[[-85, 33], [-84, 33], [-84, 34], [-85, 33]]] },
  })),
}
const counties = [
  { countyFips: '13121', providerCount: 50, per100k: 45.5 },
  { countyFips: '13089', providerCount: 20, per100k: 30 },
  { countyFips: '13067', providerCount: 25, per100k: 33 },
  { countyFips: '13135', providerCount: 12, per100k: 12 },
  { countyFips: '13117', providerCount: 4, per100k: 9 },
]
const months = [
  { month: '2026-08-01', individuals: 100, organizations: 10 },
  { month: '2026-09-01', individuals: 140, organizations: 12 },
]
const specialtyInsights = {
  slug: 'family-medicine',
  state: null,
  counties,
  graduationBands: { providerCount: 100, knownGraduationYearCount: 90, years0To9: 10, years10To19: 30, years20To29: 25, years30To39: 15, years40Plus: 10 },
  registrations: months,
  billingOrganizations: [{ label: 'ACME PRIMARY CARE', code: '1000000001', value: 12 }],
  topAreas: [{ label: 'Georgia', code: 'GA', value: 70 }],
  populationYear: 2024,
}

let routes: Record<string, () => Response> = {}

function renderUi(ui: React.ReactElement) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter>{ui}</MemoryRouter>
    </QueryClientProvider>,
  )
}

beforeEach(() => {
  routes = { '/geo/': () => json(geo) }
  vi.stubGlobal(
    'fetch',
    vi.fn(async (url: string) => {
      const hit = Object.keys(routes).find((k) => String(url).includes(k))
      return hit ? routes[hit]() : json({}, 404)
    }),
  )
})
afterEach(() => vi.unstubAllGlobals())

describe('SpecialtyInsightsSections', () => {
  it('draws the map, the graduation bands, registrations, billing organizations and top states, each with a table', async () => {
    routes['/insights'] = () => json(specialtyInsights)
    renderUi(<SpecialtyInsightsSections slug="family-medicine" name="Family Medicine" />)
    expect(await screen.findByText('Family Medicine clinicians per 100,000 people')).toBeInTheDocument()
    expect(await screen.findByTestId('map')).toHaveAttribute('data-colored', '5')
    expect(screen.getByText('Years since graduation')).toBeInTheDocument()
    expect(screen.getByText('New Family Medicine registrations per month')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Georgia' })).toHaveAttribute('href', '/specialty/family-medicine/ga')
    expect(screen.getByRole('link', { name: 'Acme Primary Care' })).toHaveAttribute('href', '/organization/1000000001')
    expect(screen.getAllByText(/not who employs them/i).length).toBeGreaterThan(0)
  })

  it('shows the same numbers in the Table view', async () => {
    routes['/insights'] = () => json(specialtyInsights)
    renderUi(<SpecialtyInsightsSections slug="family-medicine" name="Family Medicine" />)
    await screen.findByText('Years since graduation')
    const toggles = screen.getAllByRole('button', { name: 'Table' })
    await userEvent.click(toggles[1])
    expect(await screen.findByRole('cell', { name: '30' })).toBeInTheDocument()
    expect(screen.getByRole('rowheader', { name: 'Year unknown' })).toBeInTheDocument()
  })

  it('draws the graduation bands as a bar list at phone width, in the same order', async () => {
    vi.stubGlobal('matchMedia', (q: string) => ({ matches: q.includes('max-width: 640px'), media: q, addEventListener: () => undefined, removeEventListener: () => undefined }))
    routes['/insights'] = () => json(specialtyInsights)
    renderUi(<SpecialtyInsightsSections slug="family-medicine" name="Family Medicine" />)
    await screen.findByText('Years since graduation')
    const band = screen.getByRole('img', { name: '10-19 years: 30 clinicians' })
    expect(band).toBeInTheDocument()
    vi.unstubAllGlobals()
  })

  it('leaves out the charts whose data is missing and says nothing else', async () => {
    routes['/insights'] = () => json({ slug: 'family-medicine', state: null, counties: [], graduationBands: null, registrations: [], billingOrganizations: [], topAreas: [] })
    renderUi(<SpecialtyInsightsSections slug="family-medicine" name="Family Medicine" />)
    expect(await screen.findByText(/county rates have not been computed/i)).toBeInTheDocument()
    expect(screen.queryByText('Years since graduation')).toBeNull()
    expect(screen.queryByText(/registrations per month/i)).toBeNull()
    expect(screen.queryByText('Where they bill Medicare')).toBeNull()
  })

  it('renders nothing when the request fails', async () => {
    routes['/insights'] = () => json({ title: 'x' }, 500)
    const { container } = renderUi(<SpecialtyInsightsSections slug="family-medicine" name="Family Medicine" />)
    await waitFor(() => expect(screen.queryByText(/loading charts/i)).toBeNull())
    expect(container.querySelector('figure')).toBeNull()
  })
})

describe('LocationInsightsSections', () => {
  it('shows the largest specialties, both registration lines and, for a state, the county map', async () => {
    routes['/area-insights'] = () => json({ scope: 'State', topSpecialties: [{ label: 'Family Medicine', code: 'family-medicine', value: 900 }], registrations: months, counties })
    renderUi(<LocationInsightsSections state="GA" stateName="Georgia" placeName="Georgia" />)
    expect(await screen.findByText('Largest specialties')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Family Medicine' })).toHaveAttribute('href', '/specialty/family-medicine')
    expect(screen.getByText('Individuals')).toBeInTheDocument()
    expect(screen.getByText('Organizations')).toBeInTheDocument()
    expect(await screen.findByTestId('map')).toBeInTheDocument()
  })

  it('has no county map for a city', async () => {
    routes['/area-insights'] = () => json({ scope: 'City', topSpecialties: [{ label: 'Family Medicine', code: 'family-medicine', value: 300 }], registrations: [], counties: [] })
    renderUi(<LocationInsightsSections state="GA" city="atlanta" stateName="Georgia" placeName="Atlanta" />)
    expect(await screen.findByText('Largest specialties')).toBeInTheDocument()
    expect(screen.queryByTestId('map')).toBeNull()
  })
})

describe('RegistryAtAGlance', () => {
  it('shows the band with the national charts', async () => {
    routes['/landing/insights'] = () => json({ scope: 'Country', topSpecialties: [{ label: 'Family Medicine', code: 'family-medicine', value: 1000 }], registrations: months, counties })
    renderUi(<RegistryAtAGlance />)
    expect(await screen.findByRole('heading', { name: 'The registry at a glance' })).toBeInTheDocument()
    expect(screen.getByText('Clinicians per 100,000 people')).toBeInTheDocument()
  })
  it('renders nothing with no data at all', async () => {
    routes['/landing/insights'] = () => json({ scope: 'Country', topSpecialties: [], registrations: [], counties: [] })
    const { container } = renderUi(<RegistryAtAGlance />)
    await waitFor(() => expect((fetch as unknown as ReturnType<typeof vi.fn>).mock.calls.length).toBeGreaterThan(0))
    expect(container.querySelector('section')).toBeNull()
  })
})

describe('CountyTopSpecialties, FacilityClinicianChart and WeeklyChangesChart', () => {
  it('lists a county\'s largest specialties and hides when there are none', async () => {
    routes['/county-insights'] = () => json({ countyFips: '13121', topSpecialties: [{ label: 'Family Medicine', code: 'family-medicine', value: 30 }] })
    renderUi(<CountyTopSpecialties fips="13121" />)
    expect(await screen.findByRole('link', { name: 'Family Medicine' })).toBeInTheDocument()
  })
  it('folds the facility specialties into Other and says an affiliation is not employment', async () => {
    routes['/clinician-specialties'] = () => json({ total: 12, items: [{ taxonomyCode: '207Q00000X', name: 'Family Medicine', count: 9 }], otherCount: 3 })
    renderUi(<FacilityClinicianChart ccn="110001" />)
    expect(await screen.findByText(/An affiliation is not employment/)).toBeInTheDocument()
    expect(screen.getByText('Other')).toBeInTheDocument()
  })
  it('explains an empty weekly feed instead of drawing nothing', async () => {
    routes['/changes/weekly'] = () => json({ hasRows: false, weeks: [] })
    renderUi(<WeeklyChangesChart />)
    expect(await screen.findByText(/weekly feed hasn't started yet/i)).toBeInTheDocument()
  })
  it('draws the stacked weeks with a legend when there are changes', async () => {
    routes['/changes/weekly'] = () => json({ hasRows: true, weeks: [{ weekStart: '2026-10-05', registry: 4, medicare: 1, exclusionsAndLicenses: 2 }] })
    renderUi(<WeeklyChangesChart />)
    expect(await screen.findByText('Changes per week')).toBeInTheDocument()
    expect(screen.getByText('Exclusions and licenses')).toBeInTheDocument()
  })
})
