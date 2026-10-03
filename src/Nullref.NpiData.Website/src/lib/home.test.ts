import { describe, expect, it } from 'vitest'
import { routeForQuery } from './home'

describe('routeForQuery', () => {
  it('sends 10 digits straight to the provider page', () => {
    expect(routeForQuery('1508836339')).toBe('/provider/1508836339')
    expect(routeForQuery('  1508836339 ')).toBe('/provider/1508836339')
  })
  it('sends anything else to search', () => {
    expect(routeForQuery('jane smith')).toBe('/search?search=jane%20smith')
    expect(routeForQuery('150883633')).toBe('/search?search=150883633')
  })
  it('ignores blank input', () => {
    expect(routeForQuery('   ')).toBeNull()
  })
})
