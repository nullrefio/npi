import { describe, expect, it } from 'vitest'
import { ignoredMedicareSpecialties, parseMedicareSpecialties } from './medicareSpecialty'

describe('parseMedicareSpecialties', () => {
  it('splits on commas, spaces and semicolons, upper-cases and drops repeats', () => {
    expect(parseMedicareSpecialties('14-08, 14-08;08 c1')).toEqual(['14-08', '08', 'C1'])
  })
  it('ignores pieces that are not codes and caps the list at 20', () => {
    expect(parseMedicareSpecialties('ok !!! way-too-long-code')).toEqual(['OK'])
    const many = Array.from({ length: 25 }, (_, i) => `A${i}`).join(' ')
    expect(parseMedicareSpecialties(many)).toHaveLength(20)
  })
  it('names what it does not use', () => {
    expect(ignoredMedicareSpecialties('14-08 !!! way-too-long-code')).toEqual(['!!!', 'way-too-long-code'])
    const many = Array.from({ length: 22 }, (_, i) => `A${i}`).join(' ')
    expect(ignoredMedicareSpecialties(many)).toEqual(['A20', 'A21'])
  })
})
