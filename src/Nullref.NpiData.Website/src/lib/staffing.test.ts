import { describe, expect, it } from 'vitest'
import type { HospitalStaffing, NursingHomeStaffing, StaffingSummary } from './api'
import {
  csvCell,
  headlineTiles,
  hospitalsCsv,
  nursingHomesCsv,
  ownerFlagsText,
  parseStaffingParams,
  serializeStaffingParams,
  sharePercent,
  sortOrder,
  stateBars,
  trendText,
} from './staffing'

const summary = {
  state: null,
  hospitals: { reportCount: 2984, medianContractLaborShare: 0.035, aboveTwentyPercentCount: 90, outlierCount: 52, totalContractLabor: 41200000000, fileYear: 2024, latestFiscalYearEnd: '2025-06-30' },
  nursingHomes: { homeCount: 14500, medianContractShare: 0.071, aboveTwentyPercentCount: 810, medianTotalNursingTurnover: 48.2, quarter: '2026Q2', processingDate: '2026-10-01' },
  states: [
    { state: 'GA', hospitalCount: 40, hospitalMedianContractShare: 0.062, nursingHomeCount: 300, nursingHomeMedianContractShare: 0.141, nursingHomeMedianTurnover: 50 },
    { state: 'ME', hospitalCount: 3, hospitalMedianContractShare: null, nursingHomeCount: 80, nursingHomeMedianContractShare: 0.2, nursingHomeMedianTurnover: 50 },
  ],
} as unknown as StaffingSummary

describe('staffing params', () => {
  it('round-trips and drops malformed values', () => {
    const s = parseStaffingParams(new URLSearchParams('tab=nursing-homes&state=ga&sort=turnover&owner=Reit&chain=419&page=3'))
    expect(s).toEqual({ tab: 'nursing-homes', state: 'GA', sort: 'turnover', ownerFlag: 'Reit', chainId: 419, page: 3 })
    expect(serializeStaffingParams(s).toString()).toBe('tab=nursing-homes&state=GA&sort=turnover&owner=Reit&chain=419&page=3')
    const bad = parseStaffingParams(new URLSearchParams('tab=x&state=zz9&sort=bad&owner=Bad&chain=-1&page=0'))
    expect(bad).toEqual({ tab: 'hospitals', state: '', sort: '', ownerFlag: '', chainId: 0, page: 1 })
    expect(parseStaffingParams(new URLSearchParams('owner=Reit&chain=4')).ownerFlag).toBe('')
  })
  it('maps the sort choice to the API order', () => {
    expect(sortOrder('hospitals', 'dollars')).toBe('ContractLabor,Desc')
    expect(sortOrder('hospitals', '')).toBe('')
    expect(sortOrder('nursing-homes', 'name')).toBe('Name,Asc')
    expect(sortOrder('hospitals', 'turnover')).toBe('')
  })
})

describe('staffing views', () => {
  it('formats shares to one decimal', () => {
    expect(sharePercent(0.2487)).toBe('24.9%')
    expect(sharePercent(0)).toBe('0.0%')
    expect(sharePercent(null)).toBe('')
  })
  it('builds the headline tiles of each tab', () => {
    const h = headlineTiles(summary, 'hospitals')
    expect(h.map((t) => t.value)).toEqual(['3.5%', '90', '$41.2B'])
    const n = headlineTiles(summary, 'nursing-homes')
    expect(n.map((t) => t.value)).toEqual(['7.1%', '810', '48.2%'])
  })
  it('lists states with a median only', () => {
    const bars = stateBars(summary, 'hospitals')
    expect(bars.items.map((i) => i.label)).toEqual(['Georgia'])
    expect(bars.items[0].value).toBe(6.2)
    expect(bars.items[0].href).toBe('/staffing-demand?state=GA')
    expect(stateBars(summary, 'nursing-homes').items.map((i) => i.label)).toEqual(['Maine', 'Georgia'])
  })
  it('keeps "not published" apart from "no"', () => {
    expect(ownerFlagsText({ privateEquity: true, holdingCompany: false })).toBe('Private equity')
    expect(ownerFlagsText({ privateEquity: false, holdingCompany: null })).toBe('None marked yes')
    expect(ownerFlagsText({})).toBe('Not published')
  })
  it('summarizes the trend', () => {
    const row = { trend: [{ quarter: '2025Q3', contractShare: 0.1 }, { quarter: '2026Q2', contractShare: 0.25 }] } as unknown as NursingHomeStaffing
    expect(trendText(row)).toBe('Q3 2025 10.0% to Q2 2026 25.0%')
    expect(trendText({ trend: [] } as unknown as NursingHomeStaffing)).toBe('')
  })
})

describe('staffing csv', () => {
  it('quotes cells and guards formula starts', () => {
    expect(csvCell('a,b')).toBe('"a,b"')
    expect(csvCell('say "hi"')).toBe('"say ""hi"""')
    expect(csvCell('=SUM(A1)')).toBe("'=SUM(A1)")
    expect(csvCell(-5)).toBe('-5')
    expect(csvCell(null)).toBe('')
  })
  it('writes one row per facility', () => {
    const h = { rank: 1, ccn: '110001', name: 'PEACHTREE GENERAL', city: 'ATLANTA', state: 'GA', typeOfControl: 'X', fiscalYearEnd: '2025-06-30', beds: 1, fteEmployees: 2, totalSalaries: 3, contractLabor: 4, contractLaborShare: 0.25, starRating: 4, privateEquity: true, flaggedOwners: [], note: null } as unknown as HospitalStaffing
    const lines = hospitalsCsv([h]).trim().split('\r\n')
    expect(lines).toHaveLength(2)
    expect(lines[1]).toContain('Peachtree General')
    expect(lines[1]).toContain('Private equity')
    const n = { rank: 1, ccn: '1', name: 'HOME', state: 'GA', quarter: '2026Q2', contractHours: 1, employeeHours: 2, contractShare: 0.3, trend: [], flaggedOwners: [] } as unknown as NursingHomeStaffing
    expect(nursingHomesCsv([n]).trim().split('\r\n')).toHaveLength(2)
  })
})
