import type { AreaCountySupply, CountySummary } from './api'
import type { CountyProps } from './countyGeo'
import { DEFAULT_METRIC, MARKET_METRICS, metricToken } from './marketMetric'
import type { MetricName } from './marketMetric'

/** The four HRSA layers of the shortage map. The first three are HPSA disciplines, the last HRSA MUA/P. */
export type HrsaLayer = 'PrimaryCare' | 'MentalHealth' | 'Dental' | 'MedicallyUnderserved'

/**
 * The sixth layer, 'Market' (executive release, V3), is the opportunity map: one metric of the market brief (supply gap, clinicians per
 * 100,000, retirement exposure, new registrations, licensed in 3+ states) for a specialty or a field, county by county.
 * The fifth layer is not a designation: providers per 100,000 people from the NPI registry and the Census. It is never combined with an HPSA score. */
export type Layer = HrsaLayer | 'Supply' | 'Market'

export const SUPPLY_LAYER: Layer = 'Supply'

/** The HRSA layers: what a county's designations are grouped by. */
export const LAYERS: readonly { value: HrsaLayer; label: string; short: string }[] = [
  { value: 'PrimaryCare', label: 'Primary care', short: 'primary care' },
  { value: 'MentalHealth', label: 'Mental health', short: 'mental health' },
  { value: 'Dental', label: 'Dental health', short: 'dental' },
  { value: 'MedicallyUnderserved', label: 'Medically underserved', short: 'medically underserved' },
]

/** Every layer the map can show, in the order of the layer picker. */
export const MAP_LAYERS: readonly { value: Layer; label: string; short: string }[] = [
  ...LAYERS,
  { value: 'Supply', label: 'Providers per 100,000 people', short: 'provider supply' },
  { value: 'Market', label: 'Opportunity metrics', short: 'opportunity metric' },
]

export const DEFAULT_LAYER: Layer = 'PrimaryCare'

export const DEFAULT_SUPPLY_GROUP = 'Primary care'

export type Bucket = 1 | 2 | 3 | 4 | 5

export const BUCKETS: readonly Bucket[] = [1, 2, 3, 4, 5]

/** The color token (a CSS variable name) of each bucket; 0 is "no designation". The supply layer has its own, purple, ramp. */
export const bucketToken = (bucket: Bucket | 0, layer?: Layer, metric?: string): string =>
  bucket === 0
    ? '--color-shortage-none'
    : layer === 'Market'
      ? metricToken(bucket, metric ?? DEFAULT_METRIC)
      : layer === 'Supply'
        ? `--color-supply-${bucket}`
        : `--color-shortage-${bucket}`

export const isHpsa = (layer: Layer): boolean =>
  layer !== 'MedicallyUnderserved' && layer !== 'Supply' && layer !== 'Market'

/**
 * HPSA: the highest score in the county, 1-5, 6-10, 11-15, 16-20 and 21 or more (dental reaches 26). A designation that states no score
 * is shown in the lowest step, never hidden.
 * MUA/P: the lowest Index of Medical Underservice in the county, where lower means more underserved. The cuts follow the quartiles of
 * the HRSA file (10th, 25th, 50th and 75th percentile): 45 or less, up to 52, up to 57, up to 60, above 60.
 */
export function scoreBucket(layer: HrsaLayer, score: number | null | undefined): Bucket {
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
export function bucketLabels(layer: Layer, cuts: readonly number[] = []): string[] {
  if (layer === 'Supply') return supplyLabels(cuts)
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
  layer === 'Supply'
    ? 'Providers per 100,000 people: active individual providers in the field, counted from the practice ZIP code in the NPI registry, divided by the county population. Not a shortage designation. A darker county has fewer providers for its population.'
    : layer === 'Market'
    ? 'An opportunity metric describes an area, never a clinician. It is not a shortage designation and is not combined with the HRSA scores.'
    : isHpsa(layer)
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
    if (layer === 'Supply' || layer === 'Market' || item.layer !== layer || !item.countyFips) continue
    const score = item.score ?? null
    index.set(item.countyFips, {
      count: item.designationCount ?? 0,
      score,
      bucket: scoreBucket(layer, score),
    })
  }
  return index
}

/** The step of a rate, given the four cut points (the 20th, 40th, 60th and 80th percentile of the rates): the fewest providers is step 5. */
export function supplyBucket(per100k: number, cuts: readonly number[]): Bucket {
  if (cuts.length !== 4) return 1
  if (per100k <= cuts[0]) return 5
  if (per100k <= cuts[1]) return 4
  if (per100k <= cuts[2]) return 3
  if (per100k <= cuts[3]) return 2
  return 1
}

const formatRate = (n: number): string => (n < 10 ? n.toFixed(1) : Math.round(n).toString())

function supplyLabels(cuts: readonly number[]): string[] {
  if (cuts.length !== 4) return ['Not computed', '', '', '', ''].slice(0, 5)
  const [a, b, c, d] = cuts.map(formatRate)
  return [`More than ${d} per 100,000`, `${c} to ${d}`, `${b} to ${c}`, `${a} to ${b}`, `${a} or fewer per 100,000`]
}

export interface SupplyIndex {
  index: Map<string, CountyEntry>
  /** The four quintile cut points, or empty when fewer than five counties have a rate. */
  cuts: number[]
}

/**
 * The supply layer: only a county with a rate (a population and a count) is colored, so a county Census has no population for stays the
 * "no data" color. Steps are quintiles of the counties that have a rate, which keeps every step populated whatever the field; the
 * cut points are shown in the legend, so the steps are never a mystery. A rate is a tie at the cut points, never rounded before comparing.
 */
export function supplyIndex(items: readonly AreaCountySupply[]): SupplyIndex {
  const rated = items.filter(
    (x): x is AreaCountySupply & { countyFips: string; per100k: number } =>
      !!x.countyFips && x.per100k !== null && x.per100k !== undefined,
  )
  const index = new Map<string, CountyEntry>()
  if (rated.length < 5) {
    for (const x of rated)
      index.set(x.countyFips, { count: x.providerCount ?? 0, score: x.per100k, bucket: 1 })
    return { index, cuts: [] }
  }
  const sorted = rated.map((x) => x.per100k).sort((a, b) => a - b)
  const cuts = [0.2, 0.4, 0.6, 0.8].map((q) => sorted[Math.max(0, Math.ceil(q * sorted.length) - 1)])
  for (const x of rated)
    index.set(x.countyFips, {
      count: x.providerCount ?? 0,
      score: x.per100k,
      bucket: supplyBucket(x.per100k, cuts),
    })
  return { index, cuts }
}

/** County FIPS lists per bucket: what the map's color expression is built from. */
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
  /** Market layer only: list the highest value first instead of the lowest. */
  highestFirst = false,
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
  // Higher HPSA scores are worse; lower IMU scores and lower supply are worse. Unscored counties go last.
  const rank = (r: TableRow) =>
    r.score === null ? Infinity : isHpsa(layer) || highestFirst ? -r.score : r.score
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
  /** The field of the supply and market layers, a taxonomy group name. */
  supplyGroup: string
  /** The market layer's metric. */
  metric: MetricName
  /** The market layer's specialty (a landing slug); empty means the field above. */
  slug: string
  /** Selected county, or null. */
  fips: string | null
  lng: number | null
  lat: number | null
  zoom: number | null
}

export const EMPTY_MAP_STATE: MapUrlState = {
  layer: DEFAULT_LAYER,
  supplyGroup: DEFAULT_SUPPLY_GROUP,
  metric: DEFAULT_METRIC,
  slug: '',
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
  const layer = MAP_LAYERS.find((l) => l.value === params.get('discipline'))?.value ?? DEFAULT_LAYER
  const group = (params.get('supplyGroup') ?? params.get('group'))?.trim()
  const supplyGroup = group && group.length <= 80 ? group : DEFAULT_SUPPLY_GROUP
  const metric = MARKET_METRICS.find((m) => m.value === params.get('metric'))?.value ?? DEFAULT_METRIC
  const rawSlug = params.get('slug')?.trim() ?? ''
  const slug = /^[a-z0-9-]{1,80}$/.test(rawSlug) ? rawSlug : ''
  const candidate = routeFips ?? params.get('fips')
  const fips = candidate && /^\d{5}$/.test(candidate) ? candidate : null
  const lng = finite(params.get('lng'), -180, 180)
  const lat = finite(params.get('lat'), -90, 90)
  const zoom = finite(params.get('zoom'), 0, 22)
  const view = lng !== null && lat !== null && zoom !== null
  return { layer, supplyGroup, metric, slug, fips, lng: view ? lng : null, lat: view ? lat : null, zoom: view ? zoom : null }
}

/** Defaults are left out, so the plain page has a clean URL. The county is not written: it belongs to the path. */
export function serializeMapParams(state: MapUrlState): URLSearchParams {
  const out = new URLSearchParams()
  if (state.layer !== DEFAULT_LAYER) out.set('discipline', state.layer)
  if ((state.layer === 'Supply' || (state.layer === 'Market' && !state.slug)) && state.supplyGroup !== DEFAULT_SUPPLY_GROUP)
    out.set('supplyGroup', state.supplyGroup)
  if (state.layer === 'Market') {
    if (state.metric !== DEFAULT_METRIC) out.set('metric', state.metric)
    if (state.slug) out.set('slug', state.slug)
  }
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
