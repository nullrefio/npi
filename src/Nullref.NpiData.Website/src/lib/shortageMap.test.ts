import { readFileSync } from 'node:fs'
import { describe, expect, it } from 'vitest'
import type { CountySummary } from './api'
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

  it('groups FIPS codes by step for the map colours', () => {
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
describe('shortage colour ramp', () => {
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
  const colour = (theme: 'light' | 'dark', bucket: 0 | 1 | 2 | 3 | 4 | 5) =>
    themes[theme][bucketToken(bucket).slice(2)]

  for (const theme of ['light', 'dark'] as const) {
    it(`${theme}: every step is defined and the order is carried by lightness`, () => {
      const ramp = ([0, 1, 2, 3, 4, 5] as const).map((b) => colour(theme, b))
      expect(ramp.every((c) => /^#[0-9a-f]{6}$/i.test(c ?? ''))).toBe(true)
      const steps = ramp.slice(1).map(lum)
      const sorted = [...steps].sort((a, b) => (theme === 'light' ? b - a : a - b))
      expect(steps).toEqual(sorted)
    })

    it(`${theme}: neighbouring steps and the no-designation fill are told apart`, () => {
      for (const b of [2, 3, 4, 5] as const)
        expect(
          ratio(colour(theme, b), colour(theme, (b - 1) as 1 | 2 | 3 | 4)),
        ).toBeGreaterThanOrEqual(1.25)
      expect(ratio(colour(theme, 1), colour(theme, 0))).toBeGreaterThanOrEqual(1.1)
    })

    it(`${theme}: the strongest step stands out from the page background (3:1)`, () => {
      expect(ratio(colour(theme, 5), themes[theme]['color-bg'])).toBeGreaterThanOrEqual(3)
    })

    it(`${theme}: the selected outline contrasts with the page (3:1); the map also draws it with a page-coloured halo`, () => {
      expect(
        ratio(themes[theme]['color-shortage-selected'], themes[theme]['color-bg']),
      ).toBeGreaterThanOrEqual(3)
    })
  }
})
