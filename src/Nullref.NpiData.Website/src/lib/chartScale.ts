/** Scale and format helpers shared by the chart kit (src/components/charts). Pure functions, no DOM. */

/** Categorical slots, in the fixed order the design tokens define. A seventh category folds into "Other". */
export const CHART_SLOTS = [1, 2, 3, 4, 5, 6] as const
export const MAX_CATEGORIES = CHART_SLOTS.length

/** 1 to 6 for a series index (0-based); anything past the sixth slot is 0, which callers draw as the neutral "other" fill. */
export function slotOf(index: number): number {
  return index >= 0 && index < MAX_CATEGORIES ? index + 1 : 0
}

/** The CSS class suffix for a fill or stroke: `1`..`6`, or `other`. */
export function slotClass(index: number): string {
  const slot = slotOf(index)
  return slot === 0 ? 'other' : String(slot)
}

/** Rounds a maximum up to a "nice" number (1, 2, 2.5, 5 times a power of ten) and returns evenly spaced ticks from zero. */
export function niceTicks(max: number, target = 4): number[] {
  if (!Number.isFinite(max) || max <= 0) return [0, 1]
  const rough = max / Math.max(1, target)
  const pow = Math.pow(10, Math.floor(Math.log10(rough)))
  const frac = rough / pow
  const step = (frac <= 1 ? 1 : frac <= 2 ? 2 : frac <= 2.5 ? 2.5 : frac <= 5 ? 5 : 10) * pow
  const ticks: number[] = []
  for (let v = 0; v < max + step * 0.999; v += step) ticks.push(Number((Math.round(v / step) * step).toPrecision(12)))
  if (ticks[ticks.length - 1] < max) ticks.push(ticks[ticks.length - 1] + step)
  return ticks
}

/** 1,234 -> "1.2K", 3,400,000 -> "3.4M"; whole numbers under a thousand stay whole. */
export function formatCompact(value: number): string {
  if (!Number.isFinite(value)) return ''
  const abs = Math.abs(value)
  const trim = (n: number) => (Number.isInteger(n) || Math.abs(n) >= 100 ? String(Math.round(n)) : n.toFixed(1).replace(/\.0$/, ''))
  if (abs >= 1e9) return `${trim(value / 1e9)}B`
  if (abs >= 1e6) return `${trim(value / 1e6)}M`
  if (abs >= 1e4) return `${trim(value / 1e3)}K`
  return value.toLocaleString('en-US', { maximumFractionDigits: 1 })
}

export function formatFull(value: number): string {
  return Number.isFinite(value) ? value.toLocaleString('en-US', { maximumFractionDigits: 2 }) : ''
}

/** "12.3%", or "<1%" for a nonzero share under one percent. */
export function formatPercent(part: number, total: number): string {
  if (!(total > 0)) return '0%'
  const p = (part / total) * 100
  if (p > 0 && p < 1) return '<1%'
  return `${p >= 10 ? Math.round(p) : Math.round(p * 10) / 10}%`
}

export interface LabeledValue {
  label: string
  value: number
  href?: string
}

/** Keeps the largest `max` items and folds the rest into one "Other" row (omitted when nothing is left over or the rest sums to zero). */
export function foldOther<T extends LabeledValue>(items: readonly T[], max: number, otherLabel = 'Other'): LabeledValue[] {
  const sorted = [...items].sort((a, b) => b.value - a.value)
  if (sorted.length <= max) return sorted
  const head = sorted.slice(0, max)
  const rest = sorted.slice(max).reduce((sum, i) => sum + i.value, 0)
  return rest > 0 ? [...head, { label: otherLabel, value: rest }] : head
}

/** Positions for `count` evenly spaced bands inside `[0, width]` with a gap between them; each band is `{ x, w }`. */
export function bands(count: number, width: number, gap = 2): { x: number; w: number }[] {
  if (count <= 0) return []
  const w = Math.max(1, (width - gap * (count - 1)) / count)
  return Array.from({ length: count }, (_, i) => ({ x: i * (w + gap), w }))
}

/** Every n-th label so long axes (months) stay legible: the smallest step that leaves at most `maxLabels`. */
export function labelStep(count: number, maxLabels: number): number {
  return count <= maxLabels ? 1 : Math.ceil(count / maxLabels)
}
