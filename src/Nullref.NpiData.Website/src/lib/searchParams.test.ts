import { describe, expect, it } from 'vitest'
import {
  EMPTY_SEARCH, activeFilters, clearedFilters, hasAnyFilter, hasCriterion, parseSearchParams, serializeSearchParams, toApiQuery,
  withFilters, withPage, withPageSize, withSort,
} from './searchParams'
import type { SearchState } from './searchParams'
import { withoutSignals } from './searchParams'

const full: SearchState = {
  search: 'smith', lastName: 'SMITH', firstName: 'JANE', organizationName: 'Clinic',
  includeOtherNames: true, includeSecondaryLocations: true, endpointTypeFilter: ['DIRECT', 'FHIR'], entityTypeFilter: ['Individual'], credentialFilter: ['MD', 'DO'],
  sexFilter: ['Female'], stateFilter: ['GA', 'FL'], city: 'Atlanta', postalCode: '30301', nearPostalCode: '30303', radiusMiles: '50',
  addressType: 'Any', phone: '4045551212', taxonomyFilter: ['207Q00000X'], primaryTaxonomyOnly: true,
  licenseStateCode: 'GA', licenseNumber: 'A1', authorizedOfficialLastName: 'Jones',
  status: 'All', exclusionStatus: 'ExcludedOnly', enumerationDateFrom: '2001-01-01', enumerationDateTo: '2020-12-31',
  graduationYearFrom: '1990', graduationYearTo: '2010', medicalSchool: 'Emory', groupPacId: '2222222222',
  facilityCcnFilter: ['110001', '15A001'], countyFipsFilter: ['13121', '48201'], offersTelehealth: true, acceptsMedicareAssignment: true, medicareEnrolled: true, medicareOptedOut: true, isOpioidTreatmentProgram: true, inUnderservedCounty: true, canOrderAndRefer: true, prescribesInPartD: true, performsHcpcsFilter: ['27447', '99214'], reassignsToNpi: '1234567893', medicareSpecialtyFilter: ['14-08', '65'], inShortageCountyFilter: ['PrimaryCare', 'Dental'],
  minLicenseStateCount: '3', outOfStateLicenseWithinDays: '90', minBillingOrganizationCount: '2', maxGroupSize: '10', minMedicareVolumePercentile: '75', practiceAddressChangedWithinDays: '30',
  lastUpdateDateFrom: '2021-01-01', lastUpdateDateTo: '2022-01-01', pageNumber: 3, pageSize: 50,
  order: 'LastName,Desc',
}

describe('searchParams', () => {
  it('parse(serialize(x)) round-trips every dimension', () => {
    expect(parseSearchParams(serializeSearchParams(full))).toEqual(full)
  })

  it('an empty search serializes to an empty query string', () => {
    expect(serializeSearchParams(EMPTY_SEARCH).toString()).toBe('')
    expect(parseSearchParams(new URLSearchParams())).toEqual(EMPTY_SEARCH)
  })

  it('lists are repeated keys', () => {
    const q = serializeSearchParams({ ...EMPTY_SEARCH, stateFilter: ['GA', 'FL'] })
    expect(q.getAll('stateFilter')).toEqual(['GA', 'FL'])
  })

  it('ignores junk values and falls back to defaults', () => {
    const s = parseSearchParams(
      new URLSearchParams('status=Nope&addressType=x&pageNumber=-4&pageSize=7&entityTypeFilter=Alien&stateFilter=ga'),
    )
    expect(s.status).toBe('Active')
    expect(s.addressType).toBe('PracticeLocation')
    expect(s.pageNumber).toBe(1)
    expect(s.pageSize).toBe(25)
    expect(s.entityTypeFilter).toEqual([])
    expect(s.stateFilter).toEqual(['GA'])
  })

  it('the exclusion filter defaults to Any, is omitted then, and ignores junk', () => {
    expect(serializeSearchParams(EMPTY_SEARCH).has('exclusionStatus')).toBe(false)
    expect(parseSearchParams(new URLSearchParams('exclusionStatus=Nope')).exclusionStatus).toBe('Any')
    expect(serializeSearchParams({ ...EMPTY_SEARCH, exclusionStatus: 'NotExcluded' }).get('exclusionStatus')).toBe('NotExcluded')
    expect(hasAnyFilter({ ...EMPTY_SEARCH, exclusionStatus: 'ExcludedOnly' })).toBe(true)
  })

  it('the HCPCS filter is a repeated, upper-cased key and a chip', () => {
    const state = parseSearchParams(new URLSearchParams('performsHcpcsFilter=27447&performsHcpcsFilter=g0439'))
    expect(state.performsHcpcsFilter).toEqual(['27447', 'G0439'])
    expect(serializeSearchParams(state).getAll('performsHcpcsFilter')).toEqual(['27447', 'G0439'])
    expect(hasAnyFilter(state)).toBe(true)
  })

  it('toApiQuery always sends the fields the API marks required', () => {
    const q = toApiQuery({ ...EMPTY_SEARCH, lastName: 'x' })
    for (const k of ['addressType', 'primaryTaxonomyOnly', 'status', 'includeOtherNames', 'pageNumber', 'pageSize']) {
      expect(q.has(k)).toBe(true)
    }
    expect(q.get('includeOtherNames')).toBe('false')
  })

  it('includeSecondaryLocations defaults to false, is written only when true, and is always sent to the API', () => {
    expect(EMPTY_SEARCH.includeSecondaryLocations).toBe(false)
    expect(serializeSearchParams(EMPTY_SEARCH).has('includeSecondaryLocations')).toBe(false)
    expect(serializeSearchParams({ ...EMPTY_SEARCH, includeSecondaryLocations: true }).get('includeSecondaryLocations')).toBe('true')
    expect(hasAnyFilter({ ...EMPTY_SEARCH, includeSecondaryLocations: true })).toBe(true)
    expect(toApiQuery(EMPTY_SEARCH).get('includeSecondaryLocations')).toBe('false')
  })

  it('endpointTypeFilter keeps only the known types, upper-cased', () => {
    const parsed = parseSearchParams(new URLSearchParams('endpointTypeFilter=fhir&endpointTypeFilter=bogus&endpointTypeFilter=DIRECT'))
    expect(parsed.endpointTypeFilter).toEqual(['FHIR', 'DIRECT'])
    expect(hasCriterion(parsed)).toBe(true)
  })

  it('hasCriterion ignores status, paging, order and the option toggles', () => {
    expect(hasCriterion(EMPTY_SEARCH)).toBe(false)
    expect(hasCriterion({ ...EMPTY_SEARCH, status: 'All', pageNumber: 4, order: 'LastName,Asc', includeOtherNames: true })).toBe(false)
    expect(hasCriterion({ ...EMPTY_SEARCH, stateFilter: ['TX'] })).toBe(true)
    expect(hasCriterion({ ...EMPTY_SEARCH, search: '1234567893' })).toBe(true)
  })

  it('hasAnyFilter counts status, address type and the option toggles too, but not paging or sort', () => {
    expect(hasAnyFilter(EMPTY_SEARCH)).toBe(false)
    expect(hasAnyFilter({ ...EMPTY_SEARCH, pageNumber: 4, pageSize: 50, order: 'LastName,Asc' })).toBe(false)
    expect(hasAnyFilter({ ...EMPTY_SEARCH, status: 'All' })).toBe(true)
    expect(hasAnyFilter({ ...EMPTY_SEARCH, addressType: 'Mailing' })).toBe(true)
    expect(hasAnyFilter({ ...EMPTY_SEARCH, includeOtherNames: true })).toBe(true)
    expect(hasAnyFilter({ ...EMPTY_SEARCH, primaryTaxonomyOnly: true })).toBe(true)
    expect(hasAnyFilter({ ...EMPTY_SEARCH, city: 'Macon' })).toBe(true)
  })

  it('clearedFilters removes every filter, keeps page size and sort, and goes back to page 1', () => {
    const cleared = clearedFilters(full)
    expect(cleared).toEqual({ ...EMPTY_SEARCH, pageSize: 50, order: 'LastName,Desc' })
    expect(serializeSearchParams(cleared).toString()).toBe('order=LastName%2CDesc&pageSize=50')
    expect(serializeSearchParams(clearedFilters(EMPTY_SEARCH)).toString()).toBe('')
  })

  it('changing a filter, page size or sort resets to page 1; paging does not', () => {
    const s = { ...full, pageNumber: 5 }
    expect(withFilters(s, { city: 'Macon' }).pageNumber).toBe(1)
    expect(withPageSize(s, 100).pageNumber).toBe(1)
    expect(withSort(s, 'FirstName').pageNumber).toBe(1)
    expect(withPage(s, 6).pageNumber).toBe(6)
  })

  it('withSort toggles direction on the same field', () => {
    const a = withSort(EMPTY_SEARCH, 'LastName')
    expect(a.order).toBe('LastName,Asc')
    expect(withSort(a, 'LastName').order).toBe('LastName,Desc')
    expect(withSort(a, 'PracticeCity').order).toBe('PracticeCity,Asc')
  })

  it('activeFilters gives one chip per value and removing it clears just that value', () => {
    const s = { ...EMPTY_SEARCH, stateFilter: ['GA', 'FL'], city: 'Macon', status: 'All' as const }
    const chips = activeFilters(s)
    expect(chips).toHaveLength(4)
    const ga = chips.find((c) => c.label === 'State: GA')!
    expect(withFilters(s, ga.remove).stateFilter).toEqual(['FL'])
    expect(withFilters(s, chips.find((c) => c.key === 'status')!.remove).status).toBe('Active')
  })

  it('clinician filters: lists are repeated keys, flags are written only when true, CCNs are upper cased', () => {
    const q = serializeSearchParams({ ...EMPTY_SEARCH, facilityCcnFilter: ['110001', '15A001'], offersTelehealth: true })
    expect(q.getAll('facilityCcnFilter')).toEqual(['110001', '15A001'])
    expect(q.get('offersTelehealth')).toBe('true')
    expect(q.has('acceptsMedicareAssignment')).toBe(false)
    expect(parseSearchParams(new URLSearchParams('facilityCcnFilter=15a001&offersTelehealth=nope')).facilityCcnFilter).toEqual(['15A001'])
    expect(parseSearchParams(new URLSearchParams('offersTelehealth=nope')).offersTelehealth).toBe(false)
  })

  it('clinician filters count as criteria and as removable chips', () => {
    const s = { ...EMPTY_SEARCH, medicalSchool: 'Emory', graduationYearFrom: '1990', facilityCcnFilter: ['110001'], acceptsMedicareAssignment: true }
    expect(hasCriterion(s)).toBe(true)
    expect(hasAnyFilter({ ...EMPTY_SEARCH, offersTelehealth: true })).toBe(true)
    const labels = activeFilters(s).map((c) => c.label)
    expect(labels).toEqual(expect.arrayContaining(['Medical school: Emory', 'Graduated from: 1990', 'Facility: 110001', 'Accepts Medicare assignment']))
    const chip = activeFilters(s).find((c) => c.key === 'acceptsMedicareAssignment')!
    expect(withFilters(s, chip.remove).acceptsMedicareAssignment).toBe(false)
    expect(clearedFilters(s).facilityCcnFilter).toEqual([])
  })

  it('keeps only five digit county codes, de-duplicated and capped at 20', () => {
    const q = new URLSearchParams('countyFipsFilter=13121&countyFipsFilter=1312&countyFipsFilter=13121&countyFipsFilter=abcde')
    expect(parseSearchParams(q).countyFipsFilter).toEqual(['13121'])
    const many = new URLSearchParams()
    for (let i = 0; i < 25; i++) many.append('countyFipsFilter', String(10000 + i))
    expect(parseSearchParams(many).countyFipsFilter).toHaveLength(20)
  })

  it('writes county codes as repeated keys and shows a removable chip', () => {
    const s = { ...EMPTY_SEARCH, countyFipsFilter: ['13121'] }
    expect(serializeSearchParams(s).getAll('countyFipsFilter')).toEqual(['13121'])
    expect(activeFilters(s).map((c) => c.label)).toContain('County FIPS: 13121')
    expect(clearedFilters(s).countyFipsFilter).toEqual([])
  })

  it('PPEF filters: specialty codes are repeated, upper-cased, de-duplicated and capped; the organization NPI needs ten digits', () => {
    const q = new URLSearchParams('medicareSpecialtyFilter=14-08&medicareSpecialtyFilter=14-08&medicareSpecialtyFilter=c5&medicareSpecialtyFilter=bad%20code&reassignsToNpi=1234567893')
    const state = parseSearchParams(q)
    expect(state.medicareSpecialtyFilter).toEqual(['14-08', 'C5'])
    expect(state.reassignsToNpi).toBe('1234567893')
    expect(parseSearchParams(new URLSearchParams('reassignsToNpi=12345')).reassignsToNpi).toBe('')
    const many = new URLSearchParams()
    for (let i = 0; i < 25; i++) many.append('medicareSpecialtyFilter', `14-${String(i).padStart(2, '0')}`)
    expect(parseSearchParams(many).medicareSpecialtyFilter).toHaveLength(20)
    const api = toApiQuery(state)
    expect(api.getAll('medicareSpecialtyFilter')).toEqual(['14-08', 'C5'])
    expect(api.get('reassignsToNpi')).toBe('1234567893')
    const labels = activeFilters(state).map((c) => c.label)
    expect(labels).toContain('Medicare specialty 14-08, C5')
    expect(labels).toContain('Bills Medicare through NPI: 1234567893')
    expect(hasAnyFilter(state)).toBe(true)
  })

  it('toApiQuery carries the clinician filters under the API names', () => {
    const q = toApiQuery({ ...EMPTY_SEARCH, graduationYearTo: '2000', groupPacId: '123', offersTelehealth: true })
    expect(q.get('graduationYearTo')).toBe('2000')
    expect(q.get('groupPacId')).toBe('123')
    expect(q.get('offersTelehealth')).toBe('true')
  })

  it('distance search: the radius only counts with a ZIP, and the chip removes both', () => {
    expect(parseSearchParams(new URLSearchParams('radiusMiles=50')).radiusMiles).toBe('')
    expect(parseSearchParams(new URLSearchParams('nearPostalCode=30303&radiusMiles=abc')).radiusMiles).toBe('')
    const s = parseSearchParams(new URLSearchParams('nearPostalCode=30303&radiusMiles=50'))
    expect(s.radiusMiles).toBe('50')
    expect(hasCriterion(s)).toBe(true)
    expect(toApiQuery(s).get('nearPostalCode')).toBe('30303')
    expect(toApiQuery(s).get('radiusMiles')).toBe('50')
    const chip = activeFilters(s).find((c) => c.key === 'nearPostalCode')!
    expect(chip.label).toBe('Within 50 miles of 30303')
    const removed = withFilters(s, chip.remove)
    expect(removed.nearPostalCode).toBe('')
    expect(removed.radiusMiles).toBe('')
    expect(withFilters(s, { nearPostalCode: '' }).radiusMiles).toBe('')
    expect(activeFilters({ ...EMPTY_SEARCH, nearPostalCode: '30303' })[0].label).toBe('Within 25 miles of 30303')
  })

  it('shortage filter: known disciplines only, repeated keys, one chip each', () => {
    const s = parseSearchParams(
      new URLSearchParams('inShortageCountyFilter=Dental&inShortageCountyFilter=Bogus&inShortageCountyFilter=PrimaryCare'),
    )
    expect(s.inShortageCountyFilter).toEqual(['Dental', 'PrimaryCare'])
    expect(hasCriterion(s)).toBe(true)
    expect(toApiQuery(s).getAll('inShortageCountyFilter')).toEqual(['Dental', 'PrimaryCare'])
    const chips = activeFilters(s).filter((c) => c.key.startsWith('inShortageCountyFilter'))
    expect(chips.map((c) => c.label)).toEqual([
      'County with a dental health shortage designation',
      'County with a primary care shortage designation',
    ])
    expect(withFilters(s, chips[0].remove).inShortageCountyFilter).toEqual(['PrimaryCare'])
  })

  it('withoutSignals drops the six recruiter filters and keeps the rest, and they show as chips when set', () => {
    const kept = withoutSignals(full)
    expect(kept.minLicenseStateCount).toBe('')
    expect(kept.practiceAddressChangedWithinDays).toBe('')
    expect(kept.lastName).toBe('SMITH')
    const labels = activeFilters(full).map((c) => c.label)
    expect(labels).toContain('Licensed in 3 or more states')
    expect(labels).toContain('Medicare volume at or above the 75th percentile of its specialty and state')
    expect(hasCriterion({ ...EMPTY_SEARCH, maxGroupSize: '1' })).toBe(true)
  })
})
