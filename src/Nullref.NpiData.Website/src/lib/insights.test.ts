import { describe, expect, it } from 'vitest'
import { areaBars, organizationBars, barSummary, dayLabel, graduationView, monthLabel, registrationView, specialtyBars, weeklyView } from './insights'

describe('monthLabel and dayLabel', () => {
  it('formats ISO dates and passes anything else through', () => {
    expect(monthLabel('2026-03-01')).toBe('Mar 2026')
    expect(dayLabel('2026-03-02')).toBe('Mar 2')
    expect(monthLabel('soon')).toBe('soon')
  })
})

describe('registrationView', () => {
  const months = [
    { month: '2026-01-01', individuals: 10, organizations: 2 },
    { month: '2026-02-01', individuals: 30, organizations: 1 },
    { month: '2026-03-01', individuals: 20, organizations: 4 },
  ]
  it('has one line for individuals, or two with organizations, and the same numbers in the table', () => {
    const one = registrationView(months, false)
    expect(one.series.map((s) => s.name)).toEqual(['Individuals'])
    expect(one.table.rows[1]).toEqual(['Feb 2026', 30])
    const two = registrationView(months, true)
    expect(two.series.map((s) => s.name)).toEqual(['Individuals', 'Organizations'])
    expect(two.table.columns).toEqual(['Month', 'Individuals', 'Organizations'])
    expect(two.summary).toContain('peaked in Feb 2026 at 30')
  })
  it('is empty for no months', () => {
    const view = registrationView(null, true)
    expect(view.labels).toEqual([])
    expect(view.summary).toMatch(/no registrations/i)
  })
})

describe('graduationView', () => {
  it('keeps the bands in order and adds the clinicians whose year is unknown', () => {
    const view = graduationView({ providerCount: 100, knownGraduationYearCount: 90, years0To9: 10, years10To19: 30, years20To29: 25, years30To39: 15, years40Plus: 10 })
    expect(view.items.map((i) => i.label)).toEqual(['0-9 years', '10-19 years', '20-29 years', '30-39 years', '40+ years', 'Year unknown'])
    expect(view.items[5].value).toBe(10)
    expect(view.summary).toContain('10-19 years is the largest group with 30 of 100')
  })
  it('has no unknown column when every year is known, and no items without bands', () => {
    expect(graduationView({ providerCount: 5, knownGraduationYearCount: 5, years0To9: 5, years10To19: 0, years20To29: 0, years30To39: 0, years40Plus: 0 }).items).toHaveLength(5)
    expect(graduationView(null).items).toEqual([])
  })
})

describe('bars', () => {
  it('links specialties to their page and states to the specialty in that state', () => {
    expect(specialtyBars([{ label: 'FAMILY MEDICINE', code: 'family-medicine', value: 5 }])[0]).toMatchObject({ label: 'Family Medicine', href: '/specialty/family-medicine' })
    expect(areaBars('family-medicine', null, [{ label: 'Georgia', code: 'GA', value: 3 }])[0].href).toBe('/specialty/family-medicine/ga')
    expect(areaBars('family-medicine', 'GA', [{ label: 'Fulton County, GA', code: '13121', value: 3 }])[0].href).toBeUndefined()
  })
  it('links billing organizations to their page by NPI', () => {
    expect(organizationBars([{ label: 'ACME', code: '1000000001', value: 4 }])[0].href).toBe('/organization/1000000001')
  })
  it('summarizes the first row, or says there is nothing', () => {
    expect(barSummary('states', [{ label: 'Georgia', value: 3 }])).toContain('Georgia is first with 3')
    expect(barSummary('states', [])).toBe('No states to show.')
  })
})

describe('weeklyView', () => {
  it('turns weeks into three-segment columns and totals them', () => {
    const view = weeklyView({ hasRows: true, weeks: [{ weekStart: '2026-10-05', registry: 4, medicare: 1, exclusionsAndLicenses: 2 }, { weekStart: '2026-10-12', registry: 0, medicare: 0, exclusionsAndLicenses: 1 }] })
    expect(view.columns[0]).toEqual({ label: 'Oct 5', values: [4, 1, 2] })
    expect(view.total).toBe(8)
    expect(view.table.rows[1]).toEqual(['Oct 12', 0, 0, 1])
  })
  it('is empty without data', () => {
    expect(weeklyView(null).columns).toEqual([])
  })
})
