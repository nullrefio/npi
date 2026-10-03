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
  it('keeps Search disabled until a criterion is set', async () => {
    setup()
    const button = screen.getByRole('button', { name: 'Search' })
    expect(button).toBeDisabled()
    await userEvent.type(screen.getByLabelText('Last name (starts with)'), 'Smith')
    expect(button).toBeEnabled()
  })
  it('does not count status alone as a criterion', async () => {
    setup()
    await userEvent.selectOptions(screen.getByLabelText('Status'), 'All')
    expect(screen.getByRole('button', { name: 'Search' })).toBeDisabled()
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
})
