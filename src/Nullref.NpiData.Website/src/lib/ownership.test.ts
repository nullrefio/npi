import { describe, expect, it } from 'vitest'
import type { OwnershipSummary } from './api'
import { ownerView, ownershipZipPoints, parseExplorerParams, serializeExplorerParams, summaryView } from './ownership'

const summary: OwnershipSummary = {
  facilityCount: 3,
  types: [{ facilityType: 'Hospital', count: 2 }, { facilityType: 'Hospice', count: 1 }],
  flags: [
    { flag: 'PrivateEquity', facilityType: 'Hospital', yes: 1, no: 0, notPublished: 1 },
    { flag: 'PrivateEquity', facilityType: 'Hospice', yes: 0, no: 0, notPublished: 1 },
  ],
}

describe('summaryView', () => {
  it('keeps "not published" as its own segment and never folds it into "no"', () => {
    const pe = summaryView(summary).find((x) => x.flag === 'PrivateEquity')!
    expect(pe.rows[0].segments.map((s) => s.label)).toEqual(['Yes', 'No', 'Not published'])
    expect(pe.rows[0].label).toBe('Hospital')
    expect(pe.table.rows).toEqual([['Hospital', 1, 0, 1], ['Hospice', 0, 0, 1]])
    expect(pe.summary).toContain('1 of 3')
  })

  it('has a chart for every flag, empty when CMS has no rows', () => {
    const views = summaryView(summary)
    expect(views).toHaveLength(5)
    expect(views.find((x) => x.flag === 'Reit')!.rows).toEqual([])
  })
})

describe('explorer params', () => {
  it('drops unknown values and round-trips known ones', () => {
    expect(parseExplorerParams(new URLSearchParams('flag=Bad&facilityType=Nope&state=zz9&page=-2'))).toEqual({ flag: '', facilityType: '', state: '', page: 1 })
    const s = parseExplorerParams(new URLSearchParams('flag=Reit&facilityType=Hospice&state=ga&page=3'))
    expect(s).toEqual({ flag: 'Reit', facilityType: 'Hospice', state: 'GA', page: 3 })
    expect(serializeExplorerParams(s).toString()).toBe('flag=Reit&facilityType=Hospice&state=GA&page=3')
  })
})

describe('ownershipZipPoints', () => {
  it('merges facilities at the same place into one circle', () => {
    const pts = ownershipZipPoints([
      { id: 'a', name: 'ONE', latitude: 33.88, longitude: -84.377 },
      { id: 'b', name: 'TWO', latitude: 33.88, longitude: -84.377 },
      { id: 'c', name: 'THREE', latitude: 30, longitude: -90 },
    ])
    expect(pts.map((p) => p.count).sort()).toEqual([1, 2])
  })
})

describe('ownerView', () => {
  const base = {
    ownerPacId: '0100000001', name: 'FIXTURE HEALTH HOLDINGS LLC', facilityCount: 2, facilitiesTruncated: false, isPrivateEquity: null, isHoldingCompany: true,
    isReit: null, isForProfit: null, isNonProfit: null, types: [{ facilityType: 'Hospital' as const, count: 2 }], states: [{ label: 'GA', count: 2 }], roles: [], points: [],
  }
  const row = (id: string, ccn: string | null, role: string, interest: boolean) => ({
    enrollmentId: id, ccn, npi: '1', name: 'X', facilityType: 'Hospital' as const, state: 'GA', roleCode: interest ? '34' : '40', role, isFinancialInterest: interest,
  })

  it('names the role when none of the rows is an ownership interest', () => {
    const v = ownerView({ ...base, facilities: [row('a', '110001', 'OFFICER', false), row('b', '110002', 'OFFICER', false)] })
    expect(v.statement).toBe('CMS lists Fixture Health Holdings Llc as officer of 2 facilities.')
  })

  it('does not call a mixed list ownership, and links only six character CCNs', () => {
    const v = ownerView({ ...base, facilities: [row('a', '110001', 'DIRECT', true), row('b', '12345', 'OFFICER', false)] })
    expect(v.statement).toContain('in the roles shown below')
    expect(v.groups[0].rows.map((r) => r.ccn)).toEqual(['110001', ''])
  })

  it('says "as an owner or partner" only when every row is an interest', () => {
    const v = ownerView({ ...base, facilities: [row('a', '110001', 'DIRECT', true), row('b', '110002', 'DIRECT', true)] })
    expect(v.statement).toContain('as an owner or partner of 2 facilities')
  })
})
