import type { HospitalStaffing, NursingHomeStaffing, StaffingSummary } from './api'
import { formatFull } from './chartScale'
import type { LabeledValue } from './chartScale'
import type { ChartTable } from '../components/charts/ChartFrame'
import { formatDollars, quarterLabel } from './facilityStaffing'
import { formatDate, formatName } from './format'
import { STATES } from './states'

/** The sentence that says what the staffing page counts, on the page and in the documentation. Facts about files, never a judgment of a facility. */
export const STAFFING_LIMIT_TEXT =
  'Counts what CMS publishes. Hospital cost reports are self-reported and not audited here, and contract labor is a cost-report line that can include contracted physician groups. Nursing home hours come from payroll. A share describes a file, not a facility: it says nothing about the quality of care, and billing is not employment.'

export const STAFFING_SOURCES = {
  hospitals: { kind: 'CmsHospitalCostReport', label: 'CMS Hospital Provider Cost Report' },
  nursingHomes: { kind: 'CmsPbjNurseStaffing', label: 'CMS Payroll Based Journal nurse staffing' },
} as const

/** Reports above this share are listed apart, unranked (the same constant as the API: `StaffingDemandService.OutlierShare`). */
export const OUTLIER_PERCENT = 25
/** The headline row counts facilities above this share. */
export const HEADLINE_PERCENT = 20

export const OUTLIER_NOTE =
  'Unusual for this file: check the hospital’s cost report. Some filers state salaries and contracted groups differently, so these shares are not comparable with the ranked list.'

export const STAFFING_PAGE_SIZE = 25
/** The most outlier rows shown (the API page maximum). */
export const OUTLIER_PAGE_SIZE = 50
/** The most rows one CSV download holds. */
export const STAFFING_EXPORT_MAX_ROWS = 1000

export type StaffingTab = 'hospitals' | 'nursing-homes'

export const HOSPITAL_SORTS = [
  { value: '', label: 'Contract labor share', order: '' },
  { value: 'dollars', label: 'Contract labor dollars', order: 'ContractLabor,Desc' },
] as const

export const NURSING_HOME_SORTS = [
  { value: '', label: 'Contract share of nursing hours', order: '' },
  { value: 'turnover', label: 'Nursing staff turnover', order: 'TotalNursingTurnover,Desc' },
  { value: 'name', label: 'Name', order: 'Name,Asc' },
] as const

export const OWNER_FLAG_OPTIONS = [
  { value: '', label: 'Any owner' },
  { value: 'PrivateEquity', label: 'Owner marked private equity' },
  { value: 'HoldingCompany', label: 'Owner marked holding company' },
  { value: 'Reit', label: 'Owner marked REIT' },
] as const

export interface StaffingState {
  tab: StaffingTab
  state: string
  sort: string
  ownerFlag: string
  chainId: number
  page: number
}

export const EMPTY_STAFFING: StaffingState = { tab: 'hospitals', state: '', sort: '', ownerFlag: '', chainId: 0, page: 1 }

/** URL <-> state; unknown or malformed values are dropped. */
export function parseStaffingParams(p: URLSearchParams): StaffingState {
  const tab: StaffingTab = p.get('tab') === 'nursing-homes' ? 'nursing-homes' : 'hospitals'
  const st = (p.get('state') ?? '').toUpperCase()
  const sorts = tab === 'hospitals' ? HOSPITAL_SORTS : NURSING_HOME_SORTS
  const sort = p.get('sort') ?? ''
  const flag = p.get('owner') ?? ''
  const chain = Number(p.get('chain'))
  const page = Number(p.get('page'))
  return {
    tab,
    state: STATES.some((s) => s.code === st) ? st : '',
    sort: sorts.some((s) => s.value === sort) ? sort : '',
    ownerFlag: tab === 'nursing-homes' && OWNER_FLAG_OPTIONS.some((o) => o.value === flag) ? flag : '',
    chainId: tab === 'nursing-homes' && Number.isInteger(chain) && chain >= 1 ? chain : 0,
    page: Number.isInteger(page) && page >= 1 ? page : 1,
  }
}

export function serializeStaffingParams(s: StaffingState): URLSearchParams {
  const q = new URLSearchParams()
  if (s.tab !== 'hospitals') q.set('tab', s.tab)
  if (s.state) q.set('state', s.state)
  if (s.sort) q.set('sort', s.sort)
  if (s.ownerFlag) q.set('owner', s.ownerFlag)
  if (s.chainId) q.set('chain', String(s.chainId))
  if (s.page > 1) q.set('page', String(s.page))
  return q
}

/** The API `order` for the sort choice of the tab ('' is the default, share, largest first). */
export function sortOrder(tab: StaffingTab, sort: string): string {
  const sorts = tab === 'hospitals' ? HOSPITAL_SORTS : NURSING_HOME_SORTS
  return sorts.find((s) => s.value === sort)?.order ?? ''
}

/** "12.3%": a share between 0 and 1 as a percentage. */
export function sharePercent(share: number | null | undefined): string {
  if (share == null || !Number.isFinite(share)) return ''
  const p = share * 100
  return p > 0 && p < 0.05 ? '<0.1%' : `${p.toFixed(1)}%`
}

export interface TileView {
  label: string
  value: string
  delta?: string
}

/** The headline row of the tab: median contract share, facilities above 20%, and the third figure (turnover for nursing homes, contract labor dollars for hospitals). */
export function headlineTiles(summary: StaffingSummary, tab: StaffingTab): TileView[] {
  if (tab === 'hospitals') {
    const h = summary.hospitals
    return [
      { label: 'Median contract labor share', value: h.medianContractLaborShare == null ? 'n/a' : sharePercent(h.medianContractLaborShare), delta: `${formatFull(h.reportCount)} cost reports with both figures` },
      { label: `Reports above ${HEADLINE_PERCENT}%`, value: formatFull(h.aboveTwentyPercentCount), delta: `${formatFull(h.outlierCount)} above ${OUTLIER_PERCENT}% are listed apart` },
      { label: 'Contract labor, direct patient care', value: formatDollars(h.totalContractLabor) || '$0', delta: 'All listed reports together' },
    ]
  }
  const n = summary.nursingHomes
  return [
    { label: 'Median contract share of nursing hours', value: n.medianContractShare == null ? 'n/a' : sharePercent(n.medianContractShare), delta: `${formatFull(n.homeCount)} nursing homes${n.quarter ? `, ${quarterLabel(n.quarter)}` : ''}` },
    { label: `Homes above ${HEADLINE_PERCENT}%`, value: formatFull(n.aboveTwentyPercentCount) },
    { label: 'Median nursing staff turnover', value: n.medianTotalNursingTurnover == null ? 'n/a' : `${formatFull(Math.round(n.medianTotalNursingTurnover * 10) / 10)}%` },
  ]
}

/** The as-of line of the tab's source. */
export function asOfText(summary: StaffingSummary, tab: StaffingTab): string {
  if (tab === 'hospitals') {
    const h = summary.hospitals
    return h.fileYear ? `CMS cost report file ${h.fileYear}${h.latestFiscalYearEnd ? `, latest fiscal year ends ${formatDate(h.latestFiscalYearEnd)}` : ''}.` : ''
  }
  const n = summary.nursingHomes
  return n.quarter ? `Payroll Based Journal ${quarterLabel(n.quarter)}${n.processingDate ? `, Care Compare of ${formatDate(n.processingDate)}` : ''}.` : ''
}

export interface StateBarsView {
  items: LabeledValue[]
  table: ChartTable
  summary: string
}

const stateName = (code: string) => STATES.find((s) => s.code === code)?.name ?? code

/** The ten states with the highest median share of the tab, among states with enough facilities for a median. Each bar links to that state's page view. */
export function stateBars(summary: StaffingSummary, tab: StaffingTab): StateBarsView {
  const rows = summary.states
    .map((s) => ({
      code: s.state,
      count: tab === 'hospitals' ? s.hospitalCount : s.nursingHomeCount,
      share: tab === 'hospitals' ? s.hospitalMedianContractShare : s.nursingHomeMedianContractShare,
    }))
    .filter((r): r is { code: string; count: number; share: number } => r.share != null)
    .sort((a, b) => b.share - a.share || a.code.localeCompare(b.code))
    .slice(0, 10)
  const noun = tab === 'hospitals' ? 'hospitals' : 'nursing homes'
  const items = rows.map((r) => ({
    label: stateName(r.code),
    value: Math.round(r.share * 1000) / 10,
    href: `/staffing-demand?${serializeStaffingParams({ ...EMPTY_STAFFING, tab, state: r.code }).toString()}`,
  }))
  return {
    items,
    table: { columns: ['State', `Median share`, `Number of ${noun}`], rows: rows.map((r) => [stateName(r.code), sharePercent(r.share), formatFull(r.count)]) },
    summary: rows.length > 0 ? `${stateName(rows[0].code)} has the highest median among states, ${sharePercent(rows[0].share)}.` : 'No state has enough facilities for a median.',
  }
}

const LABEL_FLAG = (v: boolean | null | undefined, yes: string): string | null => (v === true ? yes : null)

/** What CMS's owner flags say for the facility: the flags marked yes, "None marked yes" when some answered, "Not published" when none did. */
export function ownerFlagsText(row: { privateEquity?: boolean | null; holdingCompany?: boolean | null; reit?: boolean | null }): string {
  const yes = [LABEL_FLAG(row.privateEquity, 'Private equity'), LABEL_FLAG(row.holdingCompany, 'Holding company'), LABEL_FLAG(row.reit, 'REIT')].filter(Boolean) as string[]
  if (yes.length > 0) return yes.join(', ')
  const answered = [row.privateEquity, row.holdingCompany, row.reit].some((v) => v === false)
  return answered ? 'None marked yes' : 'Not published'
}

/** "Q3 2025 12.0% to Q2 2026 18.0%": the first and the last stored quarter of the trend; '' when fewer than two quarters. */
export function trendText(row: NursingHomeStaffing): string {
  if (row.trend.length < 2) return ''
  const first = row.trend[0]
  const last = row.trend[row.trend.length - 1]
  return `${quarterLabel(first.quarter)} ${sharePercent(first.contractShare)} to ${quarterLabel(last.quarter)} ${sharePercent(last.contractShare)}`
}

export const hospitalName = (r: HospitalStaffing): string => formatName(r.name) || `CCN ${r.ccn}`
export const nursingHomeName = (r: NursingHomeStaffing): string => formatName(r.name) || `CCN ${r.ccn}`

/** A CSV cell. A text cell that starts with `=`, `+`, `-`, `@`, tab or CR gets a leading apostrophe so a spreadsheet cannot run it, as the API's exports do. */
export function csvCell(value: string | number | boolean | null | undefined): string {
  if (value == null) return ''
  let text = String(value)
  if (typeof value === 'string' && /^[=+\-@\t\r]/.test(text)) text = `'${text}`
  return /[",\r\n]/.test(text) ? `"${text.replace(/"/g, '""')}"` : text
}

export const csvRow = (cells: (string | number | boolean | null | undefined)[]): string => cells.map(csvCell).join(',')

export function hospitalsCsv(rows: HospitalStaffing[]): string {
  const head = ['Rank', 'CCN', 'Hospital', 'City', 'State', 'Type of control', 'Fiscal year end', 'Beds', 'FTE employees', 'Total salaries', 'Contract labor', 'Contract labor share', 'Star rating', 'Owner flags (CMS)', 'Note']
  const body = rows.map((r) =>
    csvRow([r.rank ?? '', r.ccn, hospitalName(r), formatName(r.city), r.state, r.typeOfControl, r.fiscalYearEnd, r.beds, r.fteEmployees, r.totalSalaries, r.contractLabor, r.contractLaborShare, r.starRating, ownerFlagsText(r), r.note]),
  )
  return [csvRow(head), ...body].join('\r\n') + '\r\n'
}

export function nursingHomesCsv(rows: NursingHomeStaffing[]): string {
  const head = ['Rank', 'CCN', 'Nursing home', 'State', 'Certified beds', 'Chain', 'Staffing rating', 'Nursing staff turnover (%)', 'Quarter', 'Contract hours', 'Employee hours', 'Contract share of hours', 'Trend', 'Owner flags (CMS)']
  const body = rows.map((r) =>
    csvRow([r.rank ?? '', r.ccn, nursingHomeName(r), r.state, r.certifiedBeds, formatName(r.chainName), r.staffingRating, r.totalNursingTurnover, r.quarter, r.contractHours, r.employeeHours, r.contractShare, trendText(r), ownerFlagsText(r)]),
  )
  return [csvRow(head), ...body].join('\r\n') + '\r\n'
}
