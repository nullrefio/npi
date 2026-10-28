import { describe, expect, it } from 'vitest'
import type { Organization } from './api'
import {
  EMPTY_LEADERBOARD,
  ORGANIZATION_LIMIT_TEXT,
  organizationView,
  parseLeaderboardParams,
  serializeLeaderboardParams,
} from './organization'

const org: Organization = {
  npi: '1000000001',
  name: 'ACME PRIMARY CARE',
  city: 'ATLANTA',
  state: 'GA',
  clinicianCount: 42,
  specialtyCount: 2,
  stateCount: 1,
  specialties: [
    { code: '207Q00000X', label: 'Family Medicine', count: 30 },
    { code: '208D00000X', label: 'General Practice', count: 12 },
  ],
  credentials: [{ code: 'MD', label: 'MD', count: 42 }],
  states: [{ code: 'GA', label: 'GA', count: 42 }],
  zips: [{ zip5: '30301', latitude: 33.75, longitude: -84.39, count: 42 }],
  hospitals: [{ ccn: '110001', name: 'PEACHTREE GENERAL', state: 'GA', clinicianCount: 20 }],
  enrollment: null,
  computedAt: '2026-10-01T00:00:00Z',
}

describe('organizationView', () => {
  it('builds the tiles, charts and tables from one record', () => {
    const v = organizationView(org)
    expect(v.name).toBe('Acme Primary Care')
    expect(v.tiles[0]).toEqual({ value: '42', label: 'clinicians bill Medicare through this organization' })
    expect(v.specialtyTable.rows).toEqual([['Family Medicine', 30], ['General Practice', 12]])
    expect(v.hospitals[0].href).toBe('/facility/110001')
    expect(v.zipPoints[0]).toMatchObject({ id: '30301', count: 42 })
    expect(v.specialtySummary).toContain('Family Medicine is the largest specialty')
  })

  it('says one clinician in the singular and never claims employment', () => {
    const v = organizationView({ ...org, clinicianCount: 1, specialtyCount: 1 })
    expect(v.tiles[0].label).toBe('clinician bills Medicare through this organization')
    expect(v.description).toContain(ORGANIZATION_LIMIT_TEXT)
    expect(`${v.title} ${v.description}`).not.toMatch(/employ(s|ed) by|works for/i)
  })

  it('copes with no specialties, hospitals or ZIPs', () => {
    const v = organizationView({ ...org, specialties: [], credentials: [], hospitals: [], zips: [] })
    expect(v.specialtySummary).toBe('No specialties.')
    expect(v.hospitalSummary).toBe('No affiliated hospitals.')
    expect(v.zipPoints).toEqual([])
  })
})

describe('leaderboard params', () => {
  it('round-trips and drops what is malformed', () => {
    const s = parseLeaderboardParams(new URLSearchParams('taxonomyCode=207q00000x&state=ga&page=3'))
    expect(s).toEqual({ taxonomyCode: '207Q00000X', group: '', state: 'GA', page: 3 })
    expect(serializeLeaderboardParams(s).toString()).toBe('taxonomyCode=207Q00000X&state=GA&page=3')
    expect(parseLeaderboardParams(new URLSearchParams('taxonomyCode=x&state=zz9&page=-1'))).toEqual(EMPTY_LEADERBOARD)
  })

  it('lets a code win over a group (the API takes one)', () => {
    const s = parseLeaderboardParams(new URLSearchParams('taxonomyCode=207Q00000X&group=Dentistry'))
    expect(s.group).toBe('')
  })
})
