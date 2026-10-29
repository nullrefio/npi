import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { describe, expect, it, vi } from 'vitest'
import { EMPTY_SEARCH } from '../lib/searchParams'
import { FilterPanel } from './FilterPanel'

function setup(onSubmit = vi.fn(), value = EMPTY_SEARCH, errors?: Record<string, string[]>, features?: Record<string, unknown>) {
  const client = new QueryClient()
  if (features) client.setQueryData(['feature'], features)
  render(
    <QueryClientProvider client={client}>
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

describe('FilterPanel Medicare billing filters (G3)', () => {
  it('keeps only digits in the organization NPI, says when it is not yet 10 digits, and submits it once complete', async () => {
    const onSubmit = setup()
    const box = screen.getByLabelText('Bills Medicare through (organization NPI)')
    await userEvent.type(box, '10-00a000008')
    expect(box).toHaveValue('1000000008')
    expect(screen.queryByText('The organization NPI must be 10 digits.')).toBeNull()
    await userEvent.clear(box)
    await userEvent.type(box, '10000')
    expect(screen.getByText('The organization NPI must be 10 digits.')).toBeInTheDocument()
    await userEvent.type(box, '00008')
    expect(screen.queryByText('The organization NPI must be 10 digits.')).toBeNull()
    await userEvent.click(screen.getByRole('button', { name: 'Search' }))
    expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ reassignsToNpi: '1000000008' }))
  })

  it('takes Medicare specialty codes as text, upper-cases them, drops repeats and names what it ignores', async () => {
    const onSubmit = setup()
    const box = screen.getByLabelText('Medicare specialty codes')
    await userEvent.type(box, '14-08, 14-08, 08, !!!')
    expect(screen.getByText(/Not used: !!!\./)).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Search' }))
    expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ medicareSpecialtyFilter: ['14-08', '08'] }))
  })

  it('never sends more than 20 codes and says which ones it does not use', async () => {
    const onSubmit = setup()
    const codes = Array.from({ length: 22 }, (_, i) => `C${String(i).padStart(2, '0')}`)
    await userEvent.type(screen.getByLabelText('Medicare specialty codes'), codes.join(' '))
    expect(screen.getByText(/Not used: C20, C21\./)).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Search' }))
    const sent = onSubmit.mock.calls[0][0].medicareSpecialtyFilter as string[]
    expect(sent).toHaveLength(20)
  })

  it('shows the saved values and Clear all empties both', async () => {
    setup(vi.fn(), { ...EMPTY_SEARCH, reassignsToNpi: '1000000008', medicareSpecialtyFilter: ['14-08'] })
    expect(screen.getByLabelText('Bills Medicare through (organization NPI)')).toHaveValue('1000000008')
    expect(screen.getByLabelText('Medicare specialty codes')).toHaveValue('14-08')
    await userEvent.click(screen.getByRole('button', { name: 'Clear all' }))
    expect(screen.getByLabelText('Bills Medicare through (organization NPI)')).toHaveValue('')
    expect(screen.getByLabelText('Medicare specialty codes')).toHaveValue('')
  })

  describe('recruiter signals (executive release V6)', () => {
    const on = { bulkVerify: false, exclusionBanner: false, recruiterSignals: true, changeHistoryStart: '2026-01-01' }
    it('shows no presets and no signal filters while the switch is off', () => {
      setup()
      expect(screen.queryByRole('group', { name: 'Search presets' })).toBeNull()
      expect(screen.queryByText('Licenses and billing')).toBeNull()
      setup(vi.fn(), EMPTY_SEARCH, undefined, { ...on, recruiterSignals: false })
      expect(screen.queryByRole('group', { name: 'Search presets' })).toBeNull()
    })
    it('shows presets and the filters with the switch on, and a preset keeps the other filters', async () => {
      const onSubmit = setup(vi.fn(), { ...EMPTY_SEARCH, stateFilter: ['TX'] }, undefined, on)
      await userEvent.click(screen.getByRole('button', { name: 'Licensed in 3 or more states' }))
      expect(onSubmit).toHaveBeenCalledWith({ ...EMPTY_SEARCH, stateFilter: ['TX'], minLicenseStateCount: '3' })
      expect(screen.getByText('Licenses and billing')).toBeInTheDocument()
    })
    it('offers recently moved only when the change feed reaches back 90 days', () => {
      setup(vi.fn(), { ...EMPTY_SEARCH, maxGroupSize: '1' }, undefined, { ...on, changeHistoryStart: '2026-10-20' })
      expect(screen.queryByLabelText('Practice address changed')).toBeNull()
    })
    it('submits a chosen signal filter', async () => {
      const onSubmit = setup(vi.fn(), { ...EMPTY_SEARCH, maxGroupSize: '1' }, undefined, on)
      await userEvent.selectOptions(screen.getByLabelText('Bills Medicare through at least'), '3')
      await userEvent.click(screen.getByRole('button', { name: 'Search' }))
      expect(onSubmit).toHaveBeenCalledWith({ ...EMPTY_SEARCH, maxGroupSize: '1', minBillingOrganizationCount: '3' })
    })
  })
})
