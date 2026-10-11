import type { FeeScheduleCode, FeeScheduleCountyAmount, FeeScheduleLocalityRate } from './api'
import { BUCKETS } from './shortageMap'
import type { Bucket, CountyEntry } from './shortageMap'

/** The two Medicare fee schedule amounts of a code: where the service is done decides which one Medicare allows. */
export type Setting = 'NonFacility' | 'Facility'

export const SETTINGS: readonly { value: Setting; label: string; short: string }[] = [
  { value: 'NonFacility', label: 'Office (non-facility)', short: 'in an office or other non-facility setting' },
  { value: 'Facility', label: 'Hospital or other facility', short: 'in a hospital or other facility' },
]

export const DEFAULT_SETTING: Setting = 'NonFacility'

export const parseSetting = (value: string | null): Setting =>
  value === 'Facility' ? 'Facility' : DEFAULT_SETTING

/** The color token of a step: 5 is the highest allowed amount. Step 0, no amount, shares the shortage map's no-data fill. */
export const priceToken = (bucket: Bucket | 0): string =>
  bucket === 0 ? '--color-shortage-none' : `--color-price-${bucket}`

interface Amounts {
  nonFacilityAmount?: number | null
  facilityAmount?: number | null
}

/** The amount for a setting, or null when Medicare does not pay the code in it (never zero). */
export function amountFor(row: Amounts, setting: Setting): number | null {
  const v = setting === 'Facility' ? row.facilityAmount : row.nonFacilityAmount
  return v === null || v === undefined ? null : v
}

const money = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' })

export const formatDollars = (n: number | null | undefined): string =>
  n === null || n === undefined ? 'Not paid' : money.format(n)

/** The step of an amount, given the four cut points (the 20th to 80th percentile of the county amounts): the highest amounts are step 5. */
export function priceBucket(amount: number, cuts: readonly number[]): Bucket {
  if (cuts.length !== 4) return 1
  if (amount <= cuts[0]) return 1
  if (amount <= cuts[1]) return 2
  if (amount <= cuts[2]) return 3
  if (amount <= cuts[3]) return 4
  return 5
}

export interface PriceIndex {
  index: Map<string, CountyEntry>
  /** The four quintile cut points, or empty when fewer than five counties have an amount. */
  cuts: number[]
}

/**
 * The price map: a county takes the amount of its locality for the chosen setting. A county the schedule has no amount for (or no locality
 * for) is left out and keeps the "no data" color. Steps are quintiles of the counties, so every step is populated whatever the code; the cut
 * points are in the legend, and several counties in one locality share one step.
 */
export function priceIndex(items: readonly FeeScheduleCountyAmount[], setting: Setting): PriceIndex {
  const rated = items
    .map((x) => ({ fips: x.countyFips ?? '', amount: amountFor(x, setting) }))
    .filter((x): x is { fips: string; amount: number } => !!x.fips && x.amount !== null)
  const index = new Map<string, CountyEntry>()
  if (rated.length < 5) {
    for (const x of rated) index.set(x.fips, { count: 0, score: x.amount, bucket: 1 })
    return { index, cuts: [] }
  }
  const sorted = rated.map((x) => x.amount).sort((a, b) => a - b)
  const cuts = [0.2, 0.4, 0.6, 0.8].map((q) => sorted[Math.max(0, Math.ceil(q * sorted.length) - 1)])
  for (const x of rated)
    index.set(x.fips, { count: 0, score: x.amount, bucket: priceBucket(x.amount, cuts) })
  return { index, cuts }
}

/** Legend text for the five steps, step 1 first. A step two cut points share is told as the one amount. */
export function priceLabels(cuts: readonly number[]): string[] {
  if (cuts.length !== 4) return ['Not computed', '', '', '', '']
  const [a, b, c, d] = cuts.map((x) => formatDollars(x))
  const range = (lo: string, hi: string) => (lo === hi ? lo : `${lo} to ${hi}`)
  return [`${a} or less`, range(a, b), range(b, c), range(c, d), `More than ${d}`]
}

export const priceBuckets = BUCKETS

/** Percent change from the previous year to this one, or null when either is missing or the earlier one is not a positive amount. */
export function changePercent(current: number | null, previous: number | null): number | null {
  if (current === null || previous === null || previous <= 0) return null
  return ((current - previous) / previous) * 100
}

export function formatChange(pct: number | null): string {
  if (pct === null) return ''
  const rounded = Math.round(pct * 10) / 10
  if (rounded === 0) return 'No change'
  return `${rounded > 0 ? '+' : '−'}${Math.abs(rounded).toFixed(1)}%`
}

export interface LocalityRow {
  key: string
  name: string
  state: string
  counties: number
  amount: number | null
  previous: number | null
  change: number | null
}

export const localityKey = (carrier: string, code: string): string => `${carrier}-${code}`

export function localityRows(code: FeeScheduleCode | undefined, setting: Setting): LocalityRow[] {
  return (code?.localities ?? []).map((l: FeeScheduleLocalityRate) => {
    const amount = amountFor(l, setting)
    const previous = setting === 'Facility' ? (l.previousFacilityAmount ?? null) : (l.previousNonFacilityAmount ?? null)
    return {
      key: localityKey(l.carrierNumber ?? '', l.localityCode ?? ''),
      name: l.name ?? '',
      state: l.state ?? '',
      counties: l.countyCount ?? 0,
      amount,
      previous,
      change: changePercent(amount, previous),
    }
  })
}

export interface PriceSummary {
  priced: number
  low: number | null
  median: number | null
  high: number | null
}

/** The low, median and high across the localities that are paid in the setting. The median of an even count is the mean of the middle two. */
export function summarize(rows: readonly LocalityRow[]): PriceSummary {
  const amounts = rows.map((r) => r.amount).filter((x): x is number => x !== null).sort((a, b) => a - b)
  if (amounts.length === 0) return { priced: 0, low: null, median: null, high: null }
  const mid = Math.floor(amounts.length / 2)
  const median = amounts.length % 2 ? amounts[mid] : (amounts[mid - 1] + amounts[mid]) / 2
  return { priced: amounts.length, low: amounts[0], median, high: amounts[amounts.length - 1] }
}

/** A typed code: five letters or digits, upper case; anything else is not a code yet. */
export function parseCode(text: string): string | null {
  const t = text.trim().toUpperCase()
  return /^[A-Z0-9]{5}$/.test(t) ? t : null
}

export const pricePath = (code: string): string => `/price/${encodeURIComponent(code.toUpperCase())}`
