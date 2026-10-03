import { describe, expect, it } from 'vitest'
import { initials, joinParts, sortLabel, toneFor, yearsSince } from './display'

describe('display helpers', () => {
  it('builds initials from "LAST, First" and from organisation names', () => {
    expect(initials('FERRONI, BRYAN R')).toBe('BF')
    expect(initials('Acme Clinic')).toBe('AC')
    expect(initials('Madonna')).toBe('MA')
    expect(initials('')).toBe('NP')
    expect(initials(null)).toBe('NP')
  })
  it('gives the same tone for the same seed and a palette colour always', () => {
    expect(toneFor('1508836339')).toBe(toneFor('1508836339'))
    expect(toneFor('1508836339')).toMatch(/^var\(--color-/)
    expect(toneFor(undefined)).toMatch(/^var\(--color-/)
  })
  it('counts whole years, not crossing the anniversary early', () => {
    const now = new Date(2026, 9, 3)
    expect(yearsSince('2006-10-03', now)).toBe(20)
    expect(yearsSince('2006-10-04', now)).toBe(19)
    expect(yearsSince('2026-10-04', now)).toBeNull()
    expect(yearsSince(null, now)).toBeNull()
    expect(yearsSince('nonsense', now)).toBeNull()
  })
  it('joins only the non-empty parts', () => {
    expect(joinParts(['Atlanta', '', null, 'GA'])).toBe('Atlanta, GA')
    expect(joinParts([])).toBe('')
  })
  it('labels sort fields', () => {
    expect(sortLabel('PracticeCity')).toBe('Practice city')
    expect(sortLabel('LastName')).toBe('Last name')
    expect(sortLabel('Npi')).toBe('NPI')
  })
})
