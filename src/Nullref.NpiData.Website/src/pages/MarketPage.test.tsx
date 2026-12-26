// @vitest-environment jsdom
import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { marketBrief } from '../test/marketFixture'
import MarketPage from './MarketPage'

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

const specialties = { items: [{ slug: 'family-medicine', name: 'Family Medicine', providerCount: 100 }, { slug: 'nurse-practitioner', name: 'Nurse Practitioner', providerCount: 50 }] }

function Where() {
  const l = useLocation()
  return <p data-testid="where">{l.pathname}</p>
}

function renderAt(path: string) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[path]}>
        <Where />
        <Routes>
          <Route path="/market" element={<MarketPage />} />
          <Route path="/market/:slug" element={<MarketPage />} />
          <Route path="/market/:slug/metro/:cbsa" element={<MarketPage />} />
          <Route path="/market/:slug/county/:fips" element={<MarketPage />} />
          <Route path="/market/:slug/:state" element={<MarketPage />} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

const calls = () => (fetch as unknown as ReturnType<typeof vi.fn>).mock.calls.map((c) => String(c[0]))

describe('MarketPage', () => {
  beforeEach(() => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string) => {
        if (url.includes('/market/specialties')) return json(specialties)
        if (url.includes('/market/unknown-specialty')) return json({ title: 'Not found' }, 404)
        if (url.includes('/market/family-medicine')) return json(marketBrief())
        return json({}, 404)
      }),
    )
  })
  afterEach(() => vi.unstubAllGlobals())

  it('the hub lists the specialties and opens the chosen brief', async () => {
    renderAt('/market')
    expect(await screen.findByRole('heading', { name: 'Market briefs', level: 1 })).toBeTruthy()
    expect(await screen.findByRole('link', { name: 'Nurse Practitioner' })).toBeTruthy()
    const open = screen.getByRole('button', { name: 'Open the brief' }) as HTMLButtonElement
    expect(open.disabled).toBe(true)
    fireEvent.change(screen.getByLabelText('Specialty'), { target: { value: 'family-medicine' } })
    fireEvent.change(screen.getByLabelText('State'), { target: { value: 'GA' } })
    fireEvent.click(open)
    await waitFor(() => expect(screen.getByTestId('where').textContent).toBe('/market/family-medicine/ga'))
  })

  it('a brief shows the headline, the sections, the limits and the links', async () => {
    renderAt('/market/family-medicine/county/13121')
    expect(await screen.findByRole('heading', { name: 'Family Medicine in Fulton County, Georgia', level: 1 })).toBeTruthy()
    expect(calls().some((u) => u.includes('/market/family-medicine?county=13121'))).toBe(true)
    expect(screen.getByText(/never a clinician/i)).toBeTruthy()
    expect(screen.getAllByText('39.4').length).toBeGreaterThan(0)
    expect(screen.getByText('clinicians per 100,000 residents')).toBeTruthy()
    expect(screen.getByText('Supply')).toBeTruthy()
    expect(screen.getByText('Years since graduation')).toBeTruthy()
    expect(screen.getByText('Pay')).toBeTruthy()
    expect(screen.getByRole('heading', { name: 'Demand context' })).toBeTruthy()
    expect(screen.getByRole('heading', { name: 'Medicare activity' })).toBeTruthy()
    expect(screen.getAllByText(/billing is not employment/i).length).toBeGreaterThan(0)
    expect(screen.getByRole('link', { name: 'Find these clinicians' })).toBeTruthy()
    expect(screen.getByRole('link', { name: 'County shortage details' }).getAttribute('href')).toBe('/shortage-areas/13121')
    expect(screen.getByRole('button', { name: 'Download market brief (PDF)' })).toBeTruthy()
    // every figure has a table equivalent behind the chart's Table toggle
    expect(screen.getAllByRole('button', { name: 'Table' }).length).toBeGreaterThanOrEqual(4)
  })

  it('a state brief offers the state picker and the full organization list', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => json(marketBrief({ area: { level: 'State', code: 'GA', name: 'Georgia', state: 'GA', countyCount: 159 } }))))
    renderAt('/market/family-medicine/ga')
    expect(await screen.findByRole('heading', { name: 'Family Medicine in Georgia', level: 1 })).toBeTruthy()
    const all = screen.getByRole('link', { name: 'See the full list of organizations' })
    expect(all.getAttribute('href')).toBe('/organizations?taxonomyCode=207Q00000X&state=GA')
    fireEvent.change(screen.getByLabelText('State'), { target: { value: 'TX' } })
    await waitFor(() => expect(screen.getByTestId('where').textContent).toBe('/market/family-medicine/tx'))
  })

  it('says so for an unknown specialty, and does not ask the API for a malformed address', async () => {
    renderAt('/market/unknown-specialty')
    expect(await screen.findByText(/not in our data/i)).toBeTruthy()
    renderAt('/market/family-medicine/georgia')
    expect(await screen.findByText(/not a market brief/i)).toBeTruthy()
    expect(calls().some((u) => u.includes('georgia'))).toBe(false)
  })

  it('shows what is missing instead of inventing it', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => json(marketBrief({ pay: null, billing: null, medicare: null, demand: null }))))
    renderAt('/market/family-medicine')
    expect(await screen.findByRole('heading', { level: 1 })).toBeTruthy()
    expect(screen.getByText(/no pay figures/i)).toBeTruthy()
    expect(screen.getByText(/no organization in the cms reassignment data/i)).toBeTruthy()
    expect(screen.queryByRole('heading', { name: 'Medicare activity' })).toBeNull()
  })

  it('shows a load error without stub data', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => json({ title: 'Boom' }, 500)))
    renderAt('/market/family-medicine')
    expect(await screen.findByText(/could not load this market brief/i)).toBeTruthy()
  })
})
