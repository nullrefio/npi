import { EMPTY_SEARCH, MOVED_MINIMUM_HISTORY_DAYS } from './searchParams'
import type { SearchState } from './searchParams'

/**
 * Named sets of search filters (executive release V6), shown as chips above the filters while the recruiter signal switch is on.
 * A preset names the filter it sets and never describes a person. It only sets its own keys, so the specialty and location the
 * user already chose are kept; applying it again takes it off.
 */
export interface SearchPreset {
  id: string
  name: string
  /** The filter keys this preset sets, so the chip can tell whether it is applied. */
  apply: (now: Date) => Partial<SearchState>
}

/** `yyyy-MM-dd` of the date a number of days before `now`, in UTC as NPPES dates are. */
export function isoDaysBefore(now: Date, days: number): string {
  const d = new Date(Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate() - days))
  return d.toISOString().slice(0, 10)
}

export const SEARCH_PRESETS: readonly SearchPreset[] = [
  { id: 'licensed-3-states', name: 'Licensed in 3 or more states', apply: () => ({ minLicenseStateCount: '3' }) },
  { id: 'out-of-state-license-180', name: 'License issued in another state, last 180 days', apply: () => ({ outOfStateLicenseWithinDays: '180' }) },
  { id: 'bills-through-2', name: 'Bills Medicare through 2 or more organizations', apply: () => ({ minBillingOrganizationCount: '2' }) },
  {
    id: 'small-group-graduated-30',
    name: 'Group of 2 or fewer, graduated 30 or more years ago',
    apply: (now) => ({ maxGroupSize: '2', graduationYearTo: String(now.getUTCFullYear() - 30) }),
  },
  { id: 'graduated-5', name: 'Graduated in the last 5 years', apply: (now) => ({ graduationYearFrom: String(now.getUTCFullYear() - 5) }) },
  { id: 'medicare-volume-90', name: 'Medicare volume at or above the 90th percentile', apply: () => ({ minMedicareVolumePercentile: '90' }) },
  { id: 'npi-90', name: 'NPI registered in the last 90 days', apply: (now) => ({ enumerationDateFrom: isoDaysBefore(now, 90) }) },
]

/** The keys a preset sets that differ from "not set". */
function keysOf(preset: SearchPreset, now: Date): (keyof SearchState)[] {
  return Object.keys(preset.apply(now)) as (keyof SearchState)[]
}

/** True when every value the preset sets is the one in the state. */
export function isPresetApplied(state: SearchState, preset: SearchPreset, now: Date): boolean {
  const values = preset.apply(now)
  return keysOf(preset, now).every((k) => state[k] === values[k])
}

/** The state with the preset on (its keys set), or off (its keys back to empty) when it already is; everything else is kept. */
export function togglePreset(state: SearchState, preset: SearchPreset, now: Date): Partial<SearchState> {
  if (isPresetApplied(state, preset, now)) {
    const cleared: Record<string, unknown> = {}
    for (const k of keysOf(preset, now)) cleared[k] = EMPTY_SEARCH[k]
    return cleared as Partial<SearchState>
  }
  return preset.apply(now)
}

/** The "recently moved" chip is offered only once the change feed reaches back far enough to mean something. */
export function hasMovedHistory(changeHistoryStart: string | null | undefined, now: Date): boolean {
  if (!changeHistoryStart) return false
  return changeHistoryStart <= isoDaysBefore(now, MOVED_MINIMUM_HISTORY_DAYS)
}
