import { readFileSync } from 'node:fs'
import { describe, expect, it } from 'vitest'
import type { MapPoint } from './api'
import { POINT_LAYERS, parsePointKeys, pointFeatures, pointPath, serializePointKeys } from './mapPoints'

const point = (extra: Partial<MapPoint>): MapPoint =>
  ({ id: 'DSH110001', name: 'Peachtree General', latitude: 33.88, longitude: -84.377, ...extra }) as MapPoint

describe('map point layers', () => {
  it('reads the layers a link asks for, in layer order, and ignores anything else', () => {
    expect(parsePointKeys(null)).toEqual([])
    expect(parsePointKeys('')).toEqual([])
    expect(parsePointKeys('vafacilities,HRSA340B')).toEqual(['hrsa340b', 'vafacilities'])
    expect(parsePointKeys('hospitals,vafacilities')).toEqual(['vafacilities'])
    expect(serializePointKeys(['hrsa340b', 'vafacilities'])).toBe('hrsa340b,vafacilities')
  })

  it('sends a 340B marker to its hospital only when it lists a CCN, and a VA marker to the VA page', () => {
    expect(pointPath({ layerKey: 'hrsa340b', point: point({ ccn: '110001' }) })).toBe('/facility/110001')
    expect(pointPath({ layerKey: 'hrsa340b', point: point({ ccn: null }) })).toBeNull()
    expect(pointPath({ layerKey: 'vafacilities', point: point({ id: 'vha_508' }) })).toBe('/va-facility/vha_508')
  })

  it('builds GeoJSON with longitude first', () => {
    const fc = pointFeatures([point({})])
    expect(fc.features[0].geometry.coordinates).toEqual([-84.377, 33.88])
    expect(fc.features[0].properties.id).toBe('DSH110001')
  })

  it('tells the two layers apart by size and outline as well as hue', () => {
    const [a, b] = POINT_LAYERS
    expect(a.radius).not.toBe(b.radius)
    expect(a.hollow).not.toBe(b.hollow)
    expect(a.token).not.toBe(b.token)
  })
})

describe('marker colors', () => {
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

  for (const theme of ['light', 'dark'] as const) {
    it(`${theme}: each marker color contrasts with the page (3:1)`, () => {
      for (const l of POINT_LAYERS) {
        const c = themes[theme][l.token.slice(2)]
        expect(c, l.token).toMatch(/^#[0-9a-f]{6}$/i)
        expect(ratio(c, themes[theme]['color-bg'])).toBeGreaterThanOrEqual(3)
      }
    })
  }
})
