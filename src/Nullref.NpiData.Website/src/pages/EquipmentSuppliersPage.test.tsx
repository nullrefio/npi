// @vitest-environment jsdom
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import EquipmentSupplierPage from './EquipmentSupplierPage'
import EquipmentSuppliersPage from './EquipmentSuppliersPage'

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })
const supplier = {
  supplierId: '34300001',
  businessName: 'PEACHTREE MEDICAL SUPPLY',
  city: 'ATLANTA',
  state: 'GA',
  zip5: '30303',
  addressLine1: '1 TEST ST',
  phone: '4045550100',
  acceptsAssignment: null,
  specialties: 'Pharmacy',
  categories: ['Canes and/or Crutches', 'Oxygen Equipment and/or Supplies'],
}

function stubApi() {
  const fetchMock = vi.fn(async (url: string) => {
    if (url.includes('/equipment-supplier/category')) return json({ items: [{ category: 'Canes and/or Crutches', supplierCount: 2 }] })
    if (url.includes('/equipment-supplier/34300001')) return json(supplier)
    if (url.includes('/equipment-supplier/99999999')) return json({ title: 'Not found' }, 404)
    if (url.includes('/equipment-supplier?')) return json({ items: [supplier], totalItems: 1, totalPages: 1, pageNumber: 1, pageSize: 25 })
    return json({}, 404)
  })
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

function show(path: string) {
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter initialEntries={[path]}>
        <Routes>
          <Route path="/equipment-suppliers" element={<EquipmentSuppliersPage />} />
          <Route path="/equipment-suppliers/:id" element={<EquipmentSupplierPage />} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

afterEach(() => vi.unstubAllGlobals())

describe('EquipmentSuppliersPage', () => {
  it('resets every filter at once and hides the button when nothing is filtered', async () => {
    stubApi()
    show('/equipment-suppliers?q=peach&state=GA&assignment=1')
    await screen.findByRole('link', { name: 'Peachtree Medical Supply' })
    expect(screen.getByLabelText('Name or city')).toHaveValue('peach')
    await userEvent.click(screen.getByRole('button', { name: 'Reset filters' }))
    await waitFor(() => expect(screen.getByLabelText('Name or city')).toHaveValue(''))
    expect(screen.getByLabelText('State')).toHaveValue('')
    expect(screen.queryByRole('button', { name: 'Reset filters' })).not.toBeInTheDocument()
  })

  it('lists suppliers with a link to each and says the file has no NPI', async () => {
    stubApi()
    show('/equipment-suppliers')

    expect(await screen.findByRole('link', { name: 'Peachtree Medical Supply' })).toHaveAttribute('href', '/equipment-suppliers/34300001')
    expect(screen.getByText(/has no NPI/)).toBeInTheDocument()
    expect(await screen.findByRole('checkbox', { name: /Canes and\/or Crutches/ })).toBeInTheDocument()
  })

  it('sends the filters from the address and puts a chosen kind back into it', async () => {
    const fetchMock = stubApi()
    show('/equipment-suppliers?state=GA&assignment=1&category=Canes%20and%2For%20Crutches')

    await screen.findByRole('link', { name: 'Peachtree Medical Supply' })
    const call = fetchMock.mock.calls.map((c) => c[0]).find((u) => u.includes('/equipment-supplier?'))!
    expect(call).toContain('stateFilter=GA')
    expect(call).toContain('acceptsAssignment=true')
    expect(call).toContain('categoryFilter=Canes+and%2For+Crutches')

    await userEvent.click(await screen.findByRole('checkbox', { name: /Canes and\/or Crutches/ }))
    await waitFor(() => expect(fetchMock.mock.calls.map((c) => c[0]).filter((u) => u.includes('/equipment-supplier?')).length).toBeGreaterThan(1))
  })
})

describe('EquipmentSupplierPage', () => {
  it('shows the location, every kind of equipment, and "not stated" for an unstated assignment', async () => {
    stubApi()
    show('/equipment-suppliers/34300001')

    expect(await screen.findByRole('heading', { name: 'Peachtree Medical Supply' })).toBeInTheDocument()
    expect(screen.getByText('Not stated in the file')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Oxygen Equipment and/or Supplies' })).toBeInTheDocument()
  })

  it('says so when the supplier is not in the directory', async () => {
    stubApi()
    show('/equipment-suppliers/99999999')

    expect(await screen.findByRole('heading', { name: 'No supplier with that number' })).toBeInTheDocument()
  })

  it('rejects a malformed number without calling the API', async () => {
    const fetchMock = stubApi()
    show('/equipment-suppliers/abc')

    expect(await screen.findByRole('heading', { name: 'Invalid supplier number' })).toBeInTheDocument()
    expect(fetchMock.mock.calls.some((c) => c[0].includes('/equipment-supplier/'))).toBe(false)
  })
})
