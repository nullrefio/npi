/** The static boundary files built by tools/build-county-geojson. Only the properties the page uses are typed. */

export type Position = number[]
export type Ring = Position[]

export interface PolygonGeometry {
  type: 'Polygon'
  coordinates: Ring[]
}

export interface MultiPolygonGeometry {
  type: 'MultiPolygon'
  coordinates: Ring[][]
}

export type AreaGeometry = PolygonGeometry | MultiPolygonGeometry

export interface CountyProps {
  GEOID: string
  NAME: string
  STUSPS: string
}

export interface CountyFeature {
  type: 'Feature'
  properties: CountyProps
  geometry: AreaGeometry
}

export interface CountyGeo {
  type: 'FeatureCollection'
  features: CountyFeature[]
}

export interface StateOutlines {
  type: 'FeatureCollection'
  features: { type: 'Feature'; properties: { STUSPS: string }; geometry: unknown }[]
}

/** [[west, south], [east, north]] in degrees. Alaska's Aleutians lie west of -180 because the file shifts them to stay contiguous. */
export type Bounds = [[number, number], [number, number]]

/** The 48 contiguous states plus DC: the first view of the map. */
export const CONUS_BOUNDS: Bounds = [
  [-125.5, 24],
  [-66, 50],
]

function extend(bounds: Bounds | null, [lng, lat]: Position): Bounds {
  if (!bounds)
    return [
      [lng, lat],
      [lng, lat],
    ]
  return [
    [Math.min(bounds[0][0], lng), Math.min(bounds[0][1], lat)],
    [Math.max(bounds[1][0], lng), Math.max(bounds[1][1], lat)],
  ]
}

export function boundsOf(features: readonly CountyFeature[]): Bounds | null {
  let bounds: Bounds | null = null
  for (const f of features) {
    const polygons =
      f.geometry.type === 'Polygon' ? [f.geometry.coordinates] : f.geometry.coordinates
    for (const polygon of polygons)
      for (const position of polygon[0] ?? []) bounds = extend(bounds, position)
  }
  return bounds
}

export const stateBounds = (geo: CountyGeo, state: string): Bounds | null =>
  boundsOf(geo.features.filter((f) => f.properties.STUSPS === state))

export const countyBounds = (geo: CountyGeo, fips: string): Bounds | null =>
  boundsOf(geo.features.filter((f) => f.properties.GEOID === fips))

/** The states that have at least one county in the file, in the order of `states`. */
export function statesInGeo<T extends { code: string }>(geo: CountyGeo, states: readonly T[]): T[] {
  const present = new Set(geo.features.map((f) => f.properties.STUSPS))
  return states.filter((s) => present.has(s.code))
}
