import { readFileSync } from 'node:fs'
import { describe, expect, it } from 'vitest'
import type { MarketMetricResult } from './api'
import {
  GAP_CUTS,
  MARKET_METRICS,
  formatMetric,
  metricBucket,
  metricIndex,
  metricInfo,
  metricLabels,
  metricToken,
} from './marketMetric'
import {
  EMPTY_MAP_STATE,
  bucketToken,
  fipsByBucket,
  parseMapParams,
  serializeMapParams,
  tableRows,
} from './shortageMap'
import type { CountyFeatureProps } from './shortageMap'

const county = (countyFips: string, value: number | null, providerCount = 5) => ({
  countyFips,
  value,
  providerCount,
  population: 100000,
})
const result = (counties: ReturnType<typeof county>[]) => ({ counties }) as unknown as MarketMetricResult
const geo = (fips: string): CountyFeatureProps => ({ GEOID: fips, NAME: `C${fips}`, STUSPS: 'GA' }) as CountyFeatureProps

describe('metric steps', () => {
  it('puts a value on a cut in the lower step, and the supply gap on fixed cuts around the national rate', () => {
    expect(GAP_CUTS).toEqual([50, 80, 120, 200])
    expect([0, 50, 51, 80, 100, 120, 121, 200, 201].map((v) => metricBucket(v, GAP_CUTS))).toEqual([
      1, 1, 2, 2, 3, 3, 4, 4, 5,
    ])
    expect(metricBucket(5, [])).toBe(1)
  })

  it('grades the quintiles of the counties that have a value and leaves the others uncolored', () => {
    const rows = Array.from({ length: 10 }, (_, i) => county(String(10001 + i), (i + 1) * 0.01))
    rows.push(county('10099', null, 3))
    const { index, cuts } = metricIndex(result(rows), 'RetirementExposure')
    expect(cuts).toEqual([0.02, 0.04, 0.06, 0.08])
    expect(index.get('10001')?.bucket).toBe(1)
    expect(index.get('10010')?.bucket).toBe(5)
    expect(index.has('10099')).toBe(false)
  })

  it('has no quintiles with fewer than five values, but the gap always has its fixed cuts', () => {
    const few = result([county('10001', 0.2), county('10002', 0.4)])
    expect(metricIndex(few, 'RetirementExposure').cuts).toEqual([])
    expect(metricIndex(few, 'RetirementExposure').index.size).toBe(2)
    expect(metricIndex(result([county('10001', 40)]), 'SupplyGap').cuts).toEqual([...GAP_CUTS])
    expect(metricIndex(undefined, 'SupplyGap').index.size).toBe(0)
  })

  it('keeps a zero in the lowest step', () => {
    expect(metricIndex(result([county('10001', 0, 0)]), 'SupplyGap').index.get('10001')).toMatchObject({
      bucket: 1,
      count: 0,
      score: 0,
    })
  })

  it('states the cut points in the legend labels', () => {
    expect(metricLabels('SupplyGap', [...GAP_CUTS])).toEqual([
      '50% or less of national',
      '50% to 80%',
      '80% to 120%: near national',
      '120% to 200%',
      'More than 200% of national',
    ])
    expect(metricLabels('RetirementExposure', [0.2, 0.3, 0.4, 0.5])[0]).toBe('20% or less')
    expect(metricLabels('SupplyPer100k', [])).toHaveLength(5)
  })

  it('formats each metric for people', () => {
    expect(formatMetric('SupplyGap', 86.4)).toBe('86% of national')
    expect(formatMetric('RetirementExposure', 0.256)).toBe('25.6%')
    expect(formatMetric('SupplyPer100k', 12.34)).toBe('12.3')
    expect(formatMetric('NewNpiPer100k', null)).toBe('Not shown')
  })

  it('chooses the diverging ramp for the gap only', () => {
    expect(metricToken(3, 'SupplyGap')).toBe('--color-gap-3')
    expect(metricToken(3, 'SupplyPer100k')).toBe('--color-metric-3')
    expect(metricToken(0, 'SupplyGap')).toBe('--color-shortage-none')
    expect(bucketToken(2, 'Market', 'SupplyGap')).toBe('--color-gap-2')
    expect(bucketToken(2, 'Market')).toBe('--color-gap-2')
  })
})

describe('map and table agree', () => {
  const rows = [
    county('13001', 40),
    county('13003', 95),
    county('13005', 250),
    county('13007', null, 2),
    county('13009', 100),
  ]
  const { index } = metricIndex(result(rows), 'SupplyGap')
  const counties = ['13001', '13003', '13005', '13007', '13009'].map(geo)

  it('lists exactly the counties the map colors, with the same step and value', () => {
    const table = tableRows(counties, index, 'Market')
    expect(table.map((r) => r.fips).sort()).toEqual(
      Object.values(fipsByBucket(index)).flat().sort(),
    )
    for (const r of table) {
      expect(r.bucket).toBe(index.get(r.fips)?.bucket)
      expect(r.score).toBe(index.get(r.fips)?.score)
    }
    expect(table.some((r) => r.fips === '13007')).toBe(false)
  })

  it('ranks the lowest gap first for the gap and the highest first for the others', () => {
    expect(tableRows(counties, index, 'Market').map((r) => r.fips)).toEqual(['13001', '13003', '13009', '13005'])
    expect(metricInfo('SupplyGap').ascending).toBe(true)
    expect(tableRows(counties, index, 'Market', true).map((r) => r.fips)).toEqual(['13005', '13009', '13003', '13001'])
    expect(MARKET_METRICS.filter((m) => !m.ascending).map((m) => m.value)).toEqual([
      'RetirementExposure',
      'NewNpiPer100k',
      'LocumReadyShare',
    ])
  })
})

describe('market layer address', () => {
  it('round-trips the layer, metric, specialty and field, leaving defaults out', () => {
    const q = new URLSearchParams('discipline=Market&metric=RetirementExposure&slug=family-medicine')
    const state = parseMapParams(q)
    expect(state).toMatchObject({ layer: 'Market', metric: 'RetirementExposure', slug: 'family-medicine' })
    expect(serializeMapParams(state).toString()).toBe(q.toString().replace('discipline=Market&metric=RetirementExposure&slug=family-medicine', 'discipline=Market&metric=RetirementExposure&slug=family-medicine'))
    expect(serializeMapParams({ ...EMPTY_MAP_STATE, layer: 'Market' }).toString()).toBe('discipline=Market')
    const group = parseMapParams(new URLSearchParams('discipline=Market&group=Dentistry'))
    expect(group.supplyGroup).toBe('Dentistry')
    expect(serializeMapParams(group).toString()).toBe('discipline=Market&supplyGroup=Dentistry')
    expect(serializeMapParams({ ...state, layer: 'Dental' }).toString()).toBe('discipline=Dental')
  })

  it('ignores a metric or slug it does not know', () => {
    const state = parseMapParams(new URLSearchParams('discipline=Market&metric=Bogus&slug=Not A Slug!'))
    expect(state.metric).toBe('SupplyGap')
    expect(state.slug).toBe('')
  })
})

/** The ramps live in index.css so both themes stay in step with the rest of the palette. */
describe('opportunity color ramps', () => {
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
  const ramp = (theme: 'light' | 'dark', metric: string) =>
    ([1, 2, 3, 4, 5] as const).map((b) => themes[theme][metricToken(b, metric).slice(2)])

  for (const theme of ['light', 'dark'] as const) {
    it(`${theme}: the sequential ramp is complete, ordered by lightness, told apart and strong at the end`, () => {
      const colors = ramp(theme, 'SupplyPer100k')
      expect(colors.every((c) => /^#[0-9a-f]{6}$/i.test(c ?? ''))).toBe(true)
      const steps = colors.map(lum)
      expect(steps).toEqual([...steps].sort((a, b) => (theme === 'light' ? b - a : a - b)))
      for (let i = 1; i < 5; i++) expect(ratio(colors[i], colors[i - 1])).toBeGreaterThanOrEqual(1.25)
      expect(ratio(colors[0], themes[theme]['color-shortage-none'])).toBeGreaterThanOrEqual(1.1)
      expect(ratio(colors[4], themes[theme]['color-bg'])).toBeGreaterThanOrEqual(3)
    })

    it(`${theme}: the diverging ramp is neutral in the middle, strongest at both ends and told apart`, () => {
      const colors = ramp(theme, 'SupplyGap')
      expect(colors.every((c) => /^#[0-9a-f]{6}$/i.test(c ?? ''))).toBe(true)
      const [a, b, c, d, e] = colors.map(lum)
      // Light theme: the middle is the lightest and the ends the darkest; dark theme: the reverse.
      const sign = theme === 'light' ? 1 : -1
      expect(sign * (c - b)).toBeGreaterThan(0)
      expect(sign * (c - d)).toBeGreaterThan(0)
      expect(sign * (b - a)).toBeGreaterThan(0)
      expect(sign * (d - e)).toBeGreaterThan(0)
      for (const [x, y] of [[0, 1], [1, 2], [2, 3], [3, 4]]) expect(ratio(colors[x], colors[y])).toBeGreaterThanOrEqual(1.25)
      expect(ratio(colors[2], themes[theme]['color-shortage-none'])).toBeGreaterThanOrEqual(1.1)
      expect(ratio(colors[0], themes[theme]['color-bg'])).toBeGreaterThanOrEqual(3)
      expect(ratio(colors[4], themes[theme]['color-bg'])).toBeGreaterThanOrEqual(3)
      // The two ends differ in hue, not only in lightness: the red channel leads on the orange side, the blue channel on the purple side.
      expect(Number.parseInt(colors[0].slice(1, 3), 16)).toBeGreaterThan(Number.parseInt(colors[0].slice(5, 7), 16))
      expect(Number.parseInt(colors[4].slice(5, 7), 16)).toBeGreaterThan(Number.parseInt(colors[4].slice(1, 3), 16))
    })
  }
})
