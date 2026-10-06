// Builds Website/public/geo/us-counties.geojson, us-states.geojson and us-counties.meta.json (plan M1).
//
//   node build.mjs --counties <cb_2024_us_county_20m.zip> --legacy-connecticut <cb_2020_us_county_20m.zip> [--out <dir>] [--simplify 25]
//
// Why two inputs: the 2022+ Census vintages replaced Connecticut's eight counties with nine planning regions, while HRSA and the
// ZCTA-to-county file the provider link uses still say 09001...09015. Connecticut therefore comes from the 2020 vintage, the rest from 2024
// (see docs/profile-census-county-boundaries.md). The source files stay in D:\npi\sources\CensusCountyBoundaries\ under their original
// names; their SHA-256 goes into the meta file, which is committed next to the output.
import { createHash } from 'node:crypto'
import { gzipSync } from 'node:zlib'
import { mkdirSync, readFileSync, statSync, writeFileSync } from 'node:fs'
import { basename, dirname, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'
import mapshaper from 'mapshaper'
import { CONNECTICUT, keepProperties, mapLongitudes, shiftAlaskaLongitude, validateCounties } from './lib.mjs'

function option(name, fallback) {
  const i = process.argv.indexOf(`--${name}`)
  return i > 0 ? process.argv[i + 1] : fallback
}

const counties = option('counties')
const legacy = option('legacy-connecticut')
const here = dirname(fileURLToPath(import.meta.url))
const out = resolve(option('out', resolve(here, '../../src/Nullref.NpiData.Website/public/geo')))
const simplify = option('simplify', '25')
if (!counties || !legacy) {
  console.error('Usage: node build.mjs --counties <county zip> --legacy-connecticut <2020 county zip> [--out <dir>] [--simplify 25]')
  process.exit(2)
}

const sha256 = (file) => createHash('sha256').update(readFileSync(file)).digest('hex')

async function run(commands, input) {
  return mapshaper.applyCommands(commands, input)
}

// Filters on STATEFP are applied before the fields are dropped, so name them in the filter and keep them for it.
async function load(zipPath, expression) {
  const zip = readFileSync(zipPath)
  const result = await run(`-i input.zip -filter "${expression}" -o out.json format=geojson`, { 'input.zip': zip })
  const collection = JSON.parse(result['out.json'])
  for (const feature of collection.features) feature.properties = keepProperties(feature.properties)
  return collection
}

const main = await load(counties, `STATEFP != '${CONNECTICUT}'`)
const connecticut = await load(legacy, `STATEFP == '${CONNECTICUT}'`)
const merged = { type: 'FeatureCollection', features: [...main.features, ...connecticut.features] }

for (const feature of merged.features) {
  if (feature.properties.STUSPS === 'AK') mapLongitudes(feature.geometry, shiftAlaskaLongitude)
}
validateCounties(merged)
merged.features.sort((a, b) => a.properties.GEOID.localeCompare(b.properties.GEOID))

// Simplify (Visvalingam, keep the shared borders topologically consistent), round coordinates to 3 decimals (about 100 m).
const simplified = await run(
  `-i counties.json -simplify visvalingam ${simplify}% keep-shapes -o precision=0.001 format=geojson counties-out.json`,
  { 'counties.json': JSON.stringify(merged) },
)
const countiesGeo = simplified['counties-out.json']

// State outlines are the dissolved counties, so they always agree with them.
const states = await run(
  `-i counties.json -dissolve STUSPS -o precision=0.001 format=geojson states-out.json`,
  { 'counties.json': countiesGeo },
)
const statesGeo = states['states-out.json']

mkdirSync(out, { recursive: true })
writeFileSync(resolve(out, 'us-counties.geojson'), countiesGeo)
writeFileSync(resolve(out, 'us-states.geojson'), statesGeo)

const countyCollection = JSON.parse(countiesGeo)
const meta = {
  builtBy: 'tools/build-county-geojson',
  sources: [
    { role: 'all states, DC and Puerto Rico except Connecticut', file: basename(counties), vintage: 2024, sha256: sha256(counties) },
    { role: 'Connecticut (eight old counties, as HRSA still uses them)', file: basename(legacy), vintage: 2020, sha256: sha256(legacy) },
  ],
  simplifyPercent: Number(simplify),
  simplifyMethod: 'visvalingam, keep-shapes',
  coordinatePrecisionDegrees: 0.001,
  counties: countyCollection.features.length,
  states: JSON.parse(statesGeo).features.length,
  countiesGeojsonBytes: statSync(resolve(out, 'us-counties.geojson')).size,
  countiesGeojsonGzipBytes: gzipSync(Buffer.from(countiesGeo)).length,
  note: 'Alaska longitudes above 0 are shifted by -360. Territories other than Puerto Rico are not in the Census 20m file.',
}
writeFileSync(resolve(out, 'us-counties.meta.json'), `${JSON.stringify(meta, null, 2)}\n`)
console.log(JSON.stringify(meta, null, 2))
