import type { InsightBar, InsightMonth, SpecialtyInsights, WeeklyChanges } from './api'
import type { LabeledValue } from './chartScale'
import { formatFull } from './chartScale'
import { formatName } from './format'
import type { ChartTable } from '../components/charts/ChartFrame'
import { specialtyPath, locationPath } from './landing'

/** Where the counts of the landing-page charts come from; the ChartFrame dates each line with the source's last load. */
export const NPPES_SOURCE = { kind: 'NppesFull', label: 'CMS NPPES registry' } as const
export const PPEF_SOURCE = { kind: 'CmsPpefReassignment', label: 'CMS Medicare Provider Enrollment (PPEF) reassignments' } as const
export const CLINICIANS_SOURCE = { kind: 'CmsClinicians', label: 'CMS Doctors and Clinicians' } as const

const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']

/** "2026-03-01" -> "Mar 2026"; anything that is not a date is returned as it came. */
export function monthLabel(iso: string): string {
  const m = /^(\d{4})-(\d{2})/.exec(iso)
  return m ? `${MONTHS[Number(m[2]) - 1]} ${m[1]}` : iso
}

/** "2026-03-02" -> "Mar 2". */
export function dayLabel(iso: string): string {
  const m = /^(\d{4})-(\d{2})-(\d{2})/.exec(iso)
  return m ? `${MONTHS[Number(m[2]) - 1]} ${Number(m[3])}` : iso
}

export interface SeriesView {
  labels: string[]
  series: { name: string; values: number[] }[]
  table: ChartTable
  summary: string
}

/**
 * Registrations per month for a line chart. With `both` the chart has two lines (individuals, organizations); otherwise individuals only,
 * which is the line a clinician page cares about. The summary names the peak so a screen reader hears what the picture shows.
 */
export function registrationView(months: readonly InsightMonth[] | null | undefined, both: boolean): SeriesView {
  const rows = months ?? []
  const labels = rows.map((m) => monthLabel(m.month))
  const individuals = rows.map((m) => m.individuals)
  const organizations = rows.map((m) => m.organizations)
  const series = both
    ? [
        { name: 'Individuals', values: individuals },
        { name: 'Organizations', values: organizations },
      ]
    : [{ name: 'Individuals', values: individuals }]
  const table: ChartTable = both
    ? { columns: ['Month', 'Individuals', 'Organizations'], rows: rows.map((m, i) => [labels[i], m.individuals, m.organizations]) }
    : { columns: ['Month', 'Individuals'], rows: rows.map((m, i) => [labels[i], m.individuals]) }
  let summary = 'No registrations to show.'
  if (rows.length > 0) {
    const peak = individuals.indexOf(Math.max(...individuals))
    summary = `New NPI registrations per month, ${labels[0]} to ${labels[labels.length - 1]}. Individuals peaked in ${labels[peak]} at ${formatFull(individuals[peak])}.`
  }
  return { labels, series, table, summary }
}

const BAND_LABELS = ['0-9 years', '10-19 years', '20-29 years', '30-39 years', '40+ years'] as const

export interface BandsView {
  items: LabeledValue[]
  table: ChartTable
  summary: string
  known: number
  total: number
}

/** The five graduation bands plus the clinicians whose year is unknown, in order (a histogram keeps the order of the bands). */
export function graduationView(b: SpecialtyInsights['graduationBands']): BandsView {
  if (!b) return { items: [], table: { columns: ['Years since graduation', 'Clinicians'], rows: [] }, summary: 'No graduation years to show.', known: 0, total: 0 }
  const counts = [b.years0To9, b.years10To19, b.years20To29, b.years30To39, b.years40Plus]
  const items: LabeledValue[] = counts.map((value, i) => ({ label: BAND_LABELS[i], value }))
  const unknown = Math.max(0, b.providerCount - b.knownGraduationYearCount)
  if (unknown > 0) items.push({ label: 'Year unknown', value: unknown })
  const largest = items.reduce((a, c) => (c.value > a.value ? c : a), items[0])
  return {
    items,
    table: { columns: ['Years since graduation', 'Clinicians'], rows: items.map((i) => [i.label, i.value]) },
    summary: `Clinicians by years since graduation. ${largest.label} is the largest group with ${formatFull(largest.value)} of ${formatFull(b.providerCount)}.`,
    known: b.knownGraduationYearCount,
    total: b.providerCount,
  }
}

/** Bars with links: specialties link to their national page, states to the specialty in that state. Names are title-cased. */
export function barItems(bars: readonly InsightBar[] | null | undefined, hrefFor?: (bar: InsightBar) => string | undefined): LabeledValue[] {
  return (bars ?? []).map((b) => ({ label: formatName(b.label), value: b.value, href: hrefFor?.(b) }))
}

export const specialtyBars = (bars: readonly InsightBar[] | null | undefined) =>
  barItems(bars, (b) => (b.code ? specialtyPath(b.code) : undefined))

/** Billing organizations link to their organization page by NPI. */
export const organizationBars = (bars: readonly InsightBar[] | null | undefined) =>
  barItems(bars, (b) => (b.code ? `/organization/${encodeURIComponent(b.code)}` : undefined))

/** Top areas of a specialty page: states link to the specialty in that state; counties have no page, so they are plain rows. */
export const areaBars = (slug: string, state: string | null | undefined, bars: readonly InsightBar[] | null | undefined) =>
  barItems(bars, (b) => (!state && b.code ? specialtyPath(slug, b.code) : undefined))

export const stateBars = (bars: readonly InsightBar[] | null | undefined) =>
  barItems(bars, (b) => (b.code && b.code.length === 2 ? locationPath(b.code) : undefined))

export const barTable = (head: string, items: readonly LabeledValue[]): ChartTable => ({
  columns: [head, 'Clinicians'],
  rows: items.map((i) => [i.label, i.value]),
})

export const barSummary = (what: string, items: readonly LabeledValue[]): string =>
  items.length === 0 ? `No ${what} to show.` : `${what}: ${items[0].label} is first with ${formatFull(items[0].value)}.`

export interface WeeklyView {
  columns: { label: string; values: number[] }[]
  series: string[]
  table: ChartTable
  summary: string
  total: number
}

export const WEEKLY_SERIES = ['Registry', 'Medicare', 'Exclusions and licenses'] as const

/** Changes per week in three groups, oldest first. */
export function weeklyView(w: WeeklyChanges | null | undefined): WeeklyView {
  const weeks = w?.weeks ?? []
  const columns = weeks.map((x) => ({ label: dayLabel(x.weekStart), values: [x.registry, x.medicare, x.exclusionsAndLicenses] }))
  const total = weeks.reduce((s, x) => s + x.registry + x.medicare + x.exclusionsAndLicenses, 0)
  return {
    columns,
    series: [...WEEKLY_SERIES],
    table: {
      columns: ['Week starting', ...WEEKLY_SERIES],
      rows: weeks.map((x, i) => [columns[i].label, x.registry, x.medicare, x.exclusionsAndLicenses]),
    },
    summary: `Detected changes per week for the last ${weeks.length} complete weeks, ${formatFull(total)} in all.`,
    total,
  }
}
