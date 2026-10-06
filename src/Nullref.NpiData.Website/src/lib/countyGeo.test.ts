import { describe, expect, it } from 'vitest'
import { CONUS_BOUNDS, boundsOf, countyBounds, stateBounds, statesInGeo } from './countyGeo'
import type { CountyFeature, CountyGeo } from './countyGeo'

const square = (
  id: string,
  state: string,
  w: number,
  s: number,
  e: number,
  n: number,
): CountyFeature => ({
  type: 'Feature',
  properties: { GEOID: id, NAME: id, STUSPS: state },
  geometry: {
    type: 'Polygon',
    coordinates: [
      [
        [w, s],
        [e, s],
        [e, n],
        [w, n],
        [w, s],
      ],
    ],
  },
})

const geo: CountyGeo = {
  type: 'FeatureCollection',
  features: [
    square('13121', 'GA', -85, 33, -84, 34),
    square('13089', 'GA', -84.5, 33.5, -83, 35),
    {
      type: 'Feature',
      properties: { GEOID: '02016', NAME: 'Aleutians West', STUSPS: 'AK' },
      geometry: {
        type: 'MultiPolygon',
        coordinates: [
          [
            [
              [-188, 51],
              [-170, 51],
              [-170, 55],
              [-188, 51],
            ],
          ],
          [
            [
              [-160, 58],
              [-150, 58],
              [-150, 60],
              [-160, 58],
            ],
          ],
        ],
      },
    },
  ],
}

describe('county bounds', () => {
  it('covers every polygon of a state', () => {
    expect(stateBounds(geo, 'GA')).toEqual([
      [-85, 33],
      [-83, 35],
    ])
  })

  it('walks every part of a multipolygon, including west of -180', () => {
    expect(countyBounds(geo, '02016')).toEqual([
      [-188, 51],
      [-150, 60],
    ])
  })

  it('is null for nothing', () => {
    expect(countyBounds(geo, '99999')).toBeNull()
    expect(boundsOf([])).toBeNull()
  })

  it('lists only the states present, in the given order', () => {
    const states = [{ code: 'AK' }, { code: 'GA' }, { code: 'TX' }]
    expect(statesInGeo(geo, states).map((s) => s.code)).toEqual(['AK', 'GA'])
  })

  it('has a sensible first view for the lower 48', () => {
    expect(CONUS_BOUNDS[0][0]).toBeLessThan(CONUS_BOUNDS[1][0])
    expect(CONUS_BOUNDS[0][1]).toBeLessThan(CONUS_BOUNDS[1][1])
  })
})
