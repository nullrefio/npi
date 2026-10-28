// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import OrganizationPage from './OrganizationPage'
import OrganizationsPage from './OrganizationsPage'

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

const org = {
  npi: '1000000001',
  name: 'ACME PRIMARY CARE',
  city: 'ATLANTA',
  state: 'GA',
  clinicianCount: 2,
  specialtyCount: 1,
  stateCount: 1,
  specialties: [{ code: '207Q00000X', label: 'Family Medicine', count: 2 }],
  credentials: [{ code: 'MD', label: 'MD', count: 2 }],
  states: [{ code: 'GA', label: 'GA', count: 2 }],
  zips: [],
  hospitals: [{ ccn: '110001', name: 'PEACHTREE GENERAL', state: 'GA', clinicianCount: 2 }],
  enrollment: null,
  computedAt: '2026-10-01T00:00:00Z',
}
const clinician = { npi: '1000000010', entityType: 'Individual', displayName: 'JANE SMITH', status: 'Active', primaryTaxonomy: 'Family Medicine' }
const page = (items: unknown[]) => ({ items, totalItems: items.length, pageNumber: 1, pageSize: 25, totalPages: 1, sortableFields: [], isLastPage: true })

function renderAt(path: string) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[path]}>
        <Routes>
          <Route path="/organization/:npi" element={<OrganizationPage />} />
          <Route path="/organizations" element={<OrganizationsPage />} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('OrganizationPage', () => {
  beforeEach(() => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string) => {
        if (url.includes('/organization/leaderboard')) return json(page([{ npi: '1000000001', name: 'ACME PRIMARY CARE', city: 'ATLANTA', state: 'GA', clinicianCount: 2 }]))
        if (url.includes('/organization/1000000001/clinicians')) return json(page([clinician]))
        if (url.includes('/organization/1000000001')) return json(org)
        if (url.includes('/organization/')) return json({ title: 'Not found' }, 404)
        if (url.includes('/area/supply-group')) return json({ items: [{ name: 'Primary care' }] })
        return json({}, 404)
      }),
    )
  })
  afterEach(() => vi.unstubAllGlobals())

  it('shows the counts, the charts, the limit sentence and the clinicians', async () => {
    renderAt('/organization/1000000001')
    expect(await screen.findByRole('heading', { name: 'Acme Primary Care', level: 1 })).toBeTruthy()
    expect(screen.getByText(/not who employs them/i)).toBeTruthy()
    expect(screen.getByText('By specialty')).toBeTruthy()
    expect(screen.getAllByText('Family Medicine').length).toBeGreaterThan(0)
    expect(await screen.findByRole('link', { name: /Peachtree General/i })).toBeTruthy()
    expect(await screen.findByText(/Smith/)).toBeTruthy()
  })

  it('says so when nobody bills through the NPI', async () => {
    renderAt('/organization/1000000099')
    expect(await screen.findByText(/no clinicians bill medicare through this npi/i)).toBeTruthy()
  })

  it('does not ask the API for a malformed NPI', async () => {
    renderAt('/organization/12')
    expect(await screen.findByText(/no clinicians bill medicare through this npi/i)).toBeTruthy()
    expect((fetch as unknown as ReturnType<typeof vi.fn>).mock.calls.some((c) => String(c[0]).includes('/organization/12'))).toBe(false)
  })

  it('shows a load error without stub data', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => json({ title: 'Boom' }, 500)))
    renderAt('/organization/1000000001')
    expect(await screen.findByText(/could not load this organization/i)).toBeTruthy()
  })
})

describe('OrganizationsPage', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('lists the leaderboard with a link to each organization', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string) =>
        url.includes('/organization/leaderboard')
          ? json(page([{ npi: '1000000001', name: 'ACME PRIMARY CARE', city: 'ATLANTA', state: 'GA', clinicianCount: 2 }]))
          : json({ items: [] }),
      ),
    )
    renderAt('/organizations')
    const links = await screen.findAllByRole('link', { name: 'Acme Primary Care' })
    expect(links[0].getAttribute('href')).toBe('/organization/1000000001')
    expect(screen.getByText(/not who employs them/i)).toBeTruthy()
  })

  it('shows an empty state', async () => {
    vi.stubGlobal('fetch', vi.fn(async (url: string) => (url.includes('/organization/leaderboard') ? json(page([])) : json({ items: [] }))))
    renderAt('/organizations')
    expect(await screen.findByText(/no organization matches/i)).toBeTruthy()
  })

  it('shows an error', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => json({ title: 'Boom' }, 500)))
    renderAt('/organizations')
    expect(await screen.findByText(/could not load the organizations/i)).toBeTruthy()
  })
})
