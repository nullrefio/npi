import { test } from 'node:test'
import assert from 'node:assert/strict'
import { keepProperties, mapLongitudes, shiftAlaskaLongitude, validateCounties } from './lib.mjs'

test('shiftAlaskaLongitude moves only positive longitudes west', () => {
  assert.equal(shiftAlaskaLongitude(179.5), -180.5)
  assert.equal(shiftAlaskaLongitude(-150), -150)
})

test('mapLongitudes rewrites every ring of a multipolygon', () => {
  const g = { type: 'MultiPolygon', coordinates: [[[[179, 51], [-170, 52], [179, 51]]], [[[178, 50], [177, 50], [178, 50]]]] }
  mapLongitudes(g, shiftAlaskaLongitude)
  assert.deepEqual(g.coordinates[0][0], [[-181, 51], [-170, 52], [-181, 51]])
  assert.deepEqual(g.coordinates[1][0][0], [-182, 50])
})

test('keepProperties drops everything but GEOID, NAME and STUSPS', () => {
  assert.deepEqual(keepProperties({ GEOID: '13121', NAME: 'Fulton', STUSPS: 'GA', ALAND: 1, STATEFP: '13' }), { GEOID: '13121', NAME: 'Fulton', STUSPS: 'GA' })
})

const poly = { type: 'Polygon', coordinates: [[[0, 0], [1, 0], [1, 1], [0, 0]]] }
const county = (GEOID, STUSPS = 'GA') => ({ type: 'Feature', properties: { GEOID, NAME: 'X', STUSPS }, geometry: poly })

test('validateCounties accepts a clean collection and returns its keys', () => {
  const keys = validateCounties({ features: [county('13121'), county('09001', 'CT')] })
  assert.deepEqual([...keys].sort(), ['09001', '13121'])
})

test('validateCounties rejects a duplicate GEOID', () => {
  assert.throws(() => validateCounties({ features: [county('13121'), county('13121')] }), /appears twice/)
})

test('validateCounties rejects a short GEOID and a missing polygon', () => {
  assert.throws(() => validateCounties({ features: [county('1312')] }), /5 digit GEOID/)
  assert.throws(() => validateCounties({ features: [{ type: 'Feature', properties: { GEOID: '13121', NAME: 'X', STUSPS: 'GA' }, geometry: null }] }), /no polygon/)
})
