// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import AboutPage from './AboutPage'

function mockFetch(coverage: unknown[]) {
  vi.stubGlobal(
    'fetch',
    vi.fn(async (url: string) => {
      const body = url.includes('state-exclusion-coverage') ? { items: coverage } : url.includes('/sources') ? { items: [] } : {}
      const ok = url.includes('state-exclusion-coverage') || url.includes('/sources')
      return new Response(JSON.stringify(body), { status: ok ? 200 : 404, headers: { 'Content-Type': 'application/json' } })
    }),
  )
}

function renderPage() {
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter>
        <AboutPage />
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('AboutPage state exclusion coverage', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('lists each loaded state list with its counts', async () => {
    mockFetch([{ stateCode: 'NY', listName: 'NYS Medicaid Exclusion List', listings: 1146, providers: 1100, loadedTimestamp: '2026-10-12T06:22:17' }])
    renderPage()
    expect(await screen.findByText('NYS Medicaid Exclusion List')).toBeInTheDocument()
    expect(screen.getByText('1,146')).toBeInTheDocument()
  })

  it('says so when no state list is loaded', async () => {
    mockFetch([])
    renderPage()
    expect(await screen.findByText(/No state Medicaid list is loaded yet/)).toBeInTheDocument()
  })
})
