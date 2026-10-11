import { readFileSync } from 'node:fs'
import { describe, expect, it } from 'vitest'
import type { AreaCountySupply, CountySummary } from './api'
import {
  BUCKETS,
  EMPTY_MAP_STATE,
  bucketLabels,
  bucketToken,
  countyIndex,
  fipsByBucket,
  parseMapParams,
  scoreBucket,
  serializeMapParams,
  shortagePath,
  supplyBucket,
  supplyIndex,
  tableRows,
} from './shortageMap'
import type { CountyFeatureProps } from './shortageMap'

const summary = (
  countyFips: string,
  layer: CountySummary['layer'],
  designationCount: number,
  score: number | null,
): CountySummary => ({ countyFips, layer, designationCount, score }) as CountySummary

describe('scoreBucket', () => {
  it('cuts HPSA scores at 5, 10, 15 and 20', () => {
    const cases: [number, number][] = [
      [0, 1],
      [1, 1],
      [5, 1],
      [6, 2],
      [10, 2],
      [11, 3],
      [15, 3],
      [16, 4],
      [20, 4],
      [21, 5],
      [26, 5],
    ]
    for (const [score, bucket] of cases) expect(scoreBucket('PrimaryCare', score)).toBe(bucket)
    expect(scoreBucket('Dental', 26)).toBe(5)
  })

  it('treats a missing score as the lowest step, never as no designation', () => {
    expect(scoreBucket('MentalHealth', null)).toBe(1)
    expect(scoreBucket('MedicallyUnderserved', undefined)).toBe(1)
  })

  it('reads a low Index of Medical Underservice as worse', () => {
    expect(scoreBucket('MedicallyUnderserved', 40)).toBe(5)
    expect(scoreBucket('MedicallyUnderserved', 45)).toBe(5)
    expect(scoreBucket('MedicallyUnderserved', 52)).toBe(4)
    expect(scoreBucket('MedicallyUnderserved', 57)).toBe(3)
    expect(scoreBucket('MedicallyUnderserved', 60)).toBe(2)
    expect(scoreBucket('MedicallyUnderserved', 61.2)).toBe(1)
  })

  it('has a legend label for every step of every layer', () => {
    for (const layer of ['PrimaryCare', 'MedicallyUnderserved'] as const)
      expect(bucketLabels(layer)).toHaveLength(BUCKETS.length)
  })
})

describe('county index and table', () => {
  const items = [
    summary('13121', 'PrimaryCare', 2, 17),
    summary('13121', 'Dental', 1, 9),
    summary('48201', 'PrimaryCare', 1, 22),
    summary('48453', 'PrimaryCare', 1, null),
    summary('13121', 'MedicallyUnderserved', 2, 48.1),
  ]
  const geo: CountyFeatureProps[] = [
    { GEOID: '13121', NAME: 'Fulton', STUSPS: 'GA' },
    { GEOID: '48201', NAME: 'Harris', STUSPS: 'TX' },
    { GEOID: '48453', NAME: 'Travis', STUSPS: 'TX' },
    { GEOID: '17031', NAME: 'Cook', STUSPS: 'IL' },
  ]

  it('keeps only the chosen layer', () => {
    const index = countyIndex(items, 'PrimaryCare')
    expect([...index.keys()].sort()).toEqual(['13121', '48201', '48453'])
    expect(index.get('13121')).toEqual({ count: 2, score: 17, bucket: 4 })
    expect(index.get('48453')).toEqual({ count: 1, score: null, bucket: 1 })
  })

  it('groups FIPS codes by step for the map colors', () => {
    expect(fipsByBucket(countyIndex(items, 'PrimaryCare'))).toEqual({
      1: ['48453'],
      2: [],
      3: [],
      4: ['13121'],
      5: ['48201'],
    })
  })

  it('lists exactly the counties with a designation, worst first, unscored last', () => {
    const rows = tableRows(geo, countyIndex(items, 'PrimaryCare'), 'PrimaryCare')
    expect(rows.map((r) => r.fips)).toEqual(['48201', '13121', '48453'])
    expect(rows.map((r) => r.fips)).not.toContain('17031')
  })

  it('also lists territory counties the boundary file does not draw, named by FIPS', () => {
    const rows = tableRows(
      geo,
      countyIndex([...items, summary('66010', 'PrimaryCare', 1, 12)], 'PrimaryCare'),
      'PrimaryCare',
    )
    const guam = rows.find((r) => r.fips === '66010')
    expect(guam).toMatchObject({ name: 'County 010', state: 'GU', score: 12 })
    expect(rows.map((r) => r.fips)).toEqual(['48201', '13121', '66010', '48453'])
  })

  it('puts the lowest index first for medically underserved', () => {
    const more = [...items, summary('48201', 'MedicallyUnderserved', 1, 41)]
    const rows = tableRows(geo, countyIndex(more, 'MedicallyUnderserved'), 'MedicallyUnderserved')
    expect(rows.map((r) => r.fips)).toEqual(['48201', '13121'])
  })
})

describe('URL state', () => {
  it('has clean defaults', () => {
    expect(parseMapParams(new URLSearchParams())).toEqual(EMPTY_MAP_STATE)
    expect(serializeMapParams(EMPTY_MAP_STATE).toString()).toBe('')
  })

  it('round-trips the layer and the view', () => {
    const state = {
      ...EMPTY_MAP_STATE,
      layer: 'MentalHealth' as const,
      lng: -98.5,
      lat: 39.8,
      zoom: 3.5,
    }
    const q = serializeMapParams(state)
    expect(q.get('discipline')).toBe('MentalHealth')
    expect(parseMapParams(q)).toEqual(state)
  })

  it('ignores an unknown layer, a bad county and a partial or out-of-range view', () => {
    const q = new URLSearchParams('discipline=Podiatry&fips=1312&lng=-98&lat=39')
    expect(parseMapParams(q)).toEqual(EMPTY_MAP_STATE)
    expect(parseMapParams(new URLSearchParams('lng=500&lat=39&zoom=3')).lng).toBeNull()
  })

  it('takes the county from the route first, then the fips parameter', () => {
    expect(parseMapParams(new URLSearchParams('fips=48201'), '13121').fips).toBe('13121')
    expect(parseMapParams(new URLSearchParams('fips=48201')).fips).toBe('48201')
  })

  it('builds the page path with the county in the path and the rest in the query', () => {
    expect(shortagePath(null, new URLSearchParams())).toBe('/shortage-areas')
    expect(shortagePath('13121', new URLSearchParams('discipline=Dental'))).toBe(
      '/shortage-areas/13121?discipline=Dental',
    )
  })
})

/** The ramp lives in index.css so both themes keep it in step with the rest of the palette. */
describe('shortage color ramp', () => {
  const css = readFileSync(new URL('../index.css', import.meta.url), 'utf8')
  const block = (selector: RegExp) => {
    const out: Record<string, string> = {}
    for (const m of (selector.exec(css)?.[1] ?? '').matchAll(/--([\w-]+):\s*([^;]+);/g))
      out[m[1]] = m[2].trim()
    return out
  }
  const light = block(/:root\s*\{([^}]*)\}/)
  const themes = { light, dark: { ...light, ...block(/\[data-theme='dark'\]\s*\{([^}]*)\}/) } }

  const channel = (hex: string, i: number) => {
    const c = Number.parseInt(hex.slice(1 + i * 2, 3 + i * 2), 16) / 255
    return c <= 0.03928 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4)
  }
  const lum = (hex: string) =>
    0.2126 * channel(hex, 0) + 0.7152 * channel(hex, 1) + 0.0722 * channel(hex, 2)
  const ratio = (a: string, b: string) => {
    const [hi, lo] = [lum(a), lum(b)].sort((x, y) => y - x)
    return (hi + 0.05) / (lo + 0.05)
  }
  const color = (theme: 'light' | 'dark', bucket: 0 | 1 | 2 | 3 | 4 | 5, layer?: 'Supply') =>
    themes[theme][bucketToken(bucket, layer).slice(2)]

  for (const theme of ['light', 'dark'] as const) {
    it(`${theme}: every step is defined and the order is carried by lightness`, () => {
      const ramp = ([0, 1, 2, 3, 4, 5] as const).map((b) => color(theme, b))
      expect(ramp.every((c) => /^#[0-9a-f]{6}$/i.test(c ?? ''))).toBe(true)
      const steps = ramp.slice(1).map(lum)
      const sorted = [...steps].sort((a, b) => (theme === 'light' ? b - a : a - b))
      expect(steps).toEqual(sorted)
    })

    it(`${theme}: neighbouring steps and the no-designation fill are told apart`, () => {
      for (const b of [2, 3, 4, 5] as const)
        expect(
          ratio(color(theme, b), color(theme, (b - 1) as 1 | 2 | 3 | 4)),
        ).toBeGreaterThanOrEqual(1.25)
      expect(ratio(color(theme, 1), color(theme, 0))).toBeGreaterThanOrEqual(1.1)
    })

    it(`${theme}: the strongest step stands out from the page background (3:1)`, () => {
      expect(ratio(color(theme, 5), themes[theme]['color-bg'])).toBeGreaterThanOrEqual(3)
    })

    it(`${theme}: the supply ramp is complete, ordered by lightness and told apart from the HPSA ramp`, () => {
      const ramp = ([1, 2, 3, 4, 5] as const).map((b) => color(theme, b, 'Supply'))
      expect(ramp.every((c) => /^#[0-9a-f]{6}$/i.test(c ?? ''))).toBe(true)
      const steps = ramp.map(lum)
      expect(steps).toEqual([...steps].sort((a, b) => (theme === 'light' ? b - a : a - b)))
      for (const b of [2, 3, 4, 5] as const)
        expect(
          ratio(color(theme, b, 'Supply'), color(theme, (b - 1) as 1 | 2 | 3 | 4, 'Supply')),
        ).toBeGreaterThanOrEqual(1.25)
      expect(ratio(color(theme, 1, 'Supply'), color(theme, 0))).toBeGreaterThanOrEqual(1.1)
      expect(ratio(color(theme, 5, 'Supply'), themes[theme]['color-bg'])).toBeGreaterThanOrEqual(3)
      for (const b of [1, 2, 3, 4, 5] as const)
        expect(color(theme, b, 'Supply')).not.toBe(color(theme, b))
    })

    it(`${theme}: the selected outline contrasts with the page (3:1); the map also draws it with a page-colored halo`, () => {
      expect(
        ratio(themes[theme]['color-shortage-selected'], themes[theme]['color-bg']),
      ).toBeGreaterThanOrEqual(3)
    })
  }
})

const supply = (countyFips: string, per100k: number | null, providerCount = 1): AreaCountySupply =>
  ({ countyFips, per100k, providerCount }) as AreaCountySupply

describe('supply layer', () => {
  it('makes quintiles of the counties that have a rate, the fewest providers in the darkest step', () => {
    const items = Array.from({ length: 10 }, (_, i) => supply(String(10001 + i), (i + 1) * 10))
    const { index, cuts } = supplyIndex(items)
    expect(cuts).toEqual([20, 40, 60, 80])
    expect(index.get('10001')?.bucket).toBe(5)
    expect(index.get('10002')?.bucket).toBe(5)
    expect(index.get('10003')?.bucket).toBe(4)
    expect(index.get('10004')?.bucket).toBe(4)
    expect(index.get('10009')?.bucket).toBe(1)
    expect(index.get('10010')?.bucket).toBe(1)
    expect(supplyBucket(0, cuts)).toBe(5)
    expect(supplyBucket(1000, cuts)).toBe(1)
  })

  it('leaves a county without a rate uncolored and keeps a zero rate in the darkest step', () => {
    const items = [
      supply('01001', null, 4),
      supply('01003', 0, 0),
      ...[5, 10, 20, 40, 80].map((r, i) => supply(String(2000 + i + 1).padStart(5, '0'), r)),
    ]
    const { index } = supplyIndex(items)
    expect(index.has('01001')).toBe(false)
    expect(index.get('01003')).toMatchObject({ bucket: 5, count: 0, score: 0 })
  })

  it('has no cut points with fewer than five rated counties', () => {
    const { index, cuts } = supplyIndex([supply('01001', 5), supply('01003', 9)])
    expect(cuts).toEqual([])
    expect(index.size).toBe(2)
    expect(bucketLabels('Supply', cuts)).toHaveLength(5)
  })

  it('states the cut points in the legend labels', () => {
    const labels = bucketLabels('Supply', [30, 50, 70, 90])
    expect(labels[0]).toBe('More than 90 per 100,000')
    expect(labels[2]).toBe('50 to 70')
    expect(labels[4]).toBe('30 or fewer per 100,000')
  })

  it('never reads an HRSA summary into the supply layer', () => {
    expect(countyIndex([summary('13121', 'PrimaryCare', 1, 12)], 'Supply').size).toBe(0)
  })

  it('keeps the field in the address only for the supply layer and only when it is not the default', () => {
    const state = parseMapParams(new URLSearchParams('discipline=Supply&supplyGroup=Dentistry'))
    expect(state.layer).toBe('Supply')
    expect(state.supplyGroup).toBe('Dentistry')
    expect(serializeMapParams(state).toString()).toBe('discipline=Supply&supplyGroup=Dentistry')
    expect(
      serializeMapParams({ ...state, supplyGroup: 'Primary care' }).toString(),
    ).toBe('discipline=Supply')
    expect(serializeMapParams({ ...state, layer: 'Dental' }).toString()).toBe('discipline=Dental')
    expect(parseMapParams(new URLSearchParams('discipline=Nope')).layer).toBe('PrimaryCare')
  })
})
