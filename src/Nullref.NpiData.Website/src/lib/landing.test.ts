import { describe, expect, it } from 'vitest'
import { itemListScript, landingFilters, landingSearchLink, locationPath, placeName, specialtyPath } from './landing'

describe('landing paths', () => {
  it('builds lowercase state paths and skips empty parts', () => {
    expect(specialtyPath('family-medicine')).toBe('/specialty/family-medicine')
    expect(specialtyPath('family-medicine', 'GA', 'atlanta')).toBe('/specialty/family-medicine/ga/atlanta')
    expect(locationPath()).toBe('/location')
    expect(locationPath('TX', 'austin')).toBe('/location/tx/austin')
  })
})

describe('landingFilters', () => {
  it('counts individuals with the primary taxonomy, as the page counts them', () => {
    expect(landingFilters({ taxonomyCode: '207Q00000X', state: 'GA', cityName: 'ATLANTA' })).toEqual({
      entityTypeFilter: ['Individual'],
      taxonomyFilter: ['207Q00000X'],
      primaryTaxonomyOnly: true,
      stateFilter: ['GA'],
      city: 'ATLANTA',
    })
  })

  it('adds the county for a city that was split by county, and not otherwise', () => {
    expect(landingFilters({ state: 'MO', cityName: 'SPRINGFIELD', countyFips: '29077' }).countyFipsFilter).toEqual(['29077'])
    expect(landingFilters({ state: 'MO', cityName: 'SPRINGFIELD', countyFips: null }).countyFipsFilter).toBeUndefined()
  })

  it('links to a real search', () => {
    const link = landingSearchLink({ taxonomyCode: '207Q00000X', state: 'GA' })
    expect(link.startsWith('/search?')).toBe(true)
    expect(link).toContain('taxonomyFilter=207Q00000X')
    expect(link).toContain('stateFilter=GA')
  })
})

describe('placeName', () => {
  it('names the county only when the city was split', () => {
    expect(placeName({ cityName: 'ATLANTA', state: 'GA', countyName: 'Fulton', splitByCounty: false })).toBe('Atlanta, GA')
    expect(placeName({ cityName: 'SPRINGFIELD', state: 'MO', countyName: 'GREENE', splitByCounty: true })).toBe(
      'Springfield (Greene), MO',
    )
  })
})

describe('itemListScript', () => {
  it('is a schema.org ItemList with absolute urls, safe inside a script element', () => {
    const json = itemListScript('X </script>', [{ name: 'A', path: '/a' }], 'https://npidata.cc')
    expect(json).not.toContain('</script>')
    const parsed = JSON.parse(json)
    expect(parsed['@type']).toBe('ItemList')
    expect(parsed.itemListElement[0]).toMatchObject({ position: 1, url: 'https://npidata.cc/a' })
  })
})
