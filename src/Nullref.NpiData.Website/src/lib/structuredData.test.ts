import { describe, expect, it } from 'vitest'
import type { Provider } from './api'
import { providerJsonLd } from './structuredData'

const base = { npi: '1508836339', isActive: true } as Provider

describe('providerJsonLd', () => {
  it('uses Physician for individuals and leaves out missing fields', () => {
    const ld = providerJsonLd({ ...base, entityType: 'Individual', displayName: 'FERRONI, BRYAN R' })
    expect(ld['@type']).toBe('Physician')
    expect(ld.name).toBe('Ferroni, Bryan R')
    expect(ld).not.toHaveProperty('address')
    expect(ld).not.toHaveProperty('telephone')
    expect(JSON.stringify(ld)).not.toContain('undefined')
  })
  it('uses MedicalOrganization for organizations and includes the address', () => {
    const ld = providerJsonLd({
      ...base, entityType: 'Organization', organizationName: 'ACME CLINIC', practiceCity: 'ATLANTA', practiceState: 'GA',
    })
    expect(ld['@type']).toBe('MedicalOrganization')
    expect(ld.address).toMatchObject({ addressLocality: 'Atlanta', addressRegion: 'GA' })
  })
  it('adds alumniOf, hospitalAffiliation and memberOf from the CMS sections, and nothing when they are absent', () => {
    const full = providerJsonLd({
      ...base, entityType: 'Individual', displayName: 'FERRONI, BRYAN R',
      training: { medicalSchool: 'EMORY UNIVERSITY' },
      facilities: [{ facilityName: 'PEACHTREE GENERAL HOSPITAL' }, { facilityName: null }],
      groups: [{ groupName: 'PEACHTREE FAMILY CARE' }],
    } as unknown as Provider)
    expect(full.alumniOf).toEqual({ '@type': 'EducationalOrganization', name: 'Emory University' })
    expect(full.hospitalAffiliation).toEqual([{ '@type': 'Hospital', name: 'Peachtree General Hospital' }])
    expect(full.memberOf).toEqual([{ '@type': 'Organization', name: 'Peachtree Family Care' }])
    const none = providerJsonLd({ ...base, entityType: 'Individual', displayName: 'FERRONI, BRYAN R' })
    for (const key of ['alumniOf', 'hospitalAffiliation', 'memberOf']) expect(none).not.toHaveProperty(key)
  })
  it('never adds the individual-only properties to an organisation', () => {
    const ld = providerJsonLd({ ...base, entityType: 'Organization', organizationName: 'ACME', groups: [{ groupName: 'X' }] } as unknown as Provider)
    expect(ld).not.toHaveProperty('memberOf')
  })
})
