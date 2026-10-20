import { describe, expect, it } from 'vitest'
import { formatAddress, formatCredential, formatDate, formatMiles, formatName, formatPhone, formatPostalCode, mapLink, realDate } from './format'

describe('format', () => {
  it('formats phones', () => {
    expect(formatPhone('4045551212')).toBe('(404) 555-1212')
    expect(formatPhone('14045551212')).toBe('(404) 555-1212')
    expect(formatPhone('555')).toBe('555')
    expect(formatPhone(null)).toBe('')
  })
  it('formats distances', () => {
    expect(formatMiles(0)).toBe('same ZIP')
    expect(formatMiles(2.46)).toBe('2.5 mi')
    expect(formatMiles(9.04)).toBe('9.0 mi')
    expect(formatMiles(24.6)).toBe('25 mi')
  })
  it('formats ZIP+4', () => {
    expect(formatPostalCode('303421234')).toBe('30342-1234')
    expect(formatPostalCode('30342')).toBe('30342')
    expect(formatPostalCode(undefined)).toBe('')
  })
  it('title-cases registry names', () => {
    expect(formatName("SMITH-JONES, JANE A")).toBe('Smith-Jones, Jane A')
    expect(formatName("O'BRIEN")).toBe("O'Brien")
    expect(formatName(null)).toBe('')
  })
  it('keeps credentials as written', () => {
    expect(formatCredential(' M.D. ')).toBe('M.D.')
  })
  it('formats dates without timezone drift', () => {
    expect(formatDate('2006-05-23')).toBe('May 23, 2006')
    expect(formatDate('2006-05-23T00:00:00')).toBe('May 23, 2006')
    expect(formatDate(null)).toBe('')
  })
  it('builds address lines, skipping empty parts', () => {
    expect(formatAddress({ line1: '1 MAIN ST', city: 'ATLANTA', state: 'GA', postalCode: '303421234' })).toEqual([
      '1 Main St',
      'Atlanta, GA 30342-1234',
    ])
    expect(formatAddress({})).toEqual([])
  })
  it('encodes map links', () => {
    expect(mapLink(['1 Main St', 'Atlanta, GA'])).toContain('1%20Main%20St%2C%20Atlanta%2C%20GA')
  })
})

describe('realDate', () => {
  it('drops a missing or placeholder date so the load date can take over', () => {
    expect(realDate('0001-01-01')).toBeNull()
    expect(realDate(null)).toBeNull()
    expect(realDate('2026-10-04')).toBe('2026-10-04')
  })
})
