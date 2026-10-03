import { describe, expect, it } from 'vitest'
import { POPULAR_SEARCHES, routeForQuery, searchLink } from './home'
import { EMPTY_SEARCH, parseSearchParams } from './searchParams'

describe('routeForQuery', () => {
  it('sends 10 digits straight to the provider page', () => {
    expect(routeForQuery('1508836339')).toBe('/provider/1508836339')
    expect(routeForQuery('  1508836339 ')).toBe('/provider/1508836339')
  })
  it('sends anything else to search', () => {
    expect(routeForQuery('jane smith')).toBe('/search?search=jane%20smith')
    expect(routeForQuery('150883633')).toBe('/search?search=150883633')
  })
  it('sends blank input to the search screen', () => {
    expect(routeForQuery('   ')).toBe('/search')
    expect(routeForQuery('')).toBe('/search')
  })
})

describe('popular searches', () => {
  it('has real, distinct links that parse back to exactly their filters', () => {
    const links = POPULAR_SEARCHES.map((p) => searchLink(p.filters))
    expect(new Set(links).size).toBe(POPULAR_SEARCHES.length)
    for (const p of POPULAR_SEARCHES) {
      const link = searchLink(p.filters)
      expect(link.startsWith('/search?')).toBe(true)
      const parsed = parseSearchParams(new URLSearchParams(link.split('?')[1]))
      expect(parsed).toEqual({ ...EMPTY_SEARCH, ...p.filters })
    }
  })
  it('includes the searches promised on the home page', () => {
    const labels = POPULAR_SEARCHES.map((p) => p.label)
    expect(labels).toContain('Family medicine in Texas')
    expect(labels).toContain('Nurse practitioners in Florida')
    expect(labels).toContain('Pharmacies in California')
  })
  it('an empty filter set links to plain /search, which lists everyone', () => {
    expect(searchLink({})).toBe('/search')
  })
})
