// @vitest-environment jsdom
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import ShortageMapPage from './ShortageMapPage'

const webgl = vi.hoisted(() => ({ value: false }))
vi.mock('../lib/webgl', () => ({ supportsWebGL: () => webgl.value }))
vi.mock('../components/ShortageMap', async () => {
  const React = await import('react')
  return {
    ShortageMap: (props: { selected: string | null; index: ReadonlyMap<string, unknown> }) =>
      React.createElement('div', {
        'data-testid': 'map',
        'data-selected': props.selected ?? '',
        'data-colored': props.index.size,
      }),
  }
})

const square = (id: string, name: string, state: string) => ({
  type: 'Feature',
  properties: { GEOID: id, NAME: name, STUSPS: state },
  geometry: {
    type: 'Polygon',
    coordinates: [
      [
        [-85, 33],
        [-84, 33],
        [-84, 34],
        [-85, 33],
      ],
    ],
  },
})
const geo = {
  type: 'FeatureCollection',
  features: [
    square('13121', 'Fulton', 'GA'),
    square('48201', 'Harris', 'TX'),
    square('48453', 'Travis', 'TX'),
    square('17031', 'Cook', 'IL'),
  ],
}
const summary = {
  items: [
    { countyFips: '13121', layer: 'PrimaryCare', designationCount: 2, score: 17 },
    { countyFips: '48201', layer: 'PrimaryCare', designationCount: 1, score: 22 },
    { countyFips: '48453', layer: 'PrimaryCare', designationCount: 1, score: null },
    { countyFips: '48201', layer: 'Dental', designationCount: 1, score: 14 },
  ],
}
const detail = {
  countyFips: '13121',
  countyName: 'Fulton County',
  designations: [
    {
      layer: 'PrimaryCare',
      designationId: '1139999991',
      name: 'Fulton County',
      designationType: 'Geographic',
      status: 'Designated',
      score: 17,
      isRural: false,
    },
    {
      layer: 'MedicallyUnderserved',
      designationId: '00871',
      name: 'Fulton MUA',
      designationType: 'Mua',
      status: 'Designated',
      score: 55.2,
      isRural: null,
    },
  ],
  activeProviderCount: 1234,
  topSpecialties: [
    { taxonomyCode: '207Q00000X', displayName: 'Family Medicine', providerCount: 99 },
  ],
}

const primarySupply = {
  items: [
    { countyFips: '13121', providerCount: 600, per100k: 56.2 },
    { countyFips: '48201', providerCount: 900, per100k: 19.1 },
    { countyFips: '48453', providerCount: 0, per100k: 0 },
    { countyFips: '17031', providerCount: 5, per100k: null },
  ],
}
const dentalSupply = { items: [{ countyFips: '13121', providerCount: 300, per100k: 28.1 }] }
const area = {
  countyFips: '13121',
  countyName: 'Fulton County',
  demographics: { surveyYear: 2023, population: 1066710, medianHouseholdIncome: 87000, percentUninsured: 11.2 },
  cbsa: { cbsaCode: '12060', cbsaTitle: 'Atlanta-Sandy Springs-Roswell, GA', metroType: 'Metro' },
  supply: [{ taxonomyGroup: 'Primary care', providerCount: 600, per100k: 56.2, statePer100k: 61.8 }],
  wages: [
    { socCode: '29-1171', occupationTitle: 'Nurse Practitioners', areaName: 'Atlanta, GA', year: 2024, annualMedian: 122180 },
  ],
}

const marketMetric = (metric: string) => ({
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

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

function stubApi(overrides: Partial<Record<string, () => Response>> = {}) {
  vi.stubGlobal(
    'fetch',
    vi.fn(async (url: string) => {
      const key = Object.keys(overrides).find((k) => url.includes(k))
      if (key) return overrides[key]!()
      if (url.includes('county-summary')) return json(summary)
      if (url.includes('/area/supply-group')) return json({ items: [{ name: 'Primary care' }, { name: 'Dentistry' }] })
      if (url.includes('/area/county-supply'))
        return json(url.includes('Dentistry') ? dentalSupply : primarySupply)
      if (url.includes('/area/13121')) return json(area)
      if (url.includes('/shortage-area/county/13121')) return json(detail)
      if (url.includes('/map-point/hrsa340b'))
        return json({ items: [{ id: 'DSH110001', name: 'Peachtree General', detail: 'DSH', city: 'Atlanta', state: 'GA', ccn: '110001', latitude: 33.88, longitude: -84.377 }, { id: 'FQHC30001', name: 'Austin Community Health Center', detail: 'CH', city: 'Austin', state: 'TX', latitude: 30.27, longitude: -97.742 }] })
      if (url.includes('/map-point/vafacilities'))
        return json({ items: [{ id: 'vha_508', name: 'Atlanta VA Medical Center', detail: 'VAMC', city: 'Decatur', state: 'GA', latitude: 33.79, longitude: -84.31 }] })
      if (url.includes('/market/specialties'))
        return json({ items: [{ slug: 'family-medicine', name: 'Family Medicine', providerCount: 120 }, { slug: 'dentist', name: 'Dentist', providerCount: 80 }] })
      if (url.includes('/market/metric')) {
        const m = new URL(url, 'http://x').searchParams.get('metric')
        return json(marketMetric(m ?? ''))
      }
      if (url.endsWith('/feature')) return json({ recruiterSignals: false })
      if (url.includes('us-counties')) return json(geo)
      if (url.includes('us-states')) return json({ type: 'FeatureCollection', features: [] })
      return json({ title: 'Not found' }, 404)
    }),
  )
}

function Where() {
  const l = useLocation()
  return <p data-testid="where">{l.pathname + l.search}</p>
}

function setup(path = '/shortage-areas') {
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <MemoryRouter initialEntries={[path]}>
        <Where />
        <Routes>
          <Route path="/shortage-areas/:fips?" element={<ShortageMapPage />} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

beforeEach(() => {
  webgl.value = false
})
afterEach(() => vi.unstubAllGlobals())

describe('ShortageMapPage', () => {
  it('lists the counties of the layer worst first in the table, with a count in the status line', async () => {
    stubApi()
    setup()
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent(
      'Health professional shortage areas',
    )
    const table = await screen.findByRole('table')
    const rows = within(table).getAllByRole('row').slice(1)
    expect(rows.map((r) => within(r).getAllByRole('rowheader')[0].textContent)).toEqual([
      'Harris',
      'Fulton',
      'Travis',
    ])
    expect(screen.getByRole('status')).toHaveTextContent(
      '3 counties have a primary care designation.',
    )
    expect(within(rows[2]).getByText('Not stated')).toBeInTheDocument()
  })

  it('switches layer through the URL and keeps the table in step', async () => {
    stubApi()
    setup()
    await screen.findByRole('table')
    await userEvent.click(screen.getByRole('radio', { name: 'Dental health' }))
    await waitFor(() => expect(screen.getByTestId('where')).toHaveTextContent('discipline=Dental'))
    const rows = within(await screen.findByRole('table'))
      .getAllByRole('row')
      .slice(1)
    expect(rows).toHaveLength(1)
    expect(within(rows[0]).getByRole('button', { name: 'Harris' })).toBeInTheDocument()
  })

  it('shows providers per 100,000 people in its own layer, fewest first, and leaves a county without a rate out', async () => {
    stubApi()
    setup('/shortage-areas?discipline=Supply')
    const table = await screen.findByRole('table')
    const rows = within(table).getAllByRole('row').slice(1)
    expect(rows.map((r) => within(r).getAllByRole('rowheader')[0].textContent)).toEqual([
      'Travis',
      'Harris',
      'Fulton',
    ])
    expect(within(rows[0]).getByText('0.0')).toBeInTheDocument()
    expect(screen.getByRole('status')).toHaveTextContent(
      '3 counties have a primary care provider rate.',
    )
    expect(screen.getByText(/not combined with the HRSA scores/)).toBeInTheDocument()
    expect(screen.getByRole('list', { name: /Map legend: Primary care per 100,000/ })).toBeInTheDocument()
  })

  it('changes the field of the supply layer through the URL', async () => {
    stubApi()
    setup('/shortage-areas?discipline=Supply')
    await screen.findByRole('table')
    await userEvent.selectOptions(await screen.findByLabelText('Field'), 'Dentistry')
    await waitFor(() =>
      expect(screen.getByTestId('where')).toHaveTextContent('discipline=Supply&supplyGroup=Dentistry'),
    )
    await waitFor(() => expect(within(screen.getByRole('table')).getAllByRole('row')).toHaveLength(2))
  })

  it('falls back to the default field when the address names one that does not exist', async () => {
    stubApi()
    setup('/shortage-areas?discipline=Supply&supplyGroup=Nope')
    await screen.findByRole('table')
    expect(await screen.findByLabelText('Field')).toHaveValue('Primary care')
  })

  it('shows the county as a place in the panel: population, metro area, rate against the state, and a wage that is not a provider’s pay', async () => {
    stubApi()
    setup('/shortage-areas/13121')
    const panel = await screen.findByRole('complementary')
    expect(await within(panel).findByText(/Population: 1,066,710/)).toBeInTheDocument()
    expect(within(panel).getByText(/Median household income: \$87,000/)).toBeInTheDocument()
    expect(within(panel).getByText(/Atlanta-Sandy Springs-Roswell, GA/)).toBeInTheDocument()
    expect(within(panel).getByText(/56 per 100,000 people \(the state: 62\)/)).toBeInTheDocument()
    expect(within(panel).getByText(/not any provider’s pay/)).toBeInTheDocument()
  })

  it('still shows the designations when the area data cannot be loaded', async () => {
    stubApi({ '/area/13121': () => json({ title: 'down' }, 500) })
    setup('/shortage-areas/13121')
    const panel = await screen.findByRole('complementary')
    expect(await within(panel).findByText(/1,234 active providers/)).toBeInTheDocument()
    expect(within(panel).queryByText(/Population:/)).not.toBeInTheDocument()
  })

  it('filters the table to a state', async () => {
    stubApi()
    setup()
    await screen.findByRole('table')
    await userEvent.selectOptions(screen.getByLabelText('State'), 'TX')
    const rows = within(screen.getByRole('table')).getAllByRole('row').slice(1)
    expect(rows).toHaveLength(2)
  })

  it('opens the county panel from a row and links into the provider search', async () => {
    stubApi()
    setup()
    await userEvent.click(await screen.findByRole('button', { name: 'Fulton' }))
    await waitFor(() =>
      expect(screen.getByTestId('where')).toHaveTextContent('/shortage-areas/13121'),
    )
    const panel = await screen.findByRole('complementary')
    expect(
      await within(panel).findByRole('heading', { level: 2, name: /Fulton County/ }),
    ).toBeInTheDocument()
    expect(within(panel).getByText(/1,234 active providers/)).toBeInTheDocument()
    expect(within(panel).getByText(/Geographic, Designated, score 17/)).toBeInTheDocument()
    expect(within(panel).getByText(/Designated, index 55.2/)).toBeInTheDocument()
    expect(
      within(panel).getByRole('link', { name: 'Find providers in this county' }),
    ).toHaveAttribute('href', '/search?countyFipsFilter=13121')
    expect(within(panel).getByRole('link', { name: 'Family Medicine' })).toHaveAttribute(
      'href',
      '/search?taxonomyFilter=207Q00000X&countyFipsFilter=13121',
    )
  })

  it('opens a county straight from the address, and closes it with the button and with Escape', async () => {
    stubApi()
    setup('/shortage-areas/13121?discipline=Dental')
    const panel = await screen.findByRole('complementary')
    expect(within(panel).getByRole('heading', { level: 2 })).toBeInTheDocument()
    await userEvent.click(within(panel).getByRole('button', { name: /Close/ }))
    await waitFor(() =>
      expect(screen.getByTestId('where')).toHaveTextContent(
        /^\/shortage-areas\?discipline=Dental$/,
      ),
    )
    expect(screen.queryByRole('complementary')).not.toBeInTheDocument()

    await userEvent.click(await screen.findByRole('button', { name: 'Harris' }))
    await screen.findByRole('complementary')
    await userEvent.keyboard('{Escape}')
    await waitFor(() => expect(screen.queryByRole('complementary')).not.toBeInTheDocument())
  })

  it('says a county with no designation has none, rather than showing nothing', async () => {
    stubApi({
      '/shortage-area/county/13121': () =>
        json({ ...detail, designations: [], topSpecialties: [], activeProviderCount: 0 }),
    })
    setup('/shortage-areas/13121')
    expect(
      await screen.findByText(
        /No HRSA shortage or medically underserved designation covering this county/,
      ),
    ).toBeInTheDocument()
  })

  it('draws the map when WebGL is available and gives it the colored counties and the selection', async () => {
    webgl.value = true
    stubApi()
    setup('/shortage-areas/13121')
    const map = await screen.findByTestId('map')
    expect(map).toHaveAttribute('data-colored', '3')
    expect(map).toHaveAttribute('data-selected', '13121')
    expect(screen.getByRole('button', { name: 'Reset view' })).toBeEnabled()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Table' }))
    expect(await screen.findByRole('table')).toBeInTheDocument()
  })

  it('shows the API message and a retry when the data cannot load', async () => {
    stubApi({ 'county-summary': () => json({ title: 'Too many requests' }, 429) })
    setup()
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Too many searches. Wait a moment and try again.',
    )
    expect(screen.getByRole('button', { name: 'Try again' })).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  describe('marker layers', () => {
    const markerCalls = () =>
      (fetch as unknown as ReturnType<typeof vi.fn>).mock.calls.filter(([u]) => String(u).includes('/map-point/'))

    it('loads nothing until a layer is switched on, then lists its markers with links', async () => {
      stubApi()
      setup()
      await screen.findByRole('table')
      expect(markerCalls()).toHaveLength(0)
      expect(screen.queryByRole('region', { name: 'Markers' })).toBeNull()

      await userEvent.click(screen.getByRole('checkbox', { name: '340B covered entities' }))
      const panel = await screen.findByRole('region', { name: 'Markers' })
      await within(panel).findByText(/2 shown/)
      expect(markerCalls()).toHaveLength(1)
      expect(screen.getByTestId('where')).toHaveTextContent('points=hrsa340b')

      // the list is the non-map route to every marker; a 340B entity with a CCN links to its hospital, one without does not
      await userEvent.click(within(panel).getByText(/340B covered entities as a list/))
      expect(within(panel).getByRole('link', { name: 'Peachtree General' })).toHaveAttribute('href', '/facility/110001')
      expect(within(panel).queryByRole('link', { name: 'Austin Community Health Center' })).toBeNull()
      expect(within(panel).getByText('Austin Community Health Center')).toBeInTheDocument()
    })

    it('opens with the layers a link asks for, and switching one off drops it from the address', async () => {
      stubApi()
      setup('/shortage-areas?points=vafacilities')
      const panel = await screen.findByRole('region', { name: 'Markers' })
      await within(panel).findByText(/1 shown/)
      expect(screen.getByRole('checkbox', { name: 'VA facilities' })).toBeChecked()

      await userEvent.click(screen.getByRole('checkbox', { name: 'VA facilities' }))
      await waitFor(() => expect(screen.queryByRole('region', { name: 'Markers' })).toBeNull())
      expect(screen.getByTestId('where')).not.toHaveTextContent('points=')
    })

    it('says so when a layer cannot be loaded, without breaking the map', async () => {
      stubApi({ '/map-point/vafacilities': () => json({ title: 'Server error' }, 500) })
      setup('/shortage-areas?points=vafacilities')
      const panel = await screen.findByRole('region', { name: 'Markers' })
      await within(panel).findByText(/could not load/)
      expect(screen.getByRole('table')).toBeInTheDocument()
    })
  })
})

describe('ShortageMapPage opportunity layer', () => {
  it('lists the counties that have a value, lowest supply gap first, and leaves the uncolored ones out', async () => {
    stubApi()
    setup('/shortage-areas?discipline=Market&slug=family-medicine')
    const table = await screen.findByRole('table')
    const rows = within(table).getAllByRole('row').slice(1)
    expect(rows.map((r) => within(r).getAllByRole('rowheader')[0].textContent)).toEqual(['Harris', 'Fulton'])
    expect(within(rows[0]).getByText('30% of national')).toBeInTheDocument()
    expect(screen.getByRole('status')).toHaveTextContent('2 counties have a supply gap figure for family medicine.')
    expect(screen.getByRole('list', { name: /Map legend: supply gap, Family Medicine/ })).toBeInTheDocument()
    expect(screen.getAllByText(/never a clinician/).length).toBeGreaterThan(0)
  })

  it('switches metric through the URL and ranks the highest first for the shares', async () => {
    stubApi()
    setup('/shortage-areas?discipline=Market&slug=family-medicine')
    await screen.findByRole('table')
    await userEvent.selectOptions(await screen.findByLabelText('Metric'), 'RetirementExposure')
    await waitFor(() => expect(screen.getByTestId('where')).toHaveTextContent('metric=RetirementExposure'))
    await waitFor(() => {
      const rows = within(screen.getByRole('table')).getAllByRole('row').slice(1)
      expect(rows.map((r) => within(r).getAllByRole('rowheader')[0].textContent)).toEqual(['Fulton', 'Harris'])
      expect(within(rows[0]).getByText('40.0%')).toBeInTheDocument()
    })
  })

  it('offers the licensed-in-3+-states metric only while the recruiter signals are on', async () => {
    stubApi()
    setup('/shortage-areas?discipline=Market&slug=family-medicine')
    const metric = await screen.findByLabelText('Metric')
    expect(within(metric).queryByRole('option', { name: 'Licensed in 3+ states' })).toBeNull()
    expect(within(metric).getAllByRole('option')).toHaveLength(4)
  })

  it('shows the metric in the county panel with a link to the market brief of the specialty', async () => {
    stubApi()
    setup('/shortage-areas/13121?discipline=Market&slug=family-medicine')
    const panel = await screen.findByRole('complementary')
    expect(await within(panel).findByText('150% of national')).toBeInTheDocument()
    expect(within(panel).getByRole('link', { name: 'Open the market brief' })).toHaveAttribute(
      'href',
      '/market/family-medicine/county/13121',
    )
  })

  it('says so when a county has no value and offers no brief link for a whole field', async () => {
    stubApi()
    setup('/shortage-areas/48453?discipline=Market')
    const panel = await screen.findByRole('complementary')
    expect(await within(panel).findByText('Not shown')).toBeInTheDocument()
    expect(within(panel).queryByRole('link', { name: 'Open the market brief' })).toBeNull()
  })

  it('falls back to the default metric and the field for an address it does not know', async () => {
    stubApi()
    setup('/shortage-areas?discipline=Market&metric=Nope&slug=not-a-specialty')
    expect(await screen.findByLabelText('Metric')).toHaveValue('SupplyGap')
    await waitFor(() => expect(screen.getByLabelText('Specialty')).toHaveValue(''))
  })
})
