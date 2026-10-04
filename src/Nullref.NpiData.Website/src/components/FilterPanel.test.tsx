import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { describe, expect, it, vi } from 'vitest'
import { EMPTY_SEARCH } from '../lib/searchParams'
import { FilterPanel } from './FilterPanel'

function setup(onSubmit = vi.fn(), value = EMPTY_SEARCH, errors?: Record<string, string[]>) {
  render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter>
        <FilterPanel value={value} errors={errors} onSubmit={onSubmit} onReset={vi.fn()} />
      </MemoryRouter>
    </QueryClientProvider>,
  )
  return onSubmit
}

describe('FilterPanel', () => {
  it('keeps Search enabled with nothing entered, and submits the empty search', async () => {
    const onSubmit = setup()
    const button = screen.getByRole('button', { name: 'Search' })
    expect(button).toBeEnabled()
    await userEvent.click(button)
    expect(onSubmit).toHaveBeenCalledWith(EMPTY_SEARCH)
  })
  it('disables Clear all when there is nothing to clear', () => {
    setup()
    expect(screen.getByRole('button', { name: 'Clear all' })).toBeDisabled()
  })
  it('Clear all empties every field and reports the reset', async () => {
    const onReset = vi.fn()
    render(
      <QueryClientProvider client={new QueryClient()}>
        <MemoryRouter>
          <FilterPanel
            value={{ ...EMPTY_SEARCH, lastName: 'Smith', stateFilter: ['TX'], status: 'All' }}
            onSubmit={vi.fn()}
            onReset={onReset}
          />
        </MemoryRouter>
      </QueryClientProvider>,
    )
    const clear = screen.getByRole('button', { name: 'Clear all' })
    expect(clear).toBeEnabled()
    await userEvent.click(clear)
    expect(onReset).toHaveBeenCalledTimes(1)
    expect(screen.getByLabelText('Last name (starts with)')).toHaveValue('')
    expect(screen.getByLabelText('Status')).toHaveValue('Active')
    expect(screen.getByRole('button', { name: 'Clear all' })).toBeDisabled()
  })
  it('enables Clear all for status alone', async () => {
    setup()
    await userEvent.selectOptions(screen.getByLabelText('Status'), 'All')
    expect(screen.getByRole('button', { name: 'Clear all' })).toBeEnabled()
  })
  it('submits the draft', async () => {
    const onSubmit = setup()
    await userEvent.type(screen.getByLabelText('City'), 'Macon')
    await userEvent.click(screen.getByRole('button', { name: 'Search' }))
    expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ city: 'Macon' }))
  })
  it('shows a 422 message next to the field it names', () => {
    setup(vi.fn(), { ...EMPTY_SEARCH, licenseNumber: 'A1' }, { licensenumber: ['License state is required.'] })
    expect(screen.getByRole('alert')).toHaveTextContent('License state is required.')
  })
  it('submits the clinician filters it was given', async () => {
    const onSubmit = setup()
    await userEvent.click(screen.getByText('Training and affiliations'))
    await userEvent.type(screen.getByLabelText('Medical school'), 'Emory')
    await userEvent.type(screen.getByLabelText('Graduated from'), '1990')
    await userEvent.click(screen.getByLabelText('Offers telehealth'))
    await userEvent.click(screen.getByLabelText('Accepts Medicare assignment'))
    await userEvent.click(screen.getByRole('button', { name: 'Search' }))
    expect(onSubmit).toHaveBeenCalledWith(
      expect.objectContaining({ medicalSchool: 'Emory', graduationYearFrom: '1990', offersTelehealth: true, acceptsMedicareAssignment: true }),
    )
  })
  it('opens the clinician section and shows its count when a filter is already set', () => {
    setup(vi.fn(), { ...EMPTY_SEARCH, medicalSchool: 'Emory', facilityCcnFilter: ['110001'] })
    expect(screen.getByLabelText('Medical school')).toHaveValue('Emory')
    expect(screen.getByLabelText('2 filters set')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Remove facility 110001' })).toBeInTheDocument()
  })
  it('distance: the radius is disabled until a ZIP is typed, then submits both', async () => {
    const onSubmit = setup()
    const radius = screen.getByLabelText('Within')
    expect(radius).toBeDisabled()
    await userEvent.type(screen.getByLabelText('Near ZIP code'), '30303')
    expect(radius).toBeEnabled()
    await userEvent.selectOptions(radius, '50')
    await userEvent.click(screen.getByRole('button', { name: 'Search' }))
    expect(onSubmit).toHaveBeenCalledWith({ ...EMPTY_SEARCH, nearPostalCode: '30303', radiusMiles: '50' })
  })
  it('distance: clearing the ZIP drops the radius on submit', async () => {
    const onSubmit = setup(vi.fn(), { ...EMPTY_SEARCH, nearPostalCode: '30303', radiusMiles: '50' })
    await userEvent.clear(screen.getByLabelText('Near ZIP code'))
    await userEvent.click(screen.getByRole('button', { name: 'Search' }))
    expect(onSubmit).toHaveBeenCalledWith(EMPTY_SEARCH)
  })
  it('offers the shortage county filter and submits the chosen disciplines', async () => {
    const onSubmit = setup()
    await userEvent.click(screen.getByRole('checkbox', { name: 'Primary care' }))
    await userEvent.click(screen.getByRole('checkbox', { name: 'Dental health' }))
    await userEvent.click(screen.getByRole('button', { name: 'Search' }))
    expect(onSubmit).toHaveBeenCalledWith({ ...EMPTY_SEARCH, inShortageCountyFilter: ['PrimaryCare', 'Dental'] })
  })
})
