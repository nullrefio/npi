// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import FacilityPage from './FacilityPage'

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

const base = {
  ccn: '110001',
  name: 'PEACHTREE GENERAL',
  facilityType: 'Hospital',
  city: 'ATLANTA',
  state: 'GA',
  affiliatedProviderCount: 0,
}

const costReport = {
  fileYear: 2024, fiscalYearBegin: '2023-07-01', fiscalYearEnd: '2024-06-30', beds: 120, fteEmployees: 840.5, internResidentFte: 12,
  totalSalaries: 75_000_000, contractLaborDirectPatientCare: 25_000_000, contractLaborShare: 0.25, netIncome: -1_500_000,
}

const nursingHome = {
  hasProviderInfo: true, ownershipType: 'For profit - Corporation', certifiedBeds: 85, chainName: 'FIXTURE CARE GROUP', chainFacilityCount: 12,
  overallRating: 2, staffingRating: 3, totalNursingTurnover: 44.9, administratorsLeft: 2, changedOwnershipLast12Months: false,
  staffing: ['2026Q1', '2026Q2'].map((quarter) => ({
    quarter, daysReported: 90, meanCensus: 60, rnEmployeeHours: 100, rnContractHours: 20, lpnEmployeeHours: 50, lpnContractHours: 0, aideEmployeeHours: 300, aideContractHours: 40,
  })),
}

let facility: Record<string, unknown>

function renderPage() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={['/facility/110001']}>
        <Routes>
          <Route path="/facility/:ccn" element={<FacilityPage />} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('FacilityPage staffing sections', () => {
  beforeEach(() => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string) => {
        if (url.includes('/facility/110001')) return json(facility)
        if (url.includes('/provider')) return json({ items: [], totalItems: 0, pageNumber: 1, pageSize: 25, totalPages: 1, sortableFields: [], isLastPage: true })
        return json({}, 404)
      }),
    )
  })
  afterEach(() => vi.unstubAllGlobals())

  it('shows neither section when the facility has no cost report and no nursing home data', async () => {
    facility = { ...base }
    renderPage()
    await screen.findByRole('heading', { name: /peachtree general/i })
    expect(screen.queryByText('Staffing and finances')).toBeNull()
    expect(screen.queryByText('Nursing home staffing')).toBeNull()
  })

  it('shows the cost report facts with the self-reported line', async () => {
    facility = { ...base, costReport }
    renderPage()
    expect(await screen.findByRole('heading', { name: 'Staffing and finances' })).toBeTruthy()
    expect(screen.getByText('Contract labor, direct patient care')).toBeTruthy()
    expect(screen.getByText('$25M')).toBeTruthy()
    expect(screen.getByText('25%')).toBeTruthy()
    expect(screen.getByText(/Self-reported to CMS; contract labor is a CMS cost-report line/)).toBeTruthy()
    expect(screen.queryByText('Nursing home staffing')).toBeNull()
  })

  it('shows one chart per role group and the turnover tiles for a nursing home', async () => {
    facility = { ...base, facilityType: 'SkilledNursing', nursingHome }
    renderPage()
    expect(await screen.findByRole('heading', { name: 'Nursing home staffing' })).toBeTruthy()
    expect(screen.getByRole('heading', { name: 'Registered nurses: hours per quarter' })).toBeTruthy()
    expect(screen.getByRole('heading', { name: 'Nurse aides: hours per quarter' })).toBeTruthy()
    expect(screen.getByText('44.9%')).toBeTruthy()
    expect(screen.getByText('FIXTURE CARE GROUP (12 nursing homes)')).toBeTruthy()
    expect(screen.queryByText('Staffing and finances')).toBeNull()
  })

  it('says so when a nursing home has no Care Compare row or no quarters', async () => {
    facility = { ...base, facilityType: 'SkilledNursing', nursingHome: { hasProviderInfo: false, staffing: [] } }
    renderPage()
    expect(await screen.findByText('The Care Compare file does not list this home.')).toBeTruthy()
    expect(screen.getByText('The Payroll Based Journal file has no quarters for this home.')).toBeTruthy()
  })
})
