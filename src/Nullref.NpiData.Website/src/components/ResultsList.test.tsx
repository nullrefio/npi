import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it, vi } from 'vitest'
import type { ProviderList } from '../lib/api'
import { EMPTY_SEARCH } from '../lib/searchParams'
import { ResultsList } from './ResultsList'

const item = (npi: string, distanceMiles: number | null): ProviderList =>
  ({
    npi,
    displayName: 'SMITH, JANE',
    entityType: 'Individual',
    practiceCity: 'ATLANTA',
    practiceState: 'GA',
    practicePostalCode: '303420001',
    isActive: true,
    isExcluded: false,
    distanceMiles,
  }) as ProviderList

function setup(state = EMPTY_SEARCH, sortable = ['LastName', 'DistanceMiles']) {
  render(
    <MemoryRouter>
      <ResultsList
        items={[item('1000000001', 9.04), item('1000000002', 0), item('1000000003', null)]}
        state={state}
        sortableFields={sortable}
        onSort={vi.fn()}
      />
    </MemoryRouter>,
  )
}

describe('ResultsList distance', () => {
  it('shows the distance next to the place, "same ZIP" for the center, nothing without one', () => {
    setup({ ...EMPTY_SEARCH, nearPostalCode: '30303' })
    expect(screen.getByText(/· 9\.0 mi/)).toBeInTheDocument()
    expect(screen.getByText(/· same ZIP/)).toBeInTheDocument()
    expect(screen.getAllByText(/Atlanta/i)).toHaveLength(3)
  })
  it('offers the Distance sort only for a distance search', () => {
    setup()
    expect(screen.queryByRole('button', { name: /Sort by Distance/ })).toBeNull()
  })
  it('a distance search shows Distance as the active ascending sort', () => {
    setup({ ...EMPTY_SEARCH, nearPostalCode: '30303' })
    expect(screen.getByRole('button', { name: 'Sort by Distance, ascending' })).toHaveAttribute('aria-pressed', 'true')
  })
})

describe('ResultsList secondary locations', () => {
  it('shows "+N locations" and the matched location', () => {
    render(
      <MemoryRouter>
        <ResultsList
          items={[
            { ...item('1000000001', null), secondaryLocationCount: 2, matchedLocation: { city: 'SEATTLE', state: 'WA' } } as ProviderList,
            { ...item('1000000002', null), secondaryLocationCount: 1 } as ProviderList,
          ]}
          state={EMPTY_SEARCH}
          sortableFields={['LastName']}
          onSort={vi.fn()}
        />
      </MemoryRouter>,
    )
    expect(screen.getByText(/\+2 locations/)).toBeInTheDocument()
    expect(screen.getByText(/\+1 location(?!s)/)).toBeInTheDocument()
    expect(screen.getByText(/Matched at Seattle, WA|Matched at SEATTLE, WA/i)).toBeInTheDocument()
  })
})

describe('ResultsList billing clinicians', () => {
  const org = (npi: string, billingClinicianCount: number | null): ProviderList =>
    ({
      npi,
      displayName: 'GENERAL HOSPITAL',
      organizationName: 'GENERAL HOSPITAL',
      entityType: 'Organization',
      isActive: true,
      isExcluded: false,
      secondaryLocationCount: 0,
      billingClinicianCount,
    }) as ProviderList

  function renderList(items: ProviderList[]) {
    render(
      <MemoryRouter>
        <ResultsList items={items} state={EMPTY_SEARCH} sortableFields={['LastName']} onSort={vi.fn()} />
      </MemoryRouter>,
    )
  }

  it('says how many clinicians bill Medicare through an organization and links to its page, never "employed"', () => {
    renderList([org('1000000008', 1234)])
    const link = screen.getByRole('link', { name: '1,234 clinicians bill Medicare through this organization' })
    expect(link).toHaveAttribute('href', '/organization/1000000008')
    expect(screen.queryByText(/employ/i)).toBeNull()
  })
  it('uses the singular for one clinician', () => {
    renderList([org('1000000008', 1)])
    expect(screen.getByRole('link', { name: '1 clinician bills Medicare through this organization' })).toBeInTheDocument()
  })
  it('shows nothing when nobody bills through the organization or for an individual', () => {
    renderList([org('1000000008', null), { ...org('1000000009', 5), entityType: 'Individual' } as ProviderList])
    expect(screen.queryByText(/bill.* Medicare through this organization/)).toBeNull()
  })
})
