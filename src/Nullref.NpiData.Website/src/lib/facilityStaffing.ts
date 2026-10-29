import type { Facility } from './api'
import { formatCompact, formatFull, formatPercent } from './chartScale'
import { formatDate } from './format'

type CostReport = NonNullable<Facility['costReport']>
type NursingHome = NonNullable<Facility['nursingHome']>
type Quarter = NursingHome['staffing'][number]

/** "$25.4M", "-$1.5M" or "$812"; whole dollars under ten thousand. */
export function formatDollars(value: number | null | undefined): string {
  if (value == null || !Number.isFinite(value)) return ''
  return `${value < 0 ? '-' : ''}$${formatCompact(Math.abs(value))}`
}

/** "2026Q2" -> "Q2 2026"; anything else is shown as it came. */
export function quarterLabel(quarter: string): string {
  const m = /^(\d{4})Q([1-4])$/.exec(quarter)
  return m ? `Q${m[2]} ${m[1]}` : quarter
}

export interface FactView {
  label: string
  value: string
}

export interface CostReportView {
  /** The fiscal year as "Jul 1, 2023 to Jun 30, 2024". */
  period: string
  fileYear: number
  tiles: FactView[]
  /** Revenue, cost and income lines CMS states, in dollars; a line CMS left empty is not listed. */
  lines: FactView[]
  /** Contract labor as a share of salaries plus contract labor, or '' when it cannot be computed. */
  contractShare: string
}

function share(value: number | null | undefined): string {
  return value == null ? '' : formatPercent(value, 1)
}

export function costReportView(r: CostReport): CostReportView {
  const tiles: FactView[] = []
  if (r.beds != null) tiles.push({ label: 'Beds', value: formatFull(r.beds) })
  if (r.fteEmployees != null) tiles.push({ label: 'Employees on payroll (FTEs)', value: formatFull(r.fteEmployees) })
  if (r.internResidentFte != null) tiles.push({ label: 'Interns and residents (FTEs)', value: formatFull(r.internResidentFte) })
  if (r.contractLaborDirectPatientCare != null) {
    tiles.push({ label: 'Contract labor, direct patient care', value: formatDollars(r.contractLaborDirectPatientCare) })
  }
  const contractShare = share(r.contractLaborShare)
  if (contractShare) tiles.push({ label: 'Contract labor share of salaries plus contract labor', value: contractShare })
  const lines: FactView[] = []
  const add = (label: string, value: number | null | undefined) => {
    if (value != null) lines.push({ label, value: formatDollars(value) })
  }
  add('Total salaries (adjusted)', r.totalSalaries)
  add('Total patient revenue', r.totalPatientRevenue)
  add('Net patient revenue', r.netPatientRevenue)
  add('Total costs', r.totalCosts)
  add('Net income (negative is a loss)', r.netIncome)
  add('Cost of uncompensated care', r.uncompensatedCareCost)
  return {
    period: `${formatDate(r.fiscalYearBegin)} to ${formatDate(r.fiscalYearEnd)}`,
    fileYear: r.fileYear,
    tiles,
    lines,
    contractShare,
  }
}

export interface StaffingGroupView {
  key: 'rn' | 'lpn' | 'aide'
  label: string
  /** Columns for StackedColumns: employee hours, then contract hours. */
  columns: { label: string; values: number[] }[]
  table: { columns: string[]; rows: (string | number)[][] }
  summary: string
}

const GROUPS: { key: StaffingGroupView['key']; label: string; pick: (q: Quarter) => [number, number] }[] = [
  { key: 'rn', label: 'Registered nurses', pick: (q) => [q.rnEmployeeHours, q.rnContractHours] },
  { key: 'lpn', label: 'Licensed practical and vocational nurses', pick: (q) => [q.lpnEmployeeHours, q.lpnContractHours] },
  { key: 'aide', label: 'Nurse aides', pick: (q) => [q.aideEmployeeHours, q.aideContractHours] },
]

/** One chart per role group: employee and contract hours for each reported quarter, oldest first. Empty when no quarter is stored. */
export function staffingGroups(nh: NursingHome): StaffingGroupView[] {
  const quarters = [...nh.staffing].sort((a, b) => a.quarter.localeCompare(b.quarter))
  if (quarters.length === 0) return []
  return GROUPS.map((g) => {
    const columns = quarters.map((q) => {
      const [employee, contract] = g.pick(q)
      return { label: quarterLabel(q.quarter), values: [employee, contract] }
    })
    const last = columns[columns.length - 1]
    const total = last.values[0] + last.values[1]
    return {
      key: g.key,
      label: g.label,
      columns,
      table: {
        columns: ['Quarter', 'Days reported', 'Employee hours', 'Contract hours', 'Contract share of hours'],
        rows: quarters.map((q, i) => [
          columns[i].label,
          q.daysReported,
          formatFull(columns[i].values[0]),
          formatFull(columns[i].values[1]),
          formatPercent(columns[i].values[1], columns[i].values[0] + columns[i].values[1]),
        ]),
      },
      summary: `${g.label}: ${formatFull(total)} hours in ${last.label}, of which ${formatFull(last.values[1])} were contract hours.`,
    }
  })
}

export interface NursingHomeView {
  hasInfo: boolean
  tiles: FactView[]
  chain: string
  ownership: string
  changedOwnership: string
  asOf: string
  groups: StaffingGroupView[]
}

export function nursingHomeView(nh: NursingHome): NursingHomeView {
  const tiles: FactView[] = []
  if (nh.staffingRating != null) tiles.push({ label: 'CMS staffing rating', value: `${nh.staffingRating} of 5 stars` })
  if (nh.totalNurseHoursPerResidentDay != null) {
    tiles.push({ label: 'Nurse hours per resident per day', value: formatFull(nh.totalNurseHoursPerResidentDay) })
  }
  if (nh.totalNursingTurnover != null) tiles.push({ label: 'Nursing staff turnover', value: `${formatFull(nh.totalNursingTurnover)}%` })
  if (nh.rnTurnover != null) tiles.push({ label: 'Registered nurse turnover', value: `${formatFull(nh.rnTurnover)}%` })
  if (nh.administratorsLeft != null) tiles.push({ label: 'Administrators who left', value: formatFull(nh.administratorsLeft) })
  const chain =
    nh.chainName != null && nh.chainName !== ''
      ? nh.chainFacilityCount != null
        ? `${nh.chainName} (${formatFull(nh.chainFacilityCount)} nursing homes)`
        : nh.chainName
      : ''
  return {
    hasInfo: nh.hasProviderInfo,
    tiles,
    chain,
    ownership: nh.ownershipType ?? '',
    changedOwnership:
      nh.changedOwnershipLast12Months == null ? '' : nh.changedOwnershipLast12Months ? 'Yes' : 'No',
    asOf: nh.processingDate ? formatDate(nh.processingDate) : '',
    groups: staffingGroups(nh),
  }
}
