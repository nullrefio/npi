// Pure helpers for build.mjs, kept separate so they can be tested without mapshaper or the Census files.

/** The Census file's state FIPS for Connecticut, whose old counties HRSA still uses. */
export const CONNECTICUT = '09'

/** Alaska's Aleutians cross the antimeridian: longitudes above 0 are moved west so the state is contiguous. */
export function shiftAlaskaLongitude(lon) {
  return lon > 0 ? lon - 360 : lon
}

/** Rewrites every coordinate of a Polygon / MultiPolygon in place with `fn(lon)`; returns the geometry. */
export function mapLongitudes(geometry, fn) {
  const walk = (node) => {
    if (typeof node[0] === 'number') {
      node[0] = fn(node[0])
      return
    }
    for (const child of node) walk(child)
  }
  walk(geometry.coordinates)
  return geometry
}

/** Keeps only GEOID, NAME and STUSPS, in that order. */
export function keepProperties(properties) {
  return { GEOID: properties.GEOID, NAME: properties.NAME, STUSPS: properties.STUSPS }
}

/** The properties of the output must be exactly these, with a 5 digit GEOID; throws a sentence naming the first problem. */
export function validateCounties(collection) {
  const seen = new Set()
  for (const feature of collection.features) {
    const p = feature.properties
    if (!/^\d{5}$/.test(p.GEOID ?? '')) throw new Error(`Feature has no 5 digit GEOID: ${JSON.stringify(p)}`)
    if (seen.has(p.GEOID)) throw new Error(`GEOID ${p.GEOID} appears twice.`)
    seen.add(p.GEOID)
    if (!p.NAME || !/^[A-Z]{2}$/.test(p.STUSPS ?? '')) throw new Error(`County ${p.GEOID} has no name or state.`)
    if (!feature.geometry || !['Polygon', 'MultiPolygon'].includes(feature.geometry.type)) throw new Error(`County ${p.GEOID} has no polygon.`)
  }
  return seen
}
