import type { Bucket, CountyEntry } from './shortageMap'
import type { MarketMetric, MarketMetricResult } from './api'

/** The county metrics of the opportunity map (executive release, V3). The names are the API's. */
export type MetricName = Exclude<MarketMetric, 'Unknown'>

export interface MetricInfo {
  value: MetricName
  label: string
  /** Sentence fragment: "retirement exposure". */
  short: string
  /** What a darker county means, for the legend. */
  meaning: string
  /** The table lists the lowest value first (supply and gap: fewest is the opportunity); the others list the highest first. */
  ascending: boolean
  /** The ramp is diverging around the national figure (supply gap) rather than sequential. */
  diverging: boolean
}

export const MARKET_METRICS: readonly MetricInfo[] = [
  {
    value: 'SupplyGap',
    label: 'Supply gap',
    short: 'supply gap',
    meaning:
      'The county rate of clinicians per 100,000 people as a percent of the national rate. Orange is below the national rate, purple above.',
    ascending: true,
    diverging: true,
  },
  {
    value: 'SupplyPer100k',
    label: 'Clinicians per 100,000',
    short: 'clinicians per 100,000 people',
    meaning: 'Active clinicians per 100,000 residents. A darker county has more.',
    ascending: true,
    diverging: false,
  },
  {
    value: 'RetirementExposure',
    label: 'Retirement exposure',
    short: 'retirement exposure',
    meaning:
      'The share of clinicians with a known graduation year who graduated 30 or more years ago. Only Medicare billers have one. A darker county has a larger share.',
    ascending: false,
    diverging: false,
  },
  {
    value: 'NewNpiPer100k',
    label: 'New registrations per 100,000',
    short: 'new registrations per 100,000 people',
    meaning:
      'New NPI registrations in the last 12 months per 100,000 residents. A darker county has more.',
    ascending: false,
    diverging: false,
  },
  {
    value: 'LocumReadyShare',
    label: 'Licensed in 3+ states',
    short: 'share licensed in three or more states',
    meaning:
      'The share of clinicians licensed in three or more states. A darker county has a larger share.',
    ascending: false,
    diverging: false,
  },
]

export const DEFAULT_METRIC: MetricName = 'SupplyGap'

export const metricInfo = (metric: string): MetricInfo =>
  MARKET_METRICS.find((m) => m.value === metric) ?? MARKET_METRICS[0]

/** The supply gap steps, in percent of the national rate: up to 50, 50-80, 80-120, 120-200 and over 200. Fixed so that "near the national rate" is always the middle step. */
export const GAP_CUTS: readonly number[] = [50, 80, 120, 200]

/** The color token (a CSS variable name) of a step: the diverging ramp for the supply gap, a sequential one for the rest. */
export const metricToken = (bucket: Bucket | 0, metric: string): string =>
  bucket === 0
    ? '--color-shortage-none'
    : metricInfo(metric).diverging
      ? `--color-gap-${bucket}`
      : `--color-metric-${bucket}`

/** The step of a value, given four ascending cut points; a value on a cut belongs to the lower step. */
export function metricBucket(value: number, cuts: readonly number[]): Bucket {
  if (cuts.length !== 4) return 1
  if (value <= cuts[0]) return 1
  if (value <= cuts[1]) return 2
  if (value <= cuts[2]) return 3
  if (value <= cuts[3]) return 4
  return 5
}

export interface MetricIndex {
  index: Map<string, CountyEntry>
  /** The four cut points, or empty when too few counties have a value for quintiles. */
  cuts: number[]
}

/**
 * Colors the counties that have a value; the others stay "no data" (too few people or clinicians to say anything: the API leaves the
 * value out). The supply gap uses the fixed GAP_CUTS; the other metrics use quintiles of the counties that have a value, so every step
 * is populated whatever the field, and the cut points are printed in the legend.
 */
export function metricIndex(result: MarketMetricResult | undefined, metric: string): MetricIndex {
  const index = new Map<string, CountyEntry>()
  const rated = (result?.counties ?? []).filter(
    (c): c is typeof c & { value: number } => c.value !== null && c.value !== undefined,
  )
  let cuts: number[] = []
  if (metricInfo(metric).diverging) cuts = [...GAP_CUTS]
  else if (rated.length >= 5) {
    const sorted = rated.map((c) => c.value).sort((a, b) => a - b)
    cuts = [0.2, 0.4, 0.6, 0.8].map((q) => sorted[Math.max(0, Math.ceil(q * sorted.length) - 1)])
  }
  for (const c of rated)
    index.set(c.countyFips, {
      count: c.providerCount,
      score: c.value,
      bucket: cuts.length === 4 ? metricBucket(c.value, cuts) : 1,
    })
  return { index, cuts }
}

/** "12.4%" for shares, "86% of national" for the gap, one decimal for rates. */
export function formatMetric(metric: string, value: number | null | undefined): string {
  if (value === null || value === undefined) return 'Not shown'
  switch (metric) {
    case 'SupplyGap':
      return `${Math.round(value)}% of national`
    case 'RetirementExposure':
    case 'LocumReadyShare':
      return `${(value * 100).toFixed(1)}%`
    default:
      return value.toFixed(1)
  }
}

const compact = (metric: string, v: number): string =>
  metric === 'RetirementExposure' || metric === 'LocumReadyShare'
    ? `${Math.round(v * 100)}%`
    : metric === 'SupplyGap'
      ? `${Math.round(v)}%`
      : v < 10
        ? v.toFixed(1)
        : Math.round(v).toString()

/** The legend text of each step, in step order. */
export function metricLabels(metric: string, cuts: readonly number[]): string[] {
  if (cuts.length !== 4) return ['Too few counties to grade', '', '', '', '']
  const [a, b, c, d] = cuts.map((v) => compact(metric, v))
  if (metricInfo(metric).diverging)
    return [
      `${a} or less of national`,
      `${a} to ${b}`,
      `${b} to ${c}: near national`,
      `${c} to ${d}`,
      `More than ${d} of national`,
    ]
  return [`${a} or less`, `${a} to ${b}`, `${b} to ${c}`, `${c} to ${d}`, `More than ${d}`]
}
