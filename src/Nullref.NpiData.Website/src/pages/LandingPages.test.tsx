// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import LocationLandingPage from './LocationLandingPage'
import SpecialtyLandingPage from './SpecialtyLandingPage'

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

const specialty = { slug: 'family-medicine', name: 'Family Medicine', taxonomyCode: '207Q00000X', classification: 'Family Medicine' }
const atlanta = {
  state: 'GA', stateName: 'Georgia', citySlug: 'atlanta', cityName: 'ATLANTA', countyFips: '13121', countyName: 'FULTON',
  splitByCounty: false, providerCount: 1200,
}
const providers = { items: [], totalItems: 0, pageNumber: 1, pageSize: 10, totalPages: 0, sortableFields: [] }

function renderAt(path: string) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[path]}>
        <Routes>
          <Route path="/specialty/:slug?/:state?/:city?" element={<SpecialtyLandingPage />} />
          <Route path="/location/:state?/:city?" element={<LocationLandingPage />} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('landing pages', () => {
  beforeEach(() => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string) => {
        if (url.includes('/landing/specialty/family-medicine/ga/atlanta'))
          return json({ specialty, city: atlanta, providerCount: 640, isIndexable: true })
        if (url.includes('/landing/specialty/family-medicine/ga'))
          return json({
            specialty, state: 'GA', stateName: 'Georgia', providerCount: 900, isIndexable: true,
            topCities: [{ citySlug: 'atlanta', cityName: 'ATLANTA', providerCount: 640 }],
            supply: { taxonomyGroup: 'Primary care', statePer100k: 61.5, nationalPer100k: 70.2 },
          })
        if (url.includes('/landing/specialty/nope')) return json({ title: 'Not found' }, 404)
        if (url.includes('/landing/specialty/family-medicine'))
          return json({
            specialty, providerCount: 1628, isIndexable: false,
            topStates: [{ state: 'GA', stateName: 'Georgia', providerCount: 900 }],
          })
        if (url.includes('/landing/specialty'))
          return json({ items: [{ slug: 'family-medicine', name: 'Family Medicine', providerCount: 1628 }] })
        if (url.includes('/landing/location/ga/atlanta'))
          return json({ city: atlanta, isIndexable: true, specialties: [{ slug: 'family-medicine', name: 'Family Medicine', providerCount: 640 }] })
        if (url.includes('/landing/location'))
          return json({ items: [{ state: 'GA', stateName: 'Georgia', providerCount: 4000 }] })
        if (url.includes('/provider?')) return json(providers)
        return json({}, 404)
      }),
    )
    window.history.pushState({}, '', '/')
  })
  afterEach(() => {
    vi.unstubAllGlobals()
    document.head.querySelectorAll('meta[name="robots"], link[rel="canonical"]').forEach((e) => e.remove())
  })

  it('lists specialties on the hub, linking to each', async () => {
    renderAt('/specialty')
    const link = await screen.findByRole('link', { name: 'Family Medicine' })
    expect(link.getAttribute('href')).toBe('/specialty/family-medicine')
  })

  it('shows a specialty nationwide with its states, and marks a thin page noindex', async () => {
    renderAt('/specialty/family-medicine')
    expect(await screen.findByRole('heading', { name: /Family Medicine providers in the United States/ })).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Georgia' }).getAttribute('href')).toBe('/specialty/family-medicine/ga')
    expect(document.head.querySelector('meta[name="robots"]')?.getAttribute('content')).toBe('noindex,follow')
  })

  it('shows a specialty in a state with the supply rate and no noindex when indexable', async () => {
    renderAt('/specialty/family-medicine/ga')
    expect(await screen.findByRole('heading', { name: /Family Medicine providers in Georgia/ })).toBeTruthy()
    expect(screen.getByText(/61.5 providers per 100,000 residents/)).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Atlanta' }).getAttribute('href')).toBe('/specialty/family-medicine/ga/atlanta')
    expect(document.head.querySelector('meta[name="robots"]')).toBeNull()
    expect(document.head.querySelector('link[rel="canonical"]')).not.toBeNull()
    expect(document.querySelector('script[type="application/ld+json"]')).not.toBeNull()
  })

  it('links a city page to its search and to the county shortage page', async () => {
    renderAt('/specialty/family-medicine/ga/atlanta')
    expect(await screen.findByRole('heading', { name: /Family Medicine providers in Atlanta, GA/ })).toBeTruthy()
    const search = screen.getByRole('link', { name: /Search and filter all of these providers/ })
    expect(search.getAttribute('href')).toContain('city=ATLANTA')
    expect(search.getAttribute('href')).toContain('primaryTaxonomyOnly=true')
    expect(screen.getByRole('link', { name: /Shortage designations in Fulton/ }).getAttribute('href')).toBe('/shortage-areas/13121')
  })

  it('says so when there is no such specialty', async () => {
    renderAt('/specialty/nope')
    expect(await screen.findByText(/No page for that specialty/)).toBeTruthy()
  })

  it('lists states, and shows a city with its specialties', async () => {
    renderAt('/location')
    expect((await screen.findByRole('link', { name: 'Georgia' })).getAttribute('href')).toBe('/location/ga')
  })

  it('shows a city page', async () => {
    renderAt('/location/ga/atlanta')
    expect(await screen.findByRole('heading', { name: /Healthcare providers in Atlanta, GA/ })).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Family Medicine' }).getAttribute('href')).toBe('/specialty/family-medicine/ga/atlanta')
  })
})
