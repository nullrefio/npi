import { describe, expect, it } from 'vitest'
import { EMPTY_SEARCH, parseSearchParams, serializeSearchParams } from './searchParams'
import { SEARCH_PRESETS, hasMovedHistory, isPresetApplied, isoDaysBefore, togglePreset } from './searchPresets'

const NOW = new Date(Date.UTC(2026, 9, 29))

describe('searchPresets', () => {
  it('names describe the filter, never a person', () => {
    for (const p of SEARCH_PRESETS) expect(p.name).not.toMatch(/ready|likely|looking|available|poach|target/i)
  })

  it('the late career preset uses the current year minus 30, and the early one minus 5', () => {
    const late = SEARCH_PRESETS.find((p) => p.id === 'small-group-graduated-30')!
    const early = SEARCH_PRESETS.find((p) => p.id === 'graduated-5')!
    expect(late.apply(NOW)).toEqual({ maxGroupSize: '2', graduationYearTo: '1996' })
    expect(early.apply(NOW)).toEqual({ graduationYearFrom: '2021' })
  })

  it('new NPI registrations starts 90 days back', () => {
    const p = SEARCH_PRESETS.find((x) => x.id === 'npi-90')!
    expect(p.apply(NOW)).toEqual({ enumerationDateFrom: '2026-07-31' })
    expect(isoDaysBefore(NOW, 0)).toBe('2026-10-29')
  })

  it.each(SEARCH_PRESETS.map((p) => [p.id, p] as const))('%s round-trips through the URL', (_id, preset) => {
    const state = { ...EMPTY_SEARCH, ...preset.apply(NOW) }
    const back = parseSearchParams(serializeSearchParams(state))
    expect(back).toEqual(state)
    expect(isPresetApplied(back, preset, NOW)).toBe(true)
  })

  it('keeps the specialty and location the user chose, and a second click takes it off', () => {
    const base = { ...EMPTY_SEARCH, stateFilter: ['TX'], taxonomyFilter: ['207Q00000X'] }
    const p = SEARCH_PRESETS[0]
    const on = { ...base, ...togglePreset(base, p, NOW) }
    expect(on.stateFilter).toEqual(['TX'])
    expect(on.minLicenseStateCount).toBe('3')
    const off = { ...on, ...togglePreset(on, p, NOW) }
    expect(off).toEqual(base)
  })

  it('a hand edited URL cannot carry a value the API would refuse', () => {
    const state = parseSearchParams(new URLSearchParams('minLicenseStateCount=99&outOfStateLicenseWithinDays=45&minMedicareVolumePercentile=80&maxGroupSize=0&practiceAddressChangedWithinDays=365&minBillingOrganizationCount=3'))
    expect(state.minLicenseStateCount).toBe('')
    expect(state.outOfStateLicenseWithinDays).toBe('')
    expect(state.minMedicareVolumePercentile).toBe('')
    expect(state.maxGroupSize).toBe('')
    expect(state.practiceAddressChangedWithinDays).toBe('')
    expect(state.minBillingOrganizationCount).toBe('3')
  })

  it('recently moved waits for 90 days of history', () => {
    expect(hasMovedHistory(null, NOW)).toBe(false)
    expect(hasMovedHistory('2026-09-01', NOW)).toBe(false)
    expect(hasMovedHistory('2026-07-31', NOW)).toBe(true)
  })
})
