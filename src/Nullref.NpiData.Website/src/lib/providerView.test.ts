import { describe, expect, it } from 'vitest'
import type { Provider } from './api'
import { providerView } from './providerView'

const person = {
  npi: '1508836339',
  displayName: 'FERRONI, BRYAN R',
  entityType: 'Individual',
  isActive: true,
  firstName: 'BRYAN',
  middleName: 'R',
  lastName: 'FERRONI',
  nameSuffix: 'III',
  credential: 'M.D.',
  sex: 'Male',
  primaryTaxonomy: 'Family Medicine',
  primaryTaxonomyCode: '207Q00000X',
  practiceAddressLine1: '1 MAIN ST',
  practiceCity: 'ATLANTA',
  practiceState: 'GA',
  practicePostalCode: '303421234',
  practicePhone: '4045551212',
  practiceCountryCode: 'US',
  mailingAddressLine1: 'PO BOX 1',
  mailingCity: 'ATLANTA',
  mailingState: 'GA',
  mailingPostalCode: '30301',
  otherFirstName: 'BRYAN',
  otherLastName: 'OLD',
  otherNameType: 'FormerName',
  enumerationDate: '2006-05-23',
  lastUpdateDate: '2024-01-02',
  certificationDate: '2023-04-05',
  taxonomies: [
    {
      slot: 1,
      taxonomyCode: '207Q00000X',
      isPrimary: true,
      licenseStateCode: 'GA',
      licenseNumber: 'A1',
      displayName: 'Family Medicine',
      grouping: 'Allopathic & Osteopathic Physicians',
      classification: 'Family Medicine',
    },
    { slot: 2, taxonomyCode: '207R00000X', isPrimary: false, displayName: 'Internal Medicine' },
  ],
} as unknown as Provider

describe('providerView', () => {
  const now = new Date(2026, 9, 3)
  it('builds the hero name from parts, keeping a generational suffix upper case', () => {
    const v = providerView(person, now)
    expect(v.name).toBe('Bryan R Ferroni III')
    expect(v.credential).toBe('M.D.')
    expect(v.initials).toBe('BF')
  })
  it('shows every stored identity field that has a value', () => {
    const labels = providerView(person, now).identity.map((r) => r.label)
    expect(labels).toEqual(
      expect.arrayContaining([
        'Entity type',
        'First name',
        'Middle name',
        'Last name',
        'Name suffix',
        'Credential',
        'Sex',
        'NPI',
        'Primary specialty',
        'Primary taxonomy code',
      ]),
    )
  })
  it('formats both addresses and the phone', () => {
    const v = providerView(person, now)
    expect(v.practice.lines).toEqual(['1 Main St', 'Atlanta, GA 30342-1234'])
    expect(v.practice.phone).toBe('(404) 555-1212')
    expect(v.mailing.lines).toEqual(['Po Box 1', 'Atlanta, GA 30301'])
  })
  it('lists taxonomies with licenses, and the licensed states', () => {
    const v = providerView(person, now)
    expect(v.taxonomies).toHaveLength(2)
    expect(v.taxonomies[0]).toMatchObject({
      isPrimary: true,
      licenseState: 'GA',
      licenseNumber: 'A1',
    })
    expect(v.licensedStates).toEqual(['GA'])
    expect(v.facts.find((f) => f.label === 'Licenses on file')?.value).toBe('1')
    expect(v.facts.find((f) => f.label === 'Specialties on file')?.value).toBe('2')
  })
  it('orders the history by date and counts the years with an NPI', () => {
    const v = providerView(person, now)
    expect(v.timeline.map((e) => e.label)).toEqual([
      'NPI issued',
      'Last certified',
      'Record updated',
    ])
    expect(v.facts[0]).toMatchObject({ value: '20', unit: 'years' })
  })
  it('puts the other name under its type, and leaves the official out for a person', () => {
    const v = providerView(person, now)
    expect(v.otherNames).toEqual([{ label: 'Former name', value: 'Bryan Old' }])
    expect(v.official).toEqual([])
  })
  it('shows an organisation with its authorized official and a deactivation note', () => {
    const org = {
      npi: '1003000126',
      displayName: 'ACME CLINIC',
      entityType: 'Organization',
      organizationName: 'ACME CLINIC',
      isActive: false,
      deactivationDate: '2021-03-03',
      authorizedOfficialFirstName: 'JANE',
      authorizedOfficialLastName: 'DOE',
      authorizedOfficialTitle: 'CEO',
      authorizedOfficialPhone: '4045550000',
      taxonomies: [],
    } as unknown as Provider
    const v = providerView(org, now)
    expect(v.isOrg).toBe(true)
    expect(v.name).toBe('Acme Clinic')
    expect(v.credential).toBe('')
    expect(v.official.map((r) => r.value)).toEqual(['Jane Doe', 'Ceo', '(404) 555-0000'])
    expect(v.statusNote).toBe('Deactivated Mar 3, 2021')
  })
  it('adds a foreign country code to the address', () => {
    const v = providerView({ ...person, practiceCountryCode: 'MX' } as unknown as Provider, now)
    expect(v.practice.lines[v.practice.lines.length - 1]).toBe('MX')
  })
})
