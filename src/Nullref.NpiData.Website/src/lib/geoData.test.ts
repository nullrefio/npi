import { readFileSync, statSync } from 'node:fs'
import { gzipSync } from 'node:zlib'
import { describe, expect, it } from 'vitest'

const path = new URL('../../public/geo/us-counties.geojson', import.meta.url)
const geo = JSON.parse(readFileSync(path, 'utf8')) as {
  features: { properties: { GEOID: string } }[]
}
const ids = geo.features.map((f) => f.properties.GEOID)

describe('us-counties.geojson', () => {
  it('has 3,221 counties with unique five-digit GEOIDs', () => {
    expect(ids).toHaveLength(3221)
    expect(new Set(ids).size).toBe(ids.length)
    expect(ids.every((id) => /^\d{5}$/.test(id))).toBe(true)
  })

  it('uses the 2020 Connecticut counties (not the 2022+ planning regions)', () => {
    expect(ids).toContain('09001')
    expect(ids).not.toContain('09110')
  })

  it('includes Puerto Rico', () => {
    expect(ids).toContain('72001')
  })

  it('stays within the size budget (gzip <= 2 MB)', () => {
    expect(statSync(path).size).toBeGreaterThan(0)
    expect(gzipSync(readFileSync(path)).length).toBeLessThanOrEqual(2 * 1024 * 1024)
  })
})
