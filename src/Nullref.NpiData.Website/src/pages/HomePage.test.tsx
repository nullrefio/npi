// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import HomePage from './HomePage'

const run = (counts: { totalProviders: number; individualCount: number; organizationCount: number }) => ({
  importRunId: 'r', fileName: 'npidata.csv', status: 'Succeeded', startedTimestamp: '2026-10-03T08:00:00',
  finishedTimestamp: '2026-10-03T12:00:00', ...counts,
})

function setup(body: unknown) {
  vi.stubGlobal('matchMedia', (q: string) => ({ matches: q.includes('reduced-motion'), media: q, addEventListener() {}, removeEventListener() {} }))
  vi.stubGlobal('fetch', vi.fn(async () => new Response(JSON.stringify(body), { status: 200, headers: { 'Content-Type': 'application/json' } })))
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter>
        <HomePage />
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

afterEach(() => vi.unstubAllGlobals())

describe('HomePage', () => {
  it('shows the headline, the browse-all link and the popular searches as real links', () => {
    setup(run({ totalProviders: 0, individualCount: 0, organizationCount: 0 }))
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Find any U.S. healthcare provider in seconds.')
    expect(screen.getByRole('link', { name: 'Browse all providers' })).toHaveAttribute('href', '/search')
    const chip = screen.getByRole('link', { name: 'Pharmacies in California' })
    expect(chip.getAttribute('href')).toContain('/search?')
    expect(chip.getAttribute('href')).toContain('stateFilter=CA')
  })

  it('shows the live counts from the latest import', async () => {
    setup(run({ totalProviders: 9_551_447, individualCount: 7_280_346, organizationCount: 1_927_780 }))
    expect(await screen.findByText('9,551,447')).toBeInTheDocument()
    expect(screen.getByText('7,280,346')).toBeInTheDocument()
    expect(screen.getByText('1,927,780')).toBeInTheDocument()
    expect(await screen.findByText(/Data current as of/)).toBeInTheDocument()
  })

  it('hides the numbers when the run has no counts, rather than showing zeros', async () => {
    setup(run({ totalProviders: 0, individualCount: 0, organizationCount: 0 }))
    expect(await screen.findByText(/Data current as of/)).toBeInTheDocument()
    expect(screen.queryByText('Providers in the registry')).not.toBeInTheDocument()
  })
})
