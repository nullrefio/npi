// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import OwnerPage from './OwnerPage'
import OwnershipPage from './OwnershipPage'

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

const flags = ['PrivateEquity', 'HoldingCompany', 'Reit', 'ForProfit', 'NonProfit'].map((flag) => ({
  flag, facilityType: 'Hospital', yes: flag === 'PrivateEquity' ? 1 : 0, no: 1, notPublished: 2,
}))
const summary = { facilityCount: 4, types: [{ facilityType: 'Hospital', count: 4 }], flags }
const ownerRow = {
  ownerPacId: '0100000001', name: 'FIXTURE HEALTH HOLDINGS LLC', facilityCount: 2, isPrivateEquity: false, isHoldingCompany: true,
  isReit: false, isForProfit: true, isNonProfit: false, types: [{ facilityType: 'Hospital', count: 2 }],
}
const page = (items: unknown[]) => ({ items, totalItems: items.length, pageNumber: 1, pageSize: 25, totalPages: 1, sortableFields: [], isLastPage: true })
const owner = {
  ownerPacId: '0100000001', name: 'FIXTURE HEALTH HOLDINGS LLC', facilityCount: 2, facilitiesTruncated: false,
  isPrivateEquity: false, isHoldingCompany: true, isReit: false, isForProfit: true, isNonProfit: false,
  types: [{ facilityType: 'Hospital', count: 2 }], states: [{ label: 'GA', count: 2 }], roles: [{ label: 'X', count: 2 }],
  facilities: [
    { enrollmentId: 'O1', ccn: '110001', npi: '1', name: 'PEACHTREE GENERAL HOSPITAL', facilityType: 'Hospital', state: 'GA', roleCode: '34', role: '5% OR GREATER DIRECT OWNERSHIP INTEREST', isFinancialInterest: true, ownershipPercent: 60 },
    { enrollmentId: 'O2', ccn: null, npi: '2', name: 'OTHER HOSPITAL', facilityType: 'Hospital', state: 'GA', roleCode: '40', role: 'OFFICER', isFinancialInterest: false },
  ],
  points: [],
}

function renderAt(path: string) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[path]}>
        <Routes>
          <Route path="/ownership" element={<OwnershipPage />} />
          <Route path="/owner/:pacId" element={<OwnerPage />} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('OwnershipPage', () => {
  beforeEach(() => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string) => {
        if (url.includes('/ownership/summary')) return json(summary)
        if (url.includes('/ownership/owners')) return json(page([ownerRow]))
        if (url.includes('/map-point/ownership')) return json({ items: [] })
        return json({}, 404)
      }),
    )
  })
  afterEach(() => vi.unstubAllGlobals())

  it('shows each flag with yes, no and not published, the neutral sentence and the owners', async () => {
    renderAt('/ownership')
    expect(await screen.findByRole('heading', { name: /who owns medicare-enrolled facilities/i, level: 1 })).toBeTruthy()
    expect(screen.getByText(/says nothing about the quality of care/i)).toBeTruthy()
    expect(await screen.findByText('Private equity company')).toBeTruthy()
    expect(screen.getAllByText(/Not published/).length).toBeGreaterThan(0)
    expect((await screen.findAllByRole('link', { name: /Fixture Health Holdings/i })).length).toBeGreaterThan(0)
  })

  it('shows a load error without stub data', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => json({ title: 'Boom' }, 500)))
    renderAt('/ownership')
    expect(await screen.findByText(/could not load the ownership counts/i)).toBeTruthy()
  })

  it('drops malformed filters from the URL and still asks only for known values', async () => {
    renderAt('/ownership?flag=Bad&state=zz9&facilityType=Nope')
    await screen.findByText('Private equity company')
    const calls = (fetch as unknown as ReturnType<typeof vi.fn>).mock.calls.map((c) => String(c[0]))
    expect(calls.some((u) => u.includes('Bad') || u.includes('Nope'))).toBe(false)
  })
})

describe('OwnerPage', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('says what CMS lists, links facilities that have a page and labels non-ownership roles', async () => {
    vi.stubGlobal('fetch', vi.fn(async (url: string) => (url.includes('/ownership/owner/0100000001') ? json(owner) : json({}, 404))))
    renderAt('/owner/0100000001')
    expect(await screen.findByRole('heading', { name: /Fixture Health Holdings/i, level: 1 })).toBeTruthy()
    expect(screen.getByText(/CMS lists Fixture Health Holdings \w+ in the roles shown below of 2 facilities/i)).toBeTruthy()
    expect(screen.getByRole('link', { name: /Peachtree General Hospital/i }).getAttribute('href')).toBe('/facility/110001')
    expect(screen.getByText(/not an ownership interest/i)).toBeTruthy()
    expect(screen.getByText('60%')).toBeTruthy()
  })

  it('answers not found for a person or an unknown ID', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => json({ title: 'Not found' }, 404)))
    renderAt('/owner/0100000010')
    expect(await screen.findByRole('heading', { name: /no organization owner with this id/i })).toBeTruthy()
    expect(screen.getByText(/people who own facilities do not have a page/i)).toBeTruthy()
  })

  it('does not call the API for a malformed ID', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => json({}, 404)))
    renderAt('/owner/abc')
    expect(await screen.findByRole('heading', { name: /no organization owner with this id/i })).toBeTruthy()
    expect((fetch as unknown as ReturnType<typeof vi.fn>).mock.calls.some((c) => String(c[0]).includes('/ownership/owner'))).toBe(false)
  })
})
