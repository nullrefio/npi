import { describe, expect, it } from 'vitest'
import { marketBrief } from '../test/marketFixture'
import { marketPath, marketView, parseMarketRoute } from './market'

describe('market URLs', () => {
  it('builds the five shapes', () => {
    expect(marketPath()).toBe('/market')
    expect(marketPath('family-medicine')).toBe('/market/family-medicine')
    expect(marketPath('family-medicine', { state: 'GA' })).toBe('/market/family-medicine/ga')
    expect(marketPath('family-medicine', { cbsa: '12060' })).toBe('/market/family-medicine/metro/12060')
    expect(marketPath('family-medicine', { county: '13121' })).toBe('/market/family-medicine/county/13121')
  })

  it('parses what it builds (a pasted URL opens the same brief)', () => {
    expect(parseMarketRoute({ slug: 'family-medicine', state: 'ga' })).toEqual({ slug: 'family-medicine', area: { state: 'GA' }, valid: true })
    expect(parseMarketRoute({ slug: 'family-medicine', cbsa: '12060' }).area).toEqual({ cbsa: '12060' })
    expect(parseMarketRoute({ slug: 'family-medicine', fips: '13121' }).area).toEqual({ county: '13121' })
    expect(parseMarketRoute({})).toEqual({ slug: '', area: {}, valid: true })
  })

  it.each([
    [{ slug: 'family-medicine', state: 'georgia' }],
    [{ slug: 'family-medicine', state: '1' }],
    [{ slug: 'family-medicine', cbsa: '1206' }],
    [{ slug: 'family-medicine', fips: '1312a' }],
    [{ slug: 'Family Medicine' }],
  ])('rejects a malformed segment %j', (p) => {
    expect(parseMarketRoute(p).valid).toBe(false)
  })
})

describe('marketView', () => {
  it('words the title, description and headline from the data', () => {
    const v = marketView(marketBrief())
    expect(v.title).toBe('Family Medicine clinicians in Fulton County, Georgia: supply, age and pay | NPI Data')
    expect(v.heading).toBe('Family Medicine in Fulton County, Georgia')
    expect(v.description).toContain('420 clinicians')
    expect(v.description).toContain('39.4 per 100,000')
  })

  it('names a metro area and the country', () => {
    expect(marketView(marketBrief({ area: { level: 'Metro', code: '12060', name: 'Atlanta-Sandy Springs-Roswell, GA', state: null, countyCount: 29 } })).areaPhrase).toBe(
      'the Atlanta-Sandy Springs-Roswell, GA metro area',
    )
    expect(marketView(marketBrief({ area: { level: 'National', code: null, name: 'United States', state: null, countyCount: 3100 } })).areaPhrase).toBe('the United States')
  })

  it('has the four headline tiles, with the comparison and the known-year base', () => {
    const v = marketView(marketBrief())
    expect(v.tiles.map((t) => t.value)).toEqual(['39.4', '420', '30%', '41'])
    expect(v.tiles[0].delta).toBe('United States: 27.8')
    expect(v.tiles[2].delta).toContain('300 of 420')
  })

  it('compares the area with its state and the country, and the table agrees with the bars', () => {
    const v = marketView(marketBrief({ supply: { ...marketBrief().supply!, statePer100k: 31.2 } }))
    expect(v.supplyBars.map((b) => b.label)).toEqual(['Fulton County, Georgia', 'GA (state)', 'United States'])
    expect(v.supplyTable.rows).toEqual(v.supplyBars.map((b) => [b.label, b.value.toFixed(1)]))
  })

  it('draws the age bands in order with the unknown group last, and says what the year covers', () => {
    const v = marketView(marketBrief())
    expect(v.ageItems.map((i) => i.label)).toEqual(['0-9', '10-19', '20-29', '30-39', '40+', 'Unknown'])
    expect(v.ageItems.reduce((n, i) => n + i.value, 0)).toBe(420)
    expect(v.ageNote).toMatch(/Medicare billers only/)
    expect(v.ageNote).toMatch(/not a forecast/)
  })

  it('leaves a section out when the API has none, and never invents a rate', () => {
    const v = marketView(marketBrief({ supply: { ...marketBrief().supply!, per100k: null, population: null, nationalPer100k: 27.8 }, pay: null, medicare: null, billing: null, demand: null }))
    expect(v.supplyBars).toEqual([])
    expect(v.tiles[0].value).toBe('—')
    expect(v.payBars).toEqual([])
    expect(v.medicareRows).toEqual([])
    expect(v.orgBars).toEqual([])
    expect(v.demandRows).toEqual([])
  })

  it('without computed supply there are no supply tiles', () => {
    const v = marketView(marketBrief({ supply: null, age: null, pipeline: null }))
    expect(v.hasSupply).toBe(false)
    expect(v.tiles).toEqual([])
  })

  it('links to organization pages, the search and the county, and says billing is not employment', () => {
    const v = marketView(marketBrief())
    expect(v.orgBars[0].href).toBe('/organization/1000000001')
    expect(v.searchHref).toContain('/search?')
    expect(v.searchHref).toContain('207Q00000X')
    expect(v.searchHref).toContain('13121')
    expect(v.countyHref).toBe('/shortage-areas/13121')
    expect(JSON.stringify(v)).not.toMatch(/employ(ed|er|ee)s? (by|of)/i)
  })

  it('has no search link for a metro area (the search cannot filter by metro)', () => {
    expect(marketView(marketBrief({ area: { level: 'Metro', code: '12060', name: 'Atlanta', state: null, countyCount: 29 } })).searchHref).toBeNull()
  })

  it('formats pay and demand rows', () => {
    const v = marketView(marketBrief())
    expect(v.payTable.rows[2]).toEqual(['Median', '$232,180'])
    expect(v.demandRows).toContainEqual({ label: 'Counties with a primary care shortage area', value: '1' })
    expect(v.demandRows).toContainEqual({ label: 'Median household income', value: '$87,000' })
    const avg = marketView(marketBrief({ demand: { ...marketBrief().demand!, medianHouseholdIncomeIsAverage: true } }))
    expect(avg.demandRows.some((r) => r.label.includes('average of counties'))).toBe(true)
  })
})
