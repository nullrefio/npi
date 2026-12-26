// @vitest-environment jsdom
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ExportButton } from './ExportButton'
import { EMPTY_SEARCH } from '../lib/searchParams'

const save = vi.hoisted(() => vi.fn())
vi.mock('../lib/bulk', async (orig) => ({ ...(await orig<Record<string, unknown>>()), saveCsv: save }))

const csvResponse = () =>
  new Response('npi,name\r\n1234567893,Smith\r\n', {
    status: 200,
    headers: { 'Content-Type': 'text/csv', 'Content-Disposition': 'attachment; filename=npi-search-20261011.csv', 'X-Export-Total': '1', 'X-Export-Truncated': 'false' },
  })

beforeEach(() => save.mockReset())
afterEach(() => vi.unstubAllGlobals())

describe('ExportButton', () => {
  it('is never disabled, downloads the CSV the API returns, and asks for the same search', async () => {
    const fetchMock = vi.fn(async () => csvResponse())
    vi.stubGlobal('fetch', fetchMock)
    render(<ExportButton state={{ ...EMPTY_SEARCH, lastName: 'smith' }} total={1} />)

    const button = screen.getByRole('button', { name: 'Export CSV' })
    expect(button).toBeEnabled()
    await userEvent.click(button)

    await waitFor(() => expect(save).toHaveBeenCalledWith('npi,name\r\n1234567893,Smith\r\n', 'npi-search-20261011.csv'))
    const url = new URL(String((fetchMock.mock.calls[0] as unknown[])[0]), 'http://x')
    expect(url.pathname).toBe('/api/v1/provider/export')
    expect(url.searchParams.get('lastName')).toBe('smith')
  })

  it('over 10,000 results explains the cap and does not download or call the API', async () => {
    const fetchMock = vi.fn()
    vi.stubGlobal('fetch', fetchMock)
    render(<ExportButton state={EMPTY_SEARCH} total={10_001} />)

    const button = screen.getByRole('button', { name: 'Export CSV' })
    expect(button).toBeEnabled()
    await userEvent.click(button)

    expect(screen.getByRole('status')).toHaveTextContent(/at most 10,000 providers and this search has 10,001/)
    expect(screen.getByRole('status')).toHaveTextContent(/Add filters/)
    expect(fetchMock).not.toHaveBeenCalled()
    expect(save).not.toHaveBeenCalled()
  })

  it('exactly 10,000 results still downloads', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => csvResponse()))
    render(<ExportButton state={EMPTY_SEARCH} total={10_000} />)

    await userEvent.click(screen.getByRole('button', { name: 'Export CSV' }))

    await waitFor(() => expect(save).toHaveBeenCalled())
  })

  it('says why when the API refuses, and can be tried again', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => new Response(JSON.stringify({ title: 'Too many' }), { status: 429, headers: { 'Content-Type': 'application/json' } })))
    render(<ExportButton state={EMPTY_SEARCH} total={5} />)

    await userEvent.click(screen.getByRole('button', { name: 'Export CSV' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Too many searches. Wait a moment and try again.')
    expect(save).not.toHaveBeenCalled()
    expect(screen.getByRole('button', { name: 'Export CSV' })).toBeEnabled()
  })
})
