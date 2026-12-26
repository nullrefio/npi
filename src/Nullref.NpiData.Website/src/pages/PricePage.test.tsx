// @vitest-environment jsdom
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import PricePage from './PricePage'

const webgl = vi.hoisted(() => ({ value: false }))
vi.mock('../lib/webgl', () => ({ supportsWebGL: () => webgl.value }))
vi.mock('../components/ShortageMap', async () => {
  const React = await import('react')
  return {
    ShortageMap: (props: { index: ReadonlyMap<string, unknown>; onSelect: (f: string | null) => void }) =>
      React.createElement(
        'button',
        { 'data-testid': 'map', 'data-colored': props.index.size, onClick: () => props.onSelect('48453') },
        'map',
      ),
  }
})

const square = (id: string, name: string, state: string) => ({
  type: 'Feature',
  properties: { GEOID: id, NAME: name, STUSPS: state },
  geometry: { type: 'Polygon', coordinates: [[[-85, 33], [-84, 33], [-84, 34], [-85, 33]]] },
})
const geo = {
  type: 'FeatureCollection',
  features: [square('13121', 'Fulton', 'GA'), square('48453', 'Travis', 'TX'), square('17031', 'Cook', 'IL')],
}

const locality = (carrier: string, code: string, name: string, state: string, nf: number | null, f: number | null, pnf: number | null, pf: number | null) => ({
  carrierNumber: carrier, localityCode: code, name, state, countyCount: 1,
  nonFacilityAmount: nf, facilityAmount: f, previousNonFacilityAmount: pnf, previousFacilityAmount: pf,
})
const schedule = {
  hcpcsCode: '99213',
  year: 2026,
  previousYear: 2025,
  years: [2026, 2025],
  description: 'Established patient office or other outpatient visit, 20-29 minutes',
  localities: [
    locality('10212', '01', 'ATLANTA', 'GA', 90, 55, 88, 54),
    locality('06102', '16', 'CHICAGO', 'IL', 95, 58, 94, 57),
    locality('04412', '99', 'REST OF TEXAS', 'TX', 85, null, null, null),
  ],
}
const countyAmounts = {
  items: [
    { countyFips: '13121', carrierNumber: '10212', localityCode: '01', nonFacilityAmount: 90, facilityAmount: 55 },
    { countyFips: '48453', carrierNumber: '04412', localityCode: '99', nonFacilityAmount: 85, facilityAmount: null },
    { countyFips: '17031', carrierNumber: '06102', localityCode: '16', nonFacilityAmount: 95, facilityAmount: 58 },
  ],
}

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

function stubApi() {
  vi.stubGlobal(
    'fetch',
    vi.fn(async (url: string) => {
      if (url.includes('/fee-schedule/99213/county-amounts')) return json(countyAmounts)
      if (url.includes('/fee-schedule/99213')) return json(schedule)
      if (url.includes('/fee-schedule/')) return json({ title: 'Not found' }, 404)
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

/** The summary line under the controls (other regions are live too, so the role alone is ambiguous). */
const summaryLine = () => document.querySelector('.shortage-status') as HTMLElement

function setup(path = '/price/99213') {
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter initialEntries={[path]}>
        <Where />
        <Routes>
          <Route path="/price/:hcpcsCode?" element={<PricePage />} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

beforeEach(() => {
  webgl.value = false
})
afterEach(() => vi.unstubAllGlobals())

describe('PricePage', () => {
  it('lists the localities with the amount, the previous year and the change, and summarizes the range', async () => {
    stubApi()
    setup()
    const table = await screen.findByRole('table')
    const rows = within(table).getAllByRole('row').slice(1)
    expect(rows.map((r) => within(r).getByRole('rowheader').textContent)).toEqual(['ATLANTA', 'CHICAGO', 'REST OF TEXAS'])
    const atlanta = within(rows[0]).getAllByRole('cell').map((c) => c.textContent)
    expect(atlanta).toEqual(['GA', '1', '$90.00', '$88.00', '+2.3%'])
    // a locality with no previous year shows no change rather than a guess
    expect(within(rows[2]).getAllByRole('cell').map((c) => c.textContent)).toEqual(['TX', '1', '$85.00', 'Not paid', ''])
    expect(summaryLine()).toHaveTextContent('2026: 3 payment localities. Lowest $85.00, median $90.00, highest $95.00')
    expect(screen.getByText(/Established patient office/)).toBeInTheDocument()
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Medicare price for 99213')
  })

  it('switches to the facility amount through the URL and says when a locality is not paid', async () => {
    stubApi()
    setup()
    await screen.findByRole('table')
    await userEvent.click(screen.getByRole('radio', { name: 'Hospital or other facility' }))
    await waitFor(() => expect(screen.getByTestId('where')).toHaveTextContent('setting=Facility'))
    const rows = within(await screen.findByRole('table')).getAllByRole('row').slice(1)
    expect(within(rows[2]).getAllByRole('cell')[2]).toHaveTextContent('Not paid')
    expect(summaryLine()).toHaveTextContent('2 payment localities. Lowest $55.00, median $56.50, highest $58.00')
  })

  it('offers the years that are loaded and asks the API for the chosen one', async () => {
    stubApi()
    setup()
    await screen.findByRole('table')
    await userEvent.selectOptions(screen.getByLabelText('Year'), '2025')
    await waitFor(() => expect(screen.getByTestId('where')).toHaveTextContent('year=2025'))
    const calls = (fetch as unknown as { mock: { calls: string[][] } }).mock.calls.map((c) => c[0])
    expect(calls.some((u) => u.includes('/fee-schedule/99213?year=2025'))).toBe(true)
  })

  it('colors the map and says which locality a selected county is in', async () => {
    webgl.value = true
    stubApi()
    setup()
    const map = await screen.findByTestId('map')
    await waitFor(() => expect(map).toHaveAttribute('data-colored', '3'))
    await userEvent.click(map)
    expect(await screen.findByText(/Travis, TX: REST OF TEXAS, TX locality, \$85\.00/)).toBeInTheDocument()
    const rows = within(screen.getByRole('table')).getAllByRole('row').slice(1)
    expect(rows[2]).toHaveAttribute('aria-current', 'true')
  })

  it('says in words when the schedule does not price the code', async () => {
    stubApi()
    setup('/price/G0439')
    expect(await screen.findByText(/does not set an amount for G0439/)).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    expect(screen.getByRole('link', { name: /providers who bill G0439/ })).toBeInTheDocument()
  })

  it('asks for a whole code before navigating', async () => {
    stubApi()
    setup('/price')
    const input = screen.getByLabelText('Procedure or service code')
    await userEvent.type(input, '9921')
    await userEvent.click(screen.getByRole('button', { name: 'Show price' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('five letters or digits')
    await userEvent.type(input, '3')
    await userEvent.click(screen.getByRole('button', { name: 'Show price' }))
    await waitFor(() => expect(screen.getByTestId('where')).toHaveTextContent('/price/99213'))
  })

  it('never shows an AMA code descriptor of its own', async () => {
    stubApi()
    setup()
    await screen.findByRole('table')
    expect(screen.getByText(/belong to the American Medical Association/)).toBeInTheDocument()
  })
  it('shows common services with live amounts and a name search when no code is given', async () => {
    stubApi()
    setup('/price')
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Medicare prices by area')
    expect(screen.getAllByRole('link', { name: /Office visit, established patient \(moderate\)/ }).length).toBeGreaterThan(0)
    await waitFor(() => expect(screen.getAllByText('$90.00').length).toBeGreaterThan(0))
    await userEvent.type(screen.getByLabelText(/Search, for example/), 'knee')
    const links = screen.getAllByRole('link').filter((a) => a.getAttribute('href')?.startsWith('/price/'))
    expect(links.map((a) => a.getAttribute('href'))).toEqual(expect.arrayContaining(['/price/27447', '/price/29881', '/price/20610']))
    await userEvent.clear(screen.getByLabelText(/Search, for example/))
    await userEvent.type(screen.getByLabelText(/Search, for example/), 'zzzz')
    expect(screen.getByRole('status')).toHaveTextContent('No common service matches')
  })
  it('starts over: clears the code and the address and shows the common services again', async () => {
    stubApi()
    setup('/price/99213?setting=Facility')
    await screen.findByRole('table')
    await userEvent.click(screen.getByRole('button', { name: 'Start over' }))
    await waitFor(() => expect(screen.getByTestId('where')).toHaveTextContent(/^\/price$/))
    expect(screen.getByLabelText('Procedure or service code')).toHaveValue('')
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Medicare prices by area')
    expect(screen.getByLabelText(/Search, for example/)).toBeInTheDocument()
    await userEvent.type(screen.getByLabelText(/Search, for example/), 'mri')
    await userEvent.click(screen.getByRole('button', { name: 'Clear search' }))
    expect(screen.getByLabelText(/Search, for example/)).toHaveValue('')
  })
})
