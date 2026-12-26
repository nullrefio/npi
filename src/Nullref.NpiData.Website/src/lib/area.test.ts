import { describe, expect, it } from 'vitest'
import type { AreaWage } from './api'
import { formatRate, supplyText, wageText } from './area'

const wage = (over: Partial<AreaWage>): AreaWage =>
  ({
    socCode: '29-1123',
    occupationTitle: 'Physical Therapists',
    areaName: 'Atlanta-Sandy Springs-Roswell, GA',
    year: 2024,
    annualMedian: 91950,
    ...over,
  }) as AreaWage

describe('area text', () => {
  it('rounds a rate to a decimal under ten and a whole number above', () => {
    expect(formatRate(7.26)).toBe('7.3')
    expect(formatRate(77.2)).toBe('77')
    expect(formatRate(1234.5)).toBe('1,235')
  })

  it('states the county rate and the state rate, nothing more', () => {
    expect(supplyText(77.2, 80.1)).toBe('77 per 100,000 people (the state: 80)')
    expect(supplyText(77.2, null)).toBe('77 per 100,000 people')
    expect(supplyText(null, 80)).toBeNull()
    expect(supplyText(0, 80)).toBe('0.0 per 100,000 people (the state: 80)')
  })

  it('words a wage as the occupation’s wage in the area, never the provider’s pay', () => {
    expect(wageText(wage({}))).toBe(
      'BLS median wage for Physical Therapists in Atlanta-Sandy Springs-Roswell, GA, 2024: $91,950 a year. This is not this provider’s pay.',
    )
    expect(wageText(wage({ areaName: null }))).not.toContain(' in null')
    expect(wageText(wage({}), 'a provider')).toContain('not a provider’s pay')
  })

  it('says nothing when BLS withholds the median', () => {
    expect(wageText(wage({ annualMedian: null }))).toBeNull()
    expect(wageText(null)).toBeNull()
  })
})
