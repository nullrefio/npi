import { describe, expect, it } from 'vitest'
import type { Facility } from './api'
import { costReportView, formatDollars, nursingHomeView, quarterLabel, staffingGroups } from './facilityStaffing'

type CostReport = NonNullable<Facility['costReport']>
type NursingHome = NonNullable<Facility['nursingHome']>

const report: CostReport = {
  fileYear: 2024,
  fiscalYearBegin: '2023-07-01',
  fiscalYearEnd: '2024-06-30',
  isRural: false,
  beds: 120,
  fteEmployees: 840.5,
  internResidentFte: 12.25,
  totalSalaries: 75_000_000,
  contractLaborDirectPatientCare: 25_000_000,
  contractLaborShare: 0.25,
  totalPatientRevenue: 400_000_000,
  netPatientRevenue: 180_000_000,
  totalCosts: 90_000_000,
  netIncome: -1_500_000,
  uncompensatedCareCost: null,
}

const quarter = (q: string, rn: [number, number]) => ({
  quarter: q, daysReported: 91, meanCensus: 60, rnEmployeeHours: rn[0], rnContractHours: rn[1],
  lpnEmployeeHours: 20, lpnContractHours: 0, aideEmployeeHours: 300, aideContractHours: 100,
})

const home: NursingHome = {
  hasProviderInfo: true, ownershipType: 'For profit - Corporation', certifiedBeds: 85, chainId: 419, chainName: 'FIXTURE CARE GROUP', chainFacilityCount: 12,
  overallRating: 2, staffingRating: 3, totalNurseHoursPerResidentDay: 3.9, totalNursingTurnover: 44.9, rnTurnover: 52.1, administratorsLeft: 2,
  changedOwnershipLast12Months: false, processingDate: '2026-10-01',
  staffing: [quarter('2026Q2', [100, 50]), quarter('2025Q4', [90, 10])],
}

describe('formatDollars', () => {
  it('abbreviates large amounts and keeps the sign', () => {
    expect(formatDollars(25_000_000)).toBe('$25M')
    expect(formatDollars(-1_500_000)).toBe('-$1.5M')
    expect(formatDollars(812)).toBe('$812')
    expect(formatDollars(null)).toBe('')
  })
})

describe('quarterLabel', () => {
  it('writes the quarter first and leaves anything else alone', () => {
    expect(quarterLabel('2026Q2')).toBe('Q2 2026')
    expect(quarterLabel('2026')).toBe('2026')
  })
})

describe('costReportView', () => {
  it('shows the tiles and the money lines CMS stated, and skips the ones it left empty', () => {
    const v = costReportView(report)
    expect(v.tiles.map((t) => t.label)).toEqual([
      'Beds',
      'Employees on payroll (FTEs)',
      'Interns and residents (FTEs)',
      'Contract labor, direct patient care',
      'Contract labor share of salaries plus contract labor',
    ])
    expect(v.tiles[4].value).toBe('25%')
    expect(v.lines.map((l) => l.label)).not.toContain('Cost of uncompensated care')
    expect(v.lines.find((l) => l.label.startsWith('Net income'))?.value).toBe('-$1.5M')
    expect(v.period).toContain('2023')
    expect(v.period).toContain('2024')
  })

  it('has no contract tiles when the report states no contract labor', () => {
    const v = costReportView({ ...report, contractLaborDirectPatientCare: null, contractLaborShare: null })
    expect(v.tiles.map((t) => t.label)).toEqual(['Beds', 'Employees on payroll (FTEs)', 'Interns and residents (FTEs)'])
    expect(v.contractShare).toBe('')
  })
})

describe('staffingGroups', () => {
  it('makes one group per role, oldest quarter first, employee hours before contract hours', () => {
    const groups = staffingGroups(home)
    expect(groups.map((g) => g.key)).toEqual(['rn', 'lpn', 'aide'])
    expect(groups[0].columns).toEqual([
      { label: 'Q4 2025', values: [90, 10] },
      { label: 'Q2 2026', values: [100, 50] },
    ])
    expect(groups[0].table.rows[1]).toEqual(['Q2 2026', 91, '100', '50', '33%'])
    expect(groups[0].summary).toContain('150 hours in Q2 2026')
    expect(groups[0].summary).toContain('50 were contract hours')
  })

  it('is empty without quarters', () => {
    expect(staffingGroups({ ...home, staffing: [] })).toEqual([])
  })
})

describe('nursingHomeView', () => {
  it('shows the turnover, rating and chain facts', () => {
    const v = nursingHomeView(home)
    expect(v.tiles.map((t) => t.value)).toEqual(['3 of 5 stars', '3.9', '44.9%', '52.1%', '2'])
    expect(v.chain).toBe('FIXTURE CARE GROUP (12 nursing homes)')
    expect(v.changedOwnership).toBe('No')
    expect(v.groups).toHaveLength(3)
  })

  it('omits what CMS does not state', () => {
    const v = nursingHomeView({
      hasProviderInfo: false, staffing: [quarter('2026Q2', [1, 1])],
    } as NursingHome)
    expect(v.hasInfo).toBe(false)
    expect(v.tiles).toEqual([])
    expect(v.chain).toBe('')
    expect(v.changedOwnership).toBe('')
    expect(v.asOf).toBe('')
  })
})
