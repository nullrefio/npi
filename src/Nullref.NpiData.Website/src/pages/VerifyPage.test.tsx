// @vitest-environment jsdom
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import VerifyPage from './VerifyPage'

const save = vi.hoisted(() => vi.fn())
vi.mock('../lib/bulk', async (orig) => ({ ...(await orig<Record<string, unknown>>()), saveCsv: save }))

const header = 'row,npi,npi_valid,found,status,deactivation_date,last_name_match,name,excluded,medicare_status,license_found,as_of_nppes,as_of_oig_leie'
const row = (n: number, found = 'Yes', status = 'Active', match = 'Yes', excluded = 'No') =>
  `${n},100000${String(n).padStart(4, '0')},Yes,${found},${status},,${match},Person ${n},${excluded},Enrolled,NotProvided,2026-10-04,2026-10-02`
const answer = (rows: string[]) =>
  new Response([header, ...rows].join('\r\n') + '\r\n', {
    status: 200,
    headers: { 'Content-Type': 'text/csv', 'Content-Disposition': 'attachment; filename=npi-verify-20261011.csv' },
  })
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

function stubApi(bulkVerify: boolean, verify: () => Response | Promise<Response>) {
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    void init
    return url.includes('/feature') ? json({ bulkVerify, exclusionBanner: false }) : verify()
  })
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

function show() {
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter>
        <VerifyPage />
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

beforeEach(() => save.mockReset())
afterEach(() => vi.unstubAllGlobals())

describe('VerifyPage', () => {
  it('is a not-found page until the operator has switched bulk verify on', async () => {
    stubApi(false, () => json({}, 404))
    show()

    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Check list' })).not.toBeInTheDocument()
  })

  it('opens with the not-primary-source notice linking the terms', async () => {
    stubApi(true, () => answer([]))
    show()

    const notice = await screen.findByRole('note')
    expect(notice).toHaveTextContent('not primary-source verification')
    expect(within(notice).getByRole('link', { name: 'terms of use' })).toHaveAttribute('href', '/terms')
  })

  it('sends a pasted list as a file, summarizes the answer, previews 50 rows and downloads the whole CSV', async () => {
    const rows = [row(1), row(2, 'Yes', 'Deactivated', 'No'), row(3, 'Yes', 'Active', 'Yes', 'Yes'), row(4, 'No', 'NotFound', 'NotProvided', ''), ...Array.from({ length: 56 }, (_, i) => row(i + 5))]
    const fetchMock = stubApi(true, () => answer(rows))
    show()

    await userEvent.type(await screen.findByLabelText(/paste your list/i), '1000000001')
    await userEvent.click(screen.getByRole('button', { name: 'Check list' }))

    const result = await screen.findByRole('region', { name: 'Result' })
    expect(within(result).getByText('60 rows checked')).toBeInTheDocument()
    expect(within(result).getByText('59 found')).toBeInTheDocument()
    expect(within(result).getByText('1 deactivated')).toBeInTheDocument()
    expect(within(result).getByText('1 on the OIG exclusions list')).toBeInTheDocument()
    expect(within(result).getByText('1 last names that do not match')).toBeInTheDocument()
    expect(within(result).getByText('1 not found')).toBeInTheDocument()
    expect(within(result).getByText(/NPPES registry 2026-10-04/)).toBeInTheDocument()
    expect(within(result).getByRole('table')).toBeInTheDocument()
    expect(within(result).getAllByRole('row')).toHaveLength(51)
    expect(within(result).getByText(/first 50 of 60 rows/)).toBeInTheDocument()

    const post = fetchMock.mock.calls.find((c) => String(c[0]).includes('verify-batch'))!
    expect(String(post[0])).toContain('/provider/verify-batch/upload')
    expect((post[1] as RequestInit).method).toBe('POST')
    const sent = ((post[1] as RequestInit).body as FormData).get('file') as Blob
    expect(await sent.text()).toBe('1000000001')

    await userEvent.click(within(result).getByRole('button', { name: 'Download full CSV' }))
    expect(save).toHaveBeenCalledTimes(1)
    expect(save.mock.calls[0][1]).toBe('npi-verify-20261011.csv')
    expect(save.mock.calls[0][0]).toContain('Person 60')
  })

  it('asks for a file or pasted list before calling the API', async () => {
    const fetchMock = stubApi(true, () => answer([]))
    show()

    await userEvent.click(await screen.findByRole('button', { name: 'Check list' }))

    expect(screen.getByRole('alert')).toHaveTextContent('Choose a CSV file or paste your list first.')
    expect(fetchMock.mock.calls.some((c) => String(c[0]).includes('verify-batch'))).toBe(false)
  })

  it('prefers a chosen file over the pasted text', async () => {
    const fetchMock = stubApi(true, () => answer([row(1)]))
    show()
    await userEvent.type(await screen.findByLabelText(/paste your list/i), 'pasted')
    await userEvent.upload(screen.getByLabelText(/csv file/i), new File(['npi\n1000000001'], 'mine.csv', { type: 'text/csv' }))

    await userEvent.click(screen.getByRole('button', { name: 'Check list' }))

    await screen.findByRole('region', { name: 'Result' })
    const post = fetchMock.mock.calls.find((c) => String(c[0]).includes('verify-batch'))!
    expect(await (((post[1] as RequestInit).body as FormData).get('file') as Blob).text()).toBe('npi\n1000000001')
  })

  it('shows the service reason for a refused file (422) and the upload limit for a 429', async () => {
    let status = 422
    stubApi(true, () => (status === 422 ? json({ errors: { Csv: ['The first line must name an "npi" column.'] } }, 422) : json({ title: 'Too many' }, 429)))
    show()
    await userEvent.type(await screen.findByLabelText(/paste your list/i), 'name')
    await userEvent.click(screen.getByRole('button', { name: 'Check list' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('The first line must name an "npi" column.')

    status = 429
    await userEvent.click(screen.getByRole('button', { name: 'Check list' }))
    await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('The limit is 10 an hour'))
    expect(screen.queryByRole('region', { name: 'Result' })).not.toBeInTheDocument()
  })
})
