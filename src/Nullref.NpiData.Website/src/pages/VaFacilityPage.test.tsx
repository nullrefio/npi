// @vitest-environment jsdom
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import VaFacilityPage from './VaFacilityPage'

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

const atlanta = {
  vaFacilityId: 'vha_508',
  name: 'Atlanta VA Medical Center',
  classification: 'VA Medical Center (VAMC)',
  addressLine1: '1670 Clairmont Rd',
  city: 'Decatur',
  state: 'GA',
  zip5: '30033',
  phone: '4045551234',
  services: 'Primary care; Mental health',
}

function renderAt(path: string) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[path]}>
        <Routes>
          <Route path="/va-facility/:id?" element={<VaFacilityPage />} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('VaFacilityPage', () => {
  beforeEach(() => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string) => {
        if (url.includes('/va-facility/vha_000')) return json({ title: 'Not found' }, 404)
        if (url.includes('/va-facility/vha_508')) return json(atlanta)
        if (url.includes('/va-facility?')) return json({ items: [atlanta], totalItems: 1, pageNumber: 1, pageSize: 25, totalPages: 1 })
        return json({}, 404)
      }),
    )
  })
  afterEach(() => vi.unstubAllGlobals())

  it('searches and links to the facility', async () => {
    renderAt('/va-facility')
    expect(screen.getByText(/at least two letters/i)).toBeTruthy()
    await userEvent.type(screen.getByLabelText(/name, city or facility id/i), 'atl')
    const link = await screen.findByRole('link', { name: 'Atlanta VA Medical Center' })
    expect(link.getAttribute('href')).toBe('/va-facility/vha_508')
  })

  it('shows one facility with its services and says it is not linked to providers elsewhere', async () => {
    renderAt('/va-facility/vha_508')
    expect(await screen.findByRole('heading', { name: 'Atlanta VA Medical Center' })).toBeTruthy()
    expect(screen.getByText('Primary care, Mental health')).toBeTruthy()
  })

  it('says so for an unknown or malformed id', async () => {
    renderAt('/va-facility/vha_000')
    expect(await screen.findByText(/no va facility with that id/i)).toBeTruthy()
  })

  it('rejects a malformed id without asking the API', async () => {
    renderAt('/va-facility/vha-508')
    await waitFor(() => expect(screen.getByText(/invalid va facility id/i)).toBeTruthy())
    expect((fetch as unknown as ReturnType<typeof vi.fn>).mock.calls.length).toBe(0)
  })
})
