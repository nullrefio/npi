import { describe, expect, it } from 'vitest'
import type { Provider } from './api'
import { buildProviderPdf, pdfSafe } from './providerPdf'

const person = {
  npi: '1508836339',
  displayName: 'FERRONI, BRYAN R',
  entityType: 'Individual',
  isActive: true,
  firstName: 'BRYAN',
  lastName: 'FERRONI',
  credential: 'M.D.',
  sex: 'Male',
  primaryTaxonomy: 'Family Medicine',
  primaryTaxonomyCode: '207Q00000X',
  practiceAddressLine1: '1 MAIN ST',
  practiceCity: 'ATLANTA',
  practiceState: 'GA',
  practicePostalCode: '303421234',
  practicePhone: '4045551212',
  enumerationDate: '2006-05-23',
  lastUpdateDate: '2024-01-02',
  taxonomies: [
    {
      slot: 1,
      taxonomyCode: '207Q00000X',
      isPrimary: true,
      licenseStateCode: 'GA',
      licenseNumber: 'A1',
      displayName: 'Family Medicine',
    },
  ],
} as unknown as Provider

describe('provider PDF', () => {
  it('builds a valid single-page PDF for a normal provider', async () => {
    const doc = await buildProviderPdf(person, {
      now: new Date(2026, 9, 3),
      dataAsOf: '2026-10-03T12:00:00',
    })
    expect(doc.getNumberOfPages()).toBe(1)
    const bytes = new Uint8Array(doc.output('arraybuffer'))
    expect(String.fromCharCode(...bytes.slice(0, 5))).toBe('%PDF-')
    expect(bytes.length).toBeGreaterThan(2000)
  })
  it('spills a provider with many specialties onto more pages without throwing', async () => {
    const many = {
      ...person,
      taxonomies: Array.from({ length: 15 }, (_, i) => ({
        slot: i + 1,
        taxonomyCode: `207Q0000${i}X`,
        isPrimary: i === 0,
        licenseStateCode: 'GA',
        licenseNumber: `LIC-${i}`,
        displayName: `A fairly long specialty display name number ${i} that has to wrap onto a second line in the table`,
        grouping: 'Allopathic & Osteopathic Physicians',
        classification: 'Family Medicine',
        specialization: 'Geriatric Medicine',
      })),
    } as unknown as Provider
    const doc = await buildProviderPdf(many, { now: new Date(2026, 9, 3) })
    expect(doc.getNumberOfPages()).toBeGreaterThanOrEqual(2)
  })
  it('copes with an organisation that is deactivated and has almost nothing else', async () => {
    const bare = {
      npi: '1003000126',
      displayName: '',
      entityType: 'Organization',
      isActive: false,
      deactivationDate: '2021-03-03',
      taxonomies: [],
    } as unknown as Provider
    const doc = await buildProviderPdf(bare, { now: new Date(2026, 9, 3) })
    expect(doc.getNumberOfPages()).toBe(1)
  })
  it('turns characters the built-in fonts cannot draw into plain ones', () => {
    expect(pdfSafe('José – “Dr” ☃')).toBe('Jose - "Dr" ?')
  })
})
