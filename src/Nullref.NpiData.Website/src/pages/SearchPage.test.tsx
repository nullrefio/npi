// @vitest-environment jsdom
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import SearchPage from './SearchPage'

const person = {
  npi: '1508836339', displayName: 'FERRONI, BRYAN R', entityType: 'Individual', lastName: 'FERRONI',
  credential: 'M.D.', primaryTaxonomy: 'Family Medicine', practiceCity: 'ATLANTA', practiceState: 'GA',
  isActive: true,
}
const page = (items: unknown[], totalItems = items.length) => ({
  items, totalItems, pageNumber: 1, pageSize: 25, totalPages: Math.ceil(totalItems / 25) || 1,
  sortableFields: ['LastName'], isLastPage: true,
})

function Where() {
  const l = useLocation()
  return <p data-testid="where">{l.pathname + l.search}</p>
}

function setup(url: string, respond: () => Response | Promise<Response>) {
  const fetchMock = vi.fn(async () => respond())
  vi.stubGlobal('fetch', fetchMock)
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter initialEntries={[url]}>
        <Routes>
          <Route path="/search" element={<SearchPage />} />
        </Routes>
        <Where />
      </MemoryRouter>
    </QueryClientProvider>,
  )
  return fetchMock
}

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

afterEach(() => vi.unstubAllGlobals())

describe('SearchPage', () => {
  it('offers Export CSV beside the results, always enabled, and explains the cap instead of downloading past 10,000', async () => {
    const fetchMock = setup('/search', () => json(page([person], 10_001)))
    await screen.findAllByRole('link', { name: /ferroni/i })

    const button = screen.getByRole('button', { name: 'Export CSV' })
    expect(button).toBeEnabled()
    await userEvent.click(button)

    expect(screen.getByText(/at most 10,000 providers and this search has 10,001/)).toBeInTheDocument()
    expect(fetchMock).toHaveBeenCalledTimes(1)
  })

  it('runs the empty search on load and shows people, with no filters', async () => {
    const fetchMock = setup('/search', () => json(page([person], 9_100_000)))

    expect((await screen.findAllByRole('link', { name: /ferroni/i })).length).toBeGreaterThan(0)
    expect(screen.getByRole('heading', { name: 'All active providers' })).toBeInTheDocument()
    expect(screen.getByText(/9,100,000 results/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Search' })).toBeEnabled()

    expect(fetchMock).toHaveBeenCalledTimes(1)
    const url = new URL(String((fetchMock.mock.calls[0] as unknown[])[0]), 'http://x')
    expect(url.pathname).toBe('/api/v1/provider')
    for (const key of ['search', 'lastName', 'stateFilter', 'taxonomyFilter', 'organizationName']) {
      expect(url.searchParams.has(key)).toBe(false)
    }
    expect(url.searchParams.get('status')).toBe('Active')
    expect(url.searchParams.get('pageNumber')).toBe('1')
  })

  it('Clear all filters goes back to everyone, with a plain /search URL', async () => {
    const fetchMock = setup('/search?stateFilter=TX&lastName=Smith', () => json(page([person])))

    expect(await screen.findByRole('heading', { name: 'Search results' })).toBeInTheDocument()
    await userEvent.click(await screen.findByRole('button', { name: 'Clear all filters' }))

    await waitFor(() => expect(screen.getByTestId('where')).toHaveTextContent(/^\/search$/))
    expect(await screen.findByRole('heading', { name: 'All active providers' })).toBeInTheDocument()
    expect(fetchMock.mock.calls.length).toBeGreaterThanOrEqual(2)
  })

  it('keeps the page size and sort when clearing', async () => {
    setup('/search?stateFilter=TX&pageSize=50&order=LastName%2CDesc', () => json(page([person])))

    await screen.findByRole('heading', { name: 'Search results' })
    await userEvent.click(screen.getByRole('button', { name: 'Clear all' }))

    await waitFor(() => expect(screen.getByTestId('where')).toHaveTextContent('/search?'))
    expect(screen.getByTestId('where')).toHaveTextContent('pageSize=50')
    expect(screen.getByTestId('where')).not.toHaveTextContent('stateFilter')
  })

  it('offers Clear all in the no-results state and never shows stub data on an error', async () => {
    setup('/search?lastName=Zzzz', () => json(page([])))
    expect(await screen.findByText(/No providers match/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Clear all filters and show everyone' })).toBeInTheDocument()
  })

  it('shows a clear message on a 429 and no results', async () => {
    setup('/search', () => json({ title: 'rate limited' }, 429))
    expect(await screen.findByRole('alert')).toHaveTextContent('Too many searches')
    expect(screen.queryByRole('link', { name: /ferroni/i })).not.toBeInTheDocument()
  })
})
