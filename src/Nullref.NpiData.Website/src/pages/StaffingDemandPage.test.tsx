// @vitest-environment jsdom
import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import StaffingDemandPage from './StaffingDemandPage'

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })
const page = (items: unknown[], total = items.length) => ({ items, totalItems: total, pageNumber: 1, pageSize: 25, totalPages: 1, sortableFields: [], isLastPage: true })
const summary = {
  state: null,
  hospitals: { reportCount: 10, medianContractLaborShare: 0.035, aboveTwentyPercentCount: 2, outlierCount: 1, totalContractLabor: 5000000, fileYear: 2024, latestFiscalYearEnd: '2025-06-30' },
  nursingHomes: { homeCount: 8, medianContractShare: 0.07, aboveTwentyPercentCount: 1, medianTotalNursingTurnover: 48, quarter: '2026Q2', processingDate: '2026-10-01' },
  states: [{ state: 'GA', hospitalCount: 9, hospitalMedianContractShare: 0.06, nursingHomeCount: 8, nursingHomeMedianContractShare: 0.1, nursingHomeMedianTurnover: 50 }],
}
const hospital = (over: object) => ({
  rank: 1, ccn: '110001', name: 'PEACHTREE GENERAL HOSPITAL', city: 'ATLANTA', state: 'GA', typeOfControl: 'Voluntary nonprofit, Other', fiscalYearEnd: '2025-06-30', beds: 100, contractLabor: 25000000,
  contractLaborShare: 0.2487, starRating: 4, privateEquity: true, holdingCompany: false, flaggedOwners: [{ ownerPacId: '0100000002', name: 'FIXTURE CAPITAL PARTNERS' }], isOutlier: false, note: null, ...over,
})
const home = {
  rank: 1, ccn: '115100', name: 'FIXTURE NURSING CENTER', state: 'GA', certifiedBeds: 90, chainId: 419, chainName: 'FIXTURE CARE GROUP', staffingRating: 3, totalNursingTurnover: 44.9, quarter: '2026Q2', contractHours: 40, employeeHours: 60,
  contractShare: 0.4, trend: [{ quarter: '2025Q3', contractShare: 0.2 }, { quarter: '2026Q2', contractShare: 0.4 }], privateEquity: null, holdingCompany: null, reit: null, flaggedOwners: [],
}

function renderAt(path: string) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[path]}>
        <Routes>
          <Route path="/staffing-demand" element={<StaffingDemandPage />} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}
const calls = () => (fetch as unknown as ReturnType<typeof vi.fn>).mock.calls.map((c) => String(c[0]))

describe('StaffingDemandPage', () => {
  beforeEach(() => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string) => {
        if (url.includes('/staffing/summary')) return json(summary)
        if (url.includes('/staffing/hospitals')) {
          return url.includes('outliers=true')
            ? json(page([hospital({ rank: null, ccn: '050001', name: 'KAISER FIXTURE', contractLaborShare: 0.43, isOutlier: true, note: 'Unusual for this file: check the hospital’s cost report.', flaggedOwners: [] })]))
            : json(page([hospital({})], 2932))
        }
        if (url.includes('/staffing/nursing-homes')) return json(page([home]))
        if (url.includes('/import-run/')) return json({})
        return json({}, 404)
      }),
    )
  })
  afterEach(() => vi.unstubAllGlobals())

  it('ranks hospitals with the neutral sentence, owner links and the outliers apart with a note', async () => {
    renderAt('/staffing-demand')
    expect(await screen.findByRole('heading', { name: /contract labor in hospitals and nursing homes/i, level: 1 })).toBeTruthy()
    expect(screen.getByText(/says nothing about the quality of care/i)).toBeTruthy()
    expect((await screen.findAllByRole('link', { name: 'Peachtree General Hospital' })).length).toBeGreaterThan(0)
    expect(screen.getByRole('link', { name: 'Fixture Capital Partners' }).getAttribute('href')).toBe('/owner/0100000002')
    expect(screen.getByText('3.5%')).toBeTruthy()
    expect(await screen.findByRole('heading', { name: /reports above 25%, listed apart/i })).toBeTruthy()
    expect(screen.getAllByText(/check the hospital’s cost report/i).length).toBeGreaterThan(0)
    expect(screen.queryByText(/agency dependence/i)).toBeNull()
  })

  it('switches to nursing homes and shows the trend, turnover and chain', async () => {
    renderAt('/staffing-demand?tab=nursing-homes&state=ga')
    expect((await screen.findAllByRole('link', { name: 'Fixture Nursing Center' })).length).toBeGreaterThan(0)
    expect(screen.getByText('Q3 2025 20.0% to Q2 2026 40.0%')).toBeTruthy()
    expect(screen.getByText('44.9%')).toBeTruthy()
    expect(calls().some((u) => u.includes('/staffing/nursing-homes') && u.includes('state=GA'))).toBe(true)
    expect(calls().some((u) => u.includes('/staffing/hospitals'))).toBe(false)
    fireEvent.click(screen.getByRole('tab', { name: 'Hospitals' }))
    await waitFor(() => expect(calls().some((u) => u.includes('/staffing/hospitals'))).toBe(true))
  })

  it('shows load errors and drops malformed filters', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => json({ title: 'Boom' }, 500)))
    renderAt('/staffing-demand')
    expect(await screen.findByText(/could not load the hospitals/i)).toBeTruthy()
    vi.unstubAllGlobals()
    vi.stubGlobal('fetch', vi.fn(async () => json(page([]))))
    renderAt('/staffing-demand?state=zz9&sort=bad&owner=Bad&page=-2')
    await waitFor(() => expect(calls().length).toBeGreaterThan(0))
    expect(calls().some((u) => u.includes('Bad') || u.includes('zz9'))).toBe(false)
  })

  it('explains the cap instead of exporting a list over 1,000 rows', async () => {
    renderAt('/staffing-demand')
    fireEvent.click(await screen.findByRole('button', { name: /export csv/i }))
    expect(await screen.findByText(/at most 1,000 rows/i)).toBeTruthy()
  })
})
