import type { CountySummary } from './api'
import type { CountyProps } from './countyGeo'

/** The four layers of the shortage map. The first three are HRSA HPSA disciplines, the last HRSA MUA/P. */
export type Layer = 'PrimaryCare' | 'MentalHealth' | 'Dental' | 'MedicallyUnderserved'

export const LAYERS: readonly { value: Layer; label: string; short: string }[] = [
  { value: 'PrimaryCare', label: 'Primary care', short: 'primary care' },
  { value: 'MentalHealth', label: 'Mental health', short: 'mental health' },
  { value: 'Dental', label: 'Dental health', short: 'dental' },
  { value: 'MedicallyUnderserved', label: 'Medically underserved', short: 'medically underserved' },
]

export const DEFAULT_LAYER: Layer = 'PrimaryCare'

export type Bucket = 1 | 2 | 3 | 4 | 5

export const BUCKETS: readonly Bucket[] = [1, 2, 3, 4, 5]

/** The colour token (a CSS variable name) of each bucket; 0 is "no designation". */
export const bucketToken = (bucket: Bucket | 0): string =>
  bucket === 0 ? '--color-shortage-none' : `--color-shortage-${bucket}`

export const isHpsa = (layer: Layer): boolean => layer !== 'MedicallyUnderserved'

/**
 * HPSA: the highest score in the county, 1-5, 6-10, 11-15, 16-20 and 21 or more (dental reaches 26). A designation that states no score
 * is shown in the lowest step, never hidden.
 * MUA/P: the lowest Index of Medical Underservice in the county, where lower means more underserved. The cuts follow the quartiles of
 * the HRSA file (10th, 25th, 50th and 75th percentile): 45 or less, up to 52, up to 57, up to 60, above 60.
 */
export function scoreBucket(layer: Layer, score: number | null | undefined): Bucket {
  if (score === null || score === undefined || Number.isNaN(score)) return 1
  if (isHpsa(layer)) {
    if (score >= 21) return 5
    if (score >= 16) return 4
    if (score >= 11) return 3
    if (score >= 6) return 2
    return 1
  }
  if (score <= 45) return 5
  if (score <= 52) return 4
  if (score <= 57) return 3
  if (score <= 60) return 2
  return 1
}

/** The legend text of each step, in the order of BUCKETS. */
export function bucketLabels(layer: Layer): string[] {
  return isHpsa(layer)
    ? ['Score 1-5 or not stated', 'Score 6-10', 'Score 11-15', 'Score 16-20', 'Score 21 or more']
    : [
        'Index above 60 or not stated',
        'Index 58-60',
        'Index 53-57',
        'Index 46-52',
        'Index 45 or less',
      ]
}

/** What the score means, for the legend and the table header. */
export const scoreMeaning = (layer: Layer): string =>
  isHpsa(layer)
    ? 'HPSA score: the highest in the county. A higher score means a greater shortage.'
    : 'Index of Medical Underservice: the lowest in the county. A lower index means more underserved.'

export interface CountyEntry {
  count: number
  score: number | null
  bucket: Bucket
}

/** One layer of the county summary, keyed by FIPS. A county without a designation in the layer is absent. */
export function countyIndex(
  items: readonly CountySummary[],
  layer: Layer,
): Map<string, CountyEntry> {
  const index = new Map<string, CountyEntry>()
  for (const item of items) {
    if (item.layer !== layer || !item.countyFips) continue
    const score = item.score ?? null
    index.set(item.countyFips, {
      count: item.designationCount ?? 0,
      score,
      bucket: scoreBucket(layer, score),
    })
  }
  return index
}

/** County FIPS lists per bucket: what the map's colour expression is built from. */
export function fipsByBucket(index: ReadonlyMap<string, CountyEntry>): Record<Bucket, string[]> {
  const out: Record<Bucket, string[]> = { 1: [], 2: [], 3: [], 4: [], 5: [] }
  for (const [fips, entry] of index) out[entry.bucket].push(fips)
  for (const b of BUCKETS) out[b].sort()
  return out
}

export type CountyFeatureProps = CountyProps

export interface TableRow {
  fips: string
  name: string
  state: string
  count: number
  score: number | null
  bucket: Bucket
}

const TERRITORY_BY_PREFIX: Record<string, string> = {
  '60': 'AS',
  '66': 'GU',
  '69': 'MP',
  '72': 'PR',
  '78': 'VI',
}

/**
 * The table view: every county that has a designation in the layer, so it matches the map and the API. Counties the boundary file does not
 * draw (Guam, the Virgin Islands and the other territories but Puerto Rico) are listed too, named by their FIPS code. Worst first, then by
 * state and name.
 */
export function tableRows(
  counties: readonly CountyFeatureProps[],
  index: ReadonlyMap<string, CountyEntry>,
  layer: Layer,
): TableRow[] {
  const rows: TableRow[] = []
  const drawn = new Set<string>()
  for (const c of counties) {
    const entry = index.get(c.GEOID)
    if (!entry) continue
    drawn.add(c.GEOID)
    rows.push({
      fips: c.GEOID,
      name: c.NAME,
      state: c.STUSPS,
      count: entry.count,
      score: entry.score,
      bucket: entry.bucket,
    })
  }
  for (const [fips, entry] of index) {
    if (drawn.has(fips)) continue
    rows.push({
      fips,
      name: `County ${fips.slice(2)}`,
      state: TERRITORY_BY_PREFIX[fips.slice(0, 2)] ?? '',
      count: entry.count,
      score: entry.score,
      bucket: entry.bucket,
    })
  }
  // Higher HPSA scores are worse; lower IMU scores are worse. Unscored counties go last.
  const rank = (r: TableRow) => (r.score === null ? Infinity : isHpsa(layer) ? -r.score : r.score)
  return rows.sort(
    (a, b) =>
      rank(a) - rank(b) ||
      a.state.localeCompare(b.state) ||
      a.name.localeCompare(b.name) ||
      a.fips.localeCompare(b.fips),
  )
}

/** "Fulton, GA": the name the GeoJSON gives plus the state code. The Census name has no "County", "Parish" or "Borough" suffix and none is guessed; the county panel uses the API's own county name when it has one. */
export const countyLabel = (name: string, state: string): string => `${name}, ${state}`

export interface MapUrlState {
  layer: Layer
  /** Selected county, or null. */
  fips: string | null
  lng: number | null
  lat: number | null
  zoom: number | null
}

export const EMPTY_MAP_STATE: MapUrlState = {
  layer: DEFAULT_LAYER,
  fips: null,
  lng: null,
  lat: null,
  zoom: null,
}

const finite = (raw: string | null, min: number, max: number): number | null => {
  if (raw === null || raw.trim() === '') return null
  const n = Number(raw)
  return Number.isFinite(n) && n >= min && n <= max ? n : null
}

/**
 * The map's shareable state. Layer is `discipline`; the selected county is the route (`/shortage-areas/:fips`) but is accepted as a
 * `fips` parameter too. A view needs all three of lng, lat and zoom, otherwise none is used.
 */
export function parseMapParams(params: URLSearchParams, routeFips?: string | null): MapUrlState {
  const layer = LAYERS.find((l) => l.value === params.get('discipline'))?.value ?? DEFAULT_LAYER
  const candidate = routeFips ?? params.get('fips')
  const fips = candidate && /^\d{5}$/.test(candidate) ? candidate : null
  const lng = finite(params.get('lng'), -180, 180)
  const lat = finite(params.get('lat'), -90, 90)
  const zoom = finite(params.get('zoom'), 0, 22)
  const view = lng !== null && lat !== null && zoom !== null
  return { layer, fips, lng: view ? lng : null, lat: view ? lat : null, zoom: view ? zoom : null }
}

/** Defaults are left out, so the plain page has a clean URL. The county is not written: it belongs to the path. */
export function serializeMapParams(state: MapUrlState): URLSearchParams {
  const out = new URLSearchParams()
  if (state.layer !== DEFAULT_LAYER) out.set('discipline', state.layer)
  if (state.lng !== null && state.lat !== null && state.zoom !== null) {
    out.set('lng', state.lng.toFixed(2))
    out.set('lat', state.lat.toFixed(2))
    out.set('zoom', state.zoom.toFixed(1))
  }
  return out
}

/** The path of the page for a county (or the national view). */
export const shortagePath = (fips: string | null, search: URLSearchParams): string => {
  const q = search.toString()
  return `${fips ? `/shortage-areas/${fips}` : '/shortage-areas'}${q ? `?${q}` : ''}`
}
