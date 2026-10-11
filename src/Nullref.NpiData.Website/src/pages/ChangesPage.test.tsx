// @vitest-environment jsdom
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import ChangesPage from './ChangesPage'

const item = (n: number, type = 'NameChanged') => ({
  sequence: n,
  npi: '1234567893',
  changeType: type,
  detectedTimestamp: '2026-09-02T10:00:00Z',
  summary: `Name changed to Person ${n}`,
})

const urls: string[] = []

beforeEach(() => {
  urls.length = 0
  vi.stubGlobal(
    'fetch',
    vi.fn(async (url: string) => {
      urls.push(url)
      const before = /beforeSequence=(\d+)/.exec(url)?.[1]
      const body = before
        ? { items: [item(5)], nextAfterSequence: 0, hasMore: false, nextBeforeSequence: null }
        : { items: [item(9), item(8)], nextAfterSequence: 0, hasMore: true, nextBeforeSequence: 8 }
      return new Response(JSON.stringify(body), { status: 200, headers: { 'Content-Type': 'application/json' } })
    }),
  )
})
afterEach(() => vi.unstubAllGlobals())

function show(url = '/changes') {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[url]}>
        <ChangesPage />
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('ChangesPage', () => {
  it('asks for the newest changes first and lists them with a link to the provider', async () => {
    show()
    expect(await screen.findByText('Name changed to Person 9')).toBeInTheDocument()
    expect(urls[0]).toContain('newestFirst=true')
    expect(urls[0]).not.toContain('beforeSequence')
    expect(screen.getAllByRole('link', { name: 'NPI 1234567893' })[0]).toHaveAttribute('href', '/provider/1234567893')
  })

  it('offers Older with the API cursor and Newer only past the first page', async () => {
    show()
    await screen.findByText('Name changed to Person 9')
    expect(screen.getByRole('link', { name: 'Older' })).toHaveAttribute('href', '/changes?before=8&trail=0')
    expect(screen.getByText('Newer')).toHaveAttribute('aria-disabled', 'true')
  })

  it('on a later page links Newer back to the page before and has no Older at the end', async () => {
    show('/changes?before=8&trail=0')
    await screen.findByText('Name changed to Person 5')
    expect(urls[0]).toContain('beforeSequence=8')
    expect(screen.getByRole('link', { name: 'Newer' })).toHaveAttribute('href', '/changes')
    expect(screen.getByText('Older')).toHaveAttribute('aria-disabled', 'true')
  })

  it('passes the type and state filters to the API and starts again from the newest change when one changes', async () => {
    show('/changes?type=ExclusionAdded&state=GA&before=8&trail=0')
    await screen.findByText('Name changed to Person 5')
    expect(urls[0]).toContain('changeTypeFilter=ExclusionAdded')
    expect(urls[0]).toContain('stateFilter=GA')

    await userEvent.click(screen.getByLabelText('Deactivated'))
    await waitFor(() => expect(urls[urls.length - 1]).not.toContain('beforeSequence'))
    expect(urls[urls.length - 1]).toContain('changeTypeFilter=Deactivated')
  })

  it('says so when nothing matches', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => new Response(JSON.stringify({ items: [], nextAfterSequence: 0, hasMore: false, nextBeforeSequence: null }), { status: 200 })))
    show()
    expect(await screen.findByText(/No changes match/)).toBeInTheDocument()
  })
})
