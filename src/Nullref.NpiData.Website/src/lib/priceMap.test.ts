import { readFileSync } from 'node:fs'
import { describe, expect, it } from 'vitest'
import type { FeeScheduleCode, FeeScheduleCountyAmount } from './api'
import {
  amountFor,
  changePercent,
  formatChange,
  formatDollars,
  localityRows,
  parseCode,
  parseSetting,
  priceBucket,
  priceIndex,
  priceLabels,
  pricePath,
  priceToken,
  summarize,
} from './priceMap'

const county = (fips: string, nonFacility: number | null, facility: number | null = null): FeeScheduleCountyAmount =>
  ({ countyFips: fips, carrierNumber: '10212', localityCode: '01', nonFacilityAmount: nonFacility, facilityAmount: facility }) as FeeScheduleCountyAmount

describe('amounts', () => {
  it('reads the setting and never turns a missing amount into zero', () => {
    const row = { nonFacilityAmount: 90, facilityAmount: null }
    expect(amountFor(row, 'NonFacility')).toBe(90)
    expect(amountFor(row, 'Facility')).toBeNull()
    expect(amountFor({}, 'NonFacility')).toBeNull()
    expect(amountFor({ facilityAmount: 0 }, 'Facility')).toBe(0)
  })
  it('formats dollars to the cent and says so when Medicare does not pay', () => {
    expect(formatDollars(1234.5)).toBe('$1,234.50')
    expect(formatDollars(0)).toBe('$0.00')
    expect(formatDollars(null)).toBe('Not paid')
    expect(formatDollars(undefined)).toBe('Not paid')
  })
  it('accepts only the facility setting by name and defaults to the office', () => {
    expect(parseSetting('Facility')).toBe('Facility')
    expect(parseSetting('facility')).toBe('NonFacility')
    expect(parseSetting(null)).toBe('NonFacility')
  })
})

describe('codes', () => {
  it('takes five letters or digits, upper-cased, and nothing else', () => {
    expect(parseCode(' g0439 ')).toBe('G0439')
    expect(parseCode('9921')).toBeNull()
    expect(parseCode('992134')).toBeNull()
    expect(parseCode('9921-')).toBeNull()
    expect(pricePath('g0439')).toBe('/price/G0439')
  })
})

describe('year over year', () => {
  it('computes a percent change only against a positive earlier amount', () => {
    expect(changePercent(110, 100)).toBeCloseTo(10)
    expect(changePercent(90, 100)).toBeCloseTo(-10)
    expect(changePercent(null, 100)).toBeNull()
    expect(changePercent(100, null)).toBeNull()
    expect(changePercent(100, 0)).toBeNull()
  })
  it('prints a sign, one decimal and a real minus', () => {
    expect(formatChange(2.27)).toBe('+2.3%')
    expect(formatChange(-0.44)).toBe('−0.4%')
    expect(formatChange(0.01)).toBe('No change')
    expect(formatChange(null)).toBe('')
  })
})

describe('price steps', () => {
  it('puts the highest amounts in step 5 and ties at a cut point in the lower step', () => {
    const cuts = [10, 20, 30, 40]
    expect([5, 10, 11, 20, 30, 40, 41].map((x) => priceBucket(x, cuts))).toEqual([1, 1, 2, 2, 3, 4, 5])
    expect(priceBucket(5, [])).toBe(1)
  })
  it('colors only counties with an amount in the chosen setting, in quintiles', () => {
    const items = Array.from({ length: 10 }, (_, i) => county(String(10001 + i), (i + 1) * 10, i === 0 ? null : 5))
    const { index, cuts } = priceIndex(items, 'NonFacility')
    expect(cuts).toEqual([20, 40, 60, 80])
    expect(index.get('10001')?.bucket).toBe(1)
    expect(index.get('10010')?.bucket).toBe(5)
    const facility = priceIndex(items, 'Facility')
    expect(facility.index.has('10001')).toBe(false)
    expect(facility.index.size).toBe(9)
  })
  it('with fewer than five counties colors them all one step and gives no cut points', () => {
    const { index, cuts } = priceIndex([county('13121', 90), county('48453', 85)], 'NonFacility')
    expect(cuts).toEqual([])
    expect([...index.values()].every((e) => e.bucket === 1)).toBe(true)
  })
  it('labels the steps with the cut points and tells a shared amount once', () => {
    expect(priceLabels([85, 85, 90, 95])).toEqual(['$85.00 or less', '$85.00', '$85.00 to $90.00', '$90.00 to $95.00', 'More than $95.00'])
    expect(priceLabels([])).toHaveLength(5)
  })
})

const code = {
  hcpcsCode: '99213',
  year: 2026,
  previousYear: 2025,
  years: [2026, 2025],
  localities: [
    { carrierNumber: '10212', localityCode: '01', name: 'ATLANTA', state: 'GA', countyCount: 5, nonFacilityAmount: 90, facilityAmount: 55, previousNonFacilityAmount: 88, previousFacilityAmount: 54 },
    { carrierNumber: '04412', localityCode: '99', name: 'REST OF TEXAS', state: 'TX', countyCount: 200, nonFacilityAmount: 85, facilityAmount: null, previousNonFacilityAmount: null, previousFacilityAmount: null },
    { carrierNumber: '06102', localityCode: '16', name: 'CHICAGO', state: 'IL', countyCount: 1, nonFacilityAmount: 95, facilityAmount: 58, previousNonFacilityAmount: 94, previousFacilityAmount: 57 },
  ],
} as unknown as FeeScheduleCode

describe('locality rows', () => {
  it('reads the setting and its own previous year', () => {
    const office = localityRows(code, 'NonFacility')
    expect(office[0]).toMatchObject({ key: '10212-01', name: 'ATLANTA', amount: 90, previous: 88 })
    expect(office[0].change).toBeCloseTo(2.27, 1)
    expect(office[1].change).toBeNull()
    const facility = localityRows(code, 'Facility')
    expect(facility[0]).toMatchObject({ amount: 55, previous: 54 })
    expect(facility[1].amount).toBeNull()
    expect(localityRows(undefined, 'Facility')).toEqual([])
  })
  it('summarizes only the localities that are paid', () => {
    expect(summarize(localityRows(code, 'NonFacility'))).toEqual({ priced: 3, low: 85, median: 90, high: 95 })
    expect(summarize(localityRows(code, 'Facility'))).toEqual({ priced: 2, low: 55, median: 56.5, high: 58 })
    expect(summarize([])).toEqual({ priced: 0, low: null, median: null, high: null })
  })
})

/** The ramp lives in index.css so both themes keep it in step with the rest of the palette. */
describe('price color ramp', () => {
  const css = readFileSync(new URL('../index.css', import.meta.url), 'utf8')
  const block = (selector: RegExp) => {
    const out: Record<string, string> = {}
    for (const m of (selector.exec(css)?.[1] ?? '').matchAll(/--([\w-]+):\s*([^;]+);/g)) out[m[1]] = m[2].trim()
    return out
  }
  const light = block(/:root\s*\{([^}]*)\}/)
  const themes = { light, dark: { ...light, ...block(/\[data-theme='dark'\]\s*\{([^}]*)\}/) } }
  const channel = (hex: string, i: number) => {
    const c = Number.parseInt(hex.slice(1 + i * 2, 3 + i * 2), 16) / 255
    return c <= 0.03928 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4)
  }
  const lum = (hex: string) => 0.2126 * channel(hex, 0) + 0.7152 * channel(hex, 1) + 0.0722 * channel(hex, 2)
  const ratio = (a: string, b: string) => {
    const [hi, lo] = [lum(a), lum(b)].sort((x, y) => y - x)
    return (hi + 0.05) / (lo + 0.05)
  }
  const color = (theme: 'light' | 'dark', bucket: 0 | 1 | 2 | 3 | 4 | 5) => themes[theme][priceToken(bucket).slice(2)]

  for (const theme of ['light', 'dark'] as const) {
    it(`${theme}: every step is defined and the order is carried by lightness`, () => {
      const ramp = ([1, 2, 3, 4, 5] as const).map((b) => color(theme, b))
      expect(ramp.every((c) => /^#[0-9a-f]{6}$/i.test(c ?? ''))).toBe(true)
      const steps = ramp.map(lum)
      expect(steps).toEqual([...steps].sort((a, b) => (theme === 'light' ? b - a : a - b)))
    })
    it(`${theme}: neighbouring steps and the no-data fill are told apart, and the top step stands out from the page (3:1)`, () => {
      for (const b of [2, 3, 4, 5] as const)
        expect(ratio(color(theme, b), color(theme, (b - 1) as 1 | 2 | 3 | 4))).toBeGreaterThanOrEqual(1.25)
      expect(ratio(color(theme, 1), color(theme, 0))).toBeGreaterThanOrEqual(1.1)
      expect(ratio(color(theme, 5), themes[theme]['color-bg'])).toBeGreaterThanOrEqual(3)
    })
    it(`${theme}: the price ramp is its own hue, not the shortage or supply ramp`, () => {
      for (const b of [1, 2, 3, 4, 5] as const) {
        expect(color(theme, b)).not.toBe(themes[theme][`color-shortage-${b}`])
        expect(color(theme, b)).not.toBe(themes[theme][`color-supply-${b}`])
      }
    })
  }
})
