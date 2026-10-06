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
        'data-coloured': props.index.size,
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

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

function stubApi(overrides: Partial<Record<string, () => Response>> = {}) {
  vi.stubGlobal(
    'fetch',
    vi.fn(async (url: string) => {
      const key = Object.keys(overrides).find((k) => url.includes(k))
      if (key) return overrides[key]!()
      if (url.includes('county-summary')) return json(summary)
      if (url.includes('/shortage-area/county/13121')) return json(detail)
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

  it('draws the map when WebGL is available and gives it the coloured counties and the selection', async () => {
    webgl.value = true
    stubApi()
    setup('/shortage-areas/13121')
    const map = await screen.findByTestId('map')
    expect(map).toHaveAttribute('data-coloured', '3')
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
})
