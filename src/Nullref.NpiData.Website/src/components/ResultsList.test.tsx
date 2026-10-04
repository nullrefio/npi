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
  it('shows the distance next to the place, "same ZIP" for the centre, nothing without one', () => {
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
