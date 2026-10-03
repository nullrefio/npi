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
})
