/**
 * Search state lives in the URL. `parseSearchParams` and `serializeSearchParams` are the only two
 * places that know the query-string shape; names match the API's so a shared URL reads the same.
 * Defaults are omitted from the URL. Lists are repeated keys, as the API expects.
 */
export type AddressType = 'PracticeLocation' | 'Mailing' | 'Any'
export type StatusFilter = 'Active' | 'Deactivated' | 'All'
/** HHS-OIG and SAM.gov exclusion lists: no filter, only providers with an exclusion in effect, or none. */
export type ExclusionFilter = 'Any' | 'ExcludedOnly' | 'NotExcluded'
export type EntityType = 'Individual' | 'Organization'
export type Sex = 'Male' | 'Female' | 'NotSpecified' | 'Unknown'
/** HRSA shortage designation disciplines (the API's `HpsaDisciplineConstants`). */
export type Hpsa = 'PrimaryCare' | 'MentalHealth' | 'Dental'

/** The radii the filter offers; the API accepts 1 to 100 and defaults to 25. */
export const RADIUS_MILES = [5, 10, 25, 50, 100] as const
export const DEFAULT_RADIUS_MILES = 25

/**
 * Recruiter signal filters (executive release V6), shown only while the release switch is on. Each is a count or a window of days; the API
 * refuses values off these lists. They are strings in the state like the other numeric text filters, so a half typed value survives.
 */
export const SIGNAL_LICENSE_STATES = [2, 3, 4, 5] as const
export const SIGNAL_OUT_OF_STATE_DAYS = [30, 90, 180, 365] as const
export const SIGNAL_BILLING_ORGANIZATIONS = [2, 3, 4, 5] as const
export const SIGNAL_GROUP_SIZES = [1, 2, 5, 10, 50] as const
export const SIGNAL_VOLUME_PERCENTILES = [50, 75, 90] as const
export const SIGNAL_MOVED_DAYS = [30, 90, 180] as const
/** The recently moved filter waits until the change feed reaches back this many days (the API ignores it before). */
export const MOVED_MINIMUM_HISTORY_DAYS = 90

export const PAGE_SIZES = [25, 50, 100] as const
export const DEFAULT_PAGE_SIZE = 25
export const MAX_DEEP_PAGE_ITEMS = 10_000

export interface SearchState {
  search: string
  lastName: string
  firstName: string
  organizationName: string
  includeOtherNames: boolean
  /** Let the state, city, ZIP and distance filters also match the secondary practice locations NPPES lists (off by default: it makes ZIP and state searches much slower on the full database). */
  includeSecondaryLocations: boolean
  entityTypeFilter: EntityType[]
  credentialFilter: string[]
  sexFilter: Sex[]
  stateFilter: string[]
  city: string
  postalCode: string
  /** Distance search: miles from a ZIP's center to the practice ZIP's center. The radius only counts with a ZIP (empty = the API's default of 25). */
  nearPostalCode: string
  radiusMiles: string
  addressType: AddressType
  phone: string
  taxonomyFilter: string[]
  primaryTaxonomyOnly: boolean
  licenseStateCode: string
  licenseNumber: string
  authorizedOfficialLastName: string
  /** CMS clinician data: graduation year range (text so a half typed year survives), school, group, facilities, flags. */
  graduationYearFrom: string
  graduationYearTo: string
  medicalSchool: string
  groupPacId: string
  /** NPI of an organization (ten digits): providers who reassign their Medicare billing to it (PPEF). Billing, not employment. */
  reassignsToNpi: string
  /** Executive release V6, URL keys of the API's names; empty when not set. Only offered while the release switch is on. */
  minLicenseStateCount: string
  outOfStateLicenseWithinDays: string
  minBillingOrganizationCount: string
  maxGroupSize: string
  minMedicareVolumePercentile: string
  practiceAddressChangedWithinDays: string
  facilityCcnFilter: string[]
  /** County FIPS codes (five digits, at most 20): providers whose practice ZIP maps to one of them. URL-only, reached from the shortage map. */
  countyFipsFilter: string[]
  /** NPPES endpoint types: providers with an endpoint of one of them. */
  endpointTypeFilter: EndpointType[]
  /** HCPCS codes (five characters): providers with one of them among their ten most frequent Medicare services. */
  performsHcpcsFilter: string[]
  /** Medicare provider type codes such as `14-08` (at most 20): providers enrolled under one of them (PPEF). */
  medicareSpecialtyFilter: string[]
  inShortageCountyFilter: Hpsa[]
  offersTelehealth: boolean
  acceptsMedicareAssignment: boolean
  /** CMS Medicare enrollment files. Only `true` is sent: not being in a file is not a "no". */
  medicareEnrolled: boolean
  medicareOptedOut: boolean
  isOpioidTreatmentProgram: boolean
  /** Practice ZIP lies in a county with a HRSA medically underserved area designation. Only `true` is sent. */
  inUnderservedCounty: boolean
  canOrderAndRefer: boolean
  prescribesInPartD: boolean
  status: StatusFilter
  exclusionStatus: ExclusionFilter
  enumerationDateFrom: string
  enumerationDateTo: string
  lastUpdateDateFrom: string
  lastUpdateDateTo: string
  pageNumber: number
  pageSize: number
  order: string
}

export const EMPTY_SEARCH: SearchState = {
  search: '',
  lastName: '',
  firstName: '',
  organizationName: '',
  includeOtherNames: false,
  includeSecondaryLocations: false,
  entityTypeFilter: [],
  credentialFilter: [],
  sexFilter: [],
  stateFilter: [],
  city: '',
  postalCode: '',
  nearPostalCode: '',
  radiusMiles: '',
  addressType: 'PracticeLocation',
  phone: '',
  taxonomyFilter: [],
  primaryTaxonomyOnly: false,
  licenseStateCode: '',
  licenseNumber: '',
  authorizedOfficialLastName: '',
  graduationYearFrom: '',
  graduationYearTo: '',
  medicalSchool: '',
  groupPacId: '',
  reassignsToNpi: '',
  minLicenseStateCount: '',
  outOfStateLicenseWithinDays: '',
  minBillingOrganizationCount: '',
  maxGroupSize: '',
  minMedicareVolumePercentile: '',
  practiceAddressChangedWithinDays: '',
  facilityCcnFilter: [],
  countyFipsFilter: [],
  endpointTypeFilter: [],
  performsHcpcsFilter: [],
  medicareSpecialtyFilter: [],
  inShortageCountyFilter: [],
  offersTelehealth: false,
  acceptsMedicareAssignment: false,
  medicareEnrolled: false,
  medicareOptedOut: false,
  isOpioidTreatmentProgram: false,
  inUnderservedCounty: false,
  canOrderAndRefer: false,
  prescribesInPartD: false,
  status: 'Active',
  exclusionStatus: 'Any',
  enumerationDateFrom: '',
  enumerationDateTo: '',
  lastUpdateDateFrom: '',
  lastUpdateDateTo: '',
  pageNumber: 1,
  pageSize: DEFAULT_PAGE_SIZE,
  order: '',
}

const TEXT_KEYS = [
  'search',
  'lastName',
  'firstName',
  'organizationName',
  'city',
  'postalCode',
  'nearPostalCode',
  'radiusMiles',
  'phone',
  'licenseStateCode',
  'licenseNumber',
  'authorizedOfficialLastName',
  'graduationYearFrom',
  'graduationYearTo',
  'medicalSchool',
  'groupPacId',
  'reassignsToNpi',
  'minLicenseStateCount',
  'outOfStateLicenseWithinDays',
  'minBillingOrganizationCount',
  'maxGroupSize',
  'minMedicareVolumePercentile',
  'practiceAddressChangedWithinDays',
  'enumerationDateFrom',
  'enumerationDateTo',
  'lastUpdateDateFrom',
  'lastUpdateDateTo',
  'order',
] as const satisfies readonly (keyof SearchState)[]

/** The API accepts at most 20 county codes. */
export const MAX_COUNTY_FIPS = 20

/** The API accepts at most 20 Medicare specialty codes. */
export const MAX_MEDICARE_SPECIALTIES = 20

const LIST_KEYS = [
  'entityTypeFilter',
  'credentialFilter',
  'sexFilter',
  'stateFilter',
  'taxonomyFilter',
  'facilityCcnFilter',
  'countyFipsFilter',
  'endpointTypeFilter',
  'performsHcpcsFilter',
  'medicareSpecialtyFilter',
  'inShortageCountyFilter',
] as const satisfies readonly (keyof SearchState)[]

const BOOL_KEYS = [
  'includeOtherNames',
  'primaryTaxonomyOnly',
] as const satisfies readonly (keyof SearchState)[]

/** Yes/no filters that narrow the search, unlike BOOL_KEYS (options). Only `true` is sent: CMS publishes no "no". */
const FLAG_KEYS = [
  'offersTelehealth',
  'acceptsMedicareAssignment',
  'medicareEnrolled',
  'medicareOptedOut',
  'isOpioidTreatmentProgram',
  'inUnderservedCounty',
  'canOrderAndRefer',
  'prescribesInPartD',
] as const satisfies readonly (keyof SearchState)[]

const ADDRESS_TYPES: AddressType[] = ['PracticeLocation', 'Mailing', 'Any']
const STATUSES: StatusFilter[] = ['Active', 'Deactivated', 'All']
const EXCLUSION_STATUSES: ExclusionFilter[] = ['Any', 'ExcludedOnly', 'NotExcluded']
export const ENDPOINT_TYPES = ['DIRECT', 'CONNECT', 'SOAP', 'FHIR', 'REST', 'OTHERS'] as const
export type EndpointType = (typeof ENDPOINT_TYPES)[number]
const ENTITY_TYPES: EntityType[] = ['Individual', 'Organization']
const SEXES: Sex[] = ['Male', 'Female', 'NotSpecified', 'Unknown']
export const HPSA_DISCIPLINES: { value: Hpsa; label: string }[] = [
  { value: 'PrimaryCare', label: 'Primary care' },
  { value: 'MentalHealth', label: 'Mental health' },
  { value: 'Dental', label: 'Dental health' },
]

function positiveInt(value: string | null, fallback: number): number {
  const n = Number.parseInt(value ?? '', 10)
  return Number.isFinite(n) && n >= 1 ? n : fallback
}

function oneOf<T extends string>(value: string | null, allowed: readonly T[], fallback: T): T {
  return allowed.find((a) => a === value) ?? fallback
}

function onlyAllowed<T extends string>(values: string[], allowed: readonly T[]): T[] {
  return values.filter((v): v is T => (allowed as readonly string[]).includes(v))
}

/** A whole number inside the API's range as text, else empty (a hand edited URL cannot send the API a 422 from here). */
function intInRange(value: string, lowest: number, highest: number): string {
  return /^\d{1,4}$/.test(value) && Number(value) >= lowest && Number(value) <= highest ? String(Number(value)) : ''
}

function intOneOf(value: string, allowed: readonly number[]): string {
  return /^\d{1,4}$/.test(value) && allowed.includes(Number(value)) ? String(Number(value)) : ''
}

export function parseSearchParams(params: URLSearchParams): SearchState {
  const state: SearchState = { ...EMPTY_SEARCH }
  const mutable = state as unknown as Record<string, unknown>
  for (const key of TEXT_KEYS) mutable[key] = (params.get(key) ?? '').trim()
  for (const key of LIST_KEYS) {
    mutable[key] = [
      ...new Set(
        params
          .getAll(key)
          .map((v) => v.trim())
          .filter(Boolean),
      ),
    ]
  }
  for (const key of BOOL_KEYS) mutable[key] = params.get(key) === 'true'
  for (const key of FLAG_KEYS) mutable[key] = params.get(key) === 'true'
  state.includeSecondaryLocations = params.get('includeSecondaryLocations') === 'true'
  state.endpointTypeFilter = onlyAllowed(
    state.endpointTypeFilter.map((t) => t.toUpperCase()),
    ENDPOINT_TYPES,
  )
  state.entityTypeFilter = onlyAllowed(state.entityTypeFilter, ENTITY_TYPES)
  state.sexFilter = onlyAllowed(state.sexFilter, SEXES)
  state.inShortageCountyFilter = onlyAllowed(
    state.inShortageCountyFilter,
    HPSA_DISCIPLINES.map((d) => d.value),
  )
  state.stateFilter = state.stateFilter.map((s) => s.toUpperCase())
  state.facilityCcnFilter = state.facilityCcnFilter.map((s) => s.toUpperCase())
  state.countyFipsFilter = [...new Set(state.countyFipsFilter.filter((c) => /^\d{5}$/.test(c)))].slice(
    0,
    MAX_COUNTY_FIPS,
  )
  state.performsHcpcsFilter = state.performsHcpcsFilter.map((s) => s.toUpperCase())
  state.medicareSpecialtyFilter = [
    ...new Set(state.medicareSpecialtyFilter.map((s) => s.toUpperCase()).filter((c) => /^[A-Z0-9-]{1,10}$/.test(c))),
  ].slice(0, MAX_MEDICARE_SPECIALTIES)
  if (!/^\d{10}$/.test(state.reassignsToNpi)) state.reassignsToNpi = ''
  state.minLicenseStateCount = intInRange(state.minLicenseStateCount, 2, 15)
  state.outOfStateLicenseWithinDays = intOneOf(state.outOfStateLicenseWithinDays, SIGNAL_OUT_OF_STATE_DAYS)
  state.minBillingOrganizationCount = intInRange(state.minBillingOrganizationCount, 2, 10)
  state.maxGroupSize = intInRange(state.maxGroupSize, 1, 1000)
  state.minMedicareVolumePercentile = intOneOf(state.minMedicareVolumePercentile, SIGNAL_VOLUME_PERCENTILES)
  state.practiceAddressChangedWithinDays = intOneOf(state.practiceAddressChangedWithinDays, SIGNAL_MOVED_DAYS)
  if (!state.nearPostalCode || !/^\d{1,3}$/.test(state.radiusMiles)) state.radiusMiles = ''
  state.addressType = oneOf(params.get('addressType'), ADDRESS_TYPES, 'PracticeLocation')
  state.status = oneOf(params.get('status'), STATUSES, 'Active')
  state.exclusionStatus = oneOf(params.get('exclusionStatus'), EXCLUSION_STATUSES, 'Any')
  state.pageNumber = positiveInt(params.get('pageNumber'), 1)
  state.pageSize = positiveInt(params.get('pageSize'), DEFAULT_PAGE_SIZE)
  if (!(PAGE_SIZES as readonly number[]).includes(state.pageSize))
    state.pageSize = DEFAULT_PAGE_SIZE
  return state
}

/** Only non-default values are written, so an empty search is an empty query string. */
export function serializeSearchParams(state: SearchState): URLSearchParams {
  const out = new URLSearchParams()
  for (const key of TEXT_KEYS) if (state[key]) out.set(key, state[key])
  for (const key of LIST_KEYS) for (const v of state[key]) out.append(key, v)
  for (const key of BOOL_KEYS) if (state[key]) out.set(key, 'true')
  for (const key of FLAG_KEYS) if (state[key]) out.set(key, 'true')
  if (state.includeSecondaryLocations) out.set('includeSecondaryLocations', 'true')
  if (state.addressType !== EMPTY_SEARCH.addressType) out.set('addressType', state.addressType)
  if (state.status !== EMPTY_SEARCH.status) out.set('status', state.status)
  if (state.exclusionStatus !== EMPTY_SEARCH.exclusionStatus)
    out.set('exclusionStatus', state.exclusionStatus)
  if (state.pageNumber > 1) out.set('pageNumber', String(state.pageNumber))
  if (state.pageSize !== DEFAULT_PAGE_SIZE) out.set('pageSize', String(state.pageSize))
  return out
}

/**
 * The API query string. The API documents addressType, primaryTaxonomyOnly, status,
 * includeOtherNames, pageNumber and pageSize as required, so they are always sent.
 */
export function toApiQuery(state: SearchState): URLSearchParams {
  const out = serializeSearchParams(state)
  out.set('addressType', state.addressType)
  out.set('primaryTaxonomyOnly', String(state.primaryTaxonomyOnly))
  out.set('includeOtherNames', String(state.includeOtherNames))
  out.set('includeSecondaryLocations', String(state.includeSecondaryLocations))
  out.set('status', state.status)
  out.set('pageNumber', String(state.pageNumber))
  out.set('pageSize', String(state.pageSize))
  return out
}

/**
 * True when a text or list filter narrows the search. Status, paging, sorting and the option toggles do not
 * count. Nothing is required: an empty search is valid and lists every active provider. The API uses this
 * same notion to decide that the total can be an estimate (see `ProviderService.Get`).
 */
export function hasCriterion(state: SearchState): boolean {
  return (
    TEXT_KEYS.some((k) => k !== 'order' && state[k] !== '') ||
    LIST_KEYS.some((k) => state[k].length > 0) ||
    FLAG_KEYS.some((k) => state[k])
  )
}

/**
 * True when anything differs from "everyone": a criterion, or a non-default status, address type or option
 * toggle. Drives the Clear all button, which is disabled when there is nothing to clear.
 */
export function hasAnyFilter(state: SearchState): boolean {
  return (
    hasCriterion(state) ||
    state.status !== EMPTY_SEARCH.status ||
    state.exclusionStatus !== EMPTY_SEARCH.exclusionStatus ||
    state.addressType !== EMPTY_SEARCH.addressType ||
    state.includeOtherNames ||
    state.includeSecondaryLocations ||
    state.primaryTaxonomyOnly
  )
}

/** The state without the six recruiter signal filters, for a page whose release switch is off (a shared URL may still carry them). */
export function withoutSignals(state: SearchState): SearchState {
  return {
    ...state,
    minLicenseStateCount: '',
    outOfStateLicenseWithinDays: '',
    minBillingOrganizationCount: '',
    maxGroupSize: '',
    minMedicareVolumePercentile: '',
    practiceAddressChangedWithinDays: '',
  }
}

/** Every filter removed, so the search lists everyone. Page size and sort order are kept; the page resets. */
export function clearedFilters(state: SearchState): SearchState {
  return { ...EMPTY_SEARCH, pageSize: state.pageSize, order: state.order }
}

/** Changing any filter goes back to page 1; paging and sorting do not. */
export function withFilters(state: SearchState, change: Partial<SearchState>): SearchState {
  const next = { ...state, ...change, pageNumber: 1 }
  if (!next.nearPostalCode) next.radiusMiles = ''
  return next
}

export function withPage(state: SearchState, pageNumber: number): SearchState {
  return { ...state, pageNumber }
}

export function withPageSize(state: SearchState, pageSize: number): SearchState {
  return { ...state, pageSize, pageNumber: 1 }
}

export function withSort(state: SearchState, field: string): SearchState {
  const [current, dir] = state.order.split('|')[0]?.split(',') ?? []
  const direction = current === field && dir === 'Asc' ? 'Desc' : 'Asc'
  return { ...state, order: `${field},${direction}`, pageNumber: 1 }
}

export function sortOf(state: SearchState): { field: string; direction: 'Asc' | 'Desc' } | null {
  const [field, dir] = state.order.split('|')[0]?.split(',') ?? []
  if (!field) return null
  return { field, direction: dir === 'Desc' ? 'Desc' : 'Asc' }
}

export interface ActiveFilter {
  key: string
  label: string
  remove: Partial<SearchState>
}

/** One removable chip per active filter, for the empty-results state and the summary row. */
export function activeFilters(state: SearchState): ActiveFilter[] {
  const chips: ActiveFilter[] = []
  const text: [keyof SearchState, string][] = [
    ['search', 'Search'],
    ['lastName', 'Last name'],
    ['firstName', 'First name'],
    ['organizationName', 'Organization'],
    ['city', 'City'],
    ['postalCode', 'ZIP'],
    ['phone', 'Phone'],
    ['licenseStateCode', 'License state'],
    ['licenseNumber', 'License no.'],
    ['authorizedOfficialLastName', 'Authorized official'],
    ['graduationYearFrom', 'Graduated from'],
    ['graduationYearTo', 'Graduated to'],
    ['medicalSchool', 'Medical school'],
    ['groupPacId', 'Group PAC ID'],
    ['reassignsToNpi', 'Bills Medicare through NPI'],
    ['enumerationDateFrom', 'Enumerated from'],
    ['enumerationDateTo', 'Enumerated to'],
    ['lastUpdateDateFrom', 'Updated from'],
    ['lastUpdateDateTo', 'Updated to'],
  ]
  for (const [key, label] of text) {
    const v = state[key] as string
    if (v) chips.push({ key, label: `${label}: ${v}`, remove: { [key]: '' } })
  }
  if (state.nearPostalCode)
    chips.push({
      key: 'nearPostalCode',
      label: `Within ${state.radiusMiles || DEFAULT_RADIUS_MILES} miles of ${state.nearPostalCode}`,
      remove: { nearPostalCode: '', radiusMiles: '' },
    })
  for (const d of state.inShortageCountyFilter)
    chips.push({
      key: `inShortageCountyFilter:${d}`,
      label: `County with a ${HPSA_DISCIPLINES.find((x) => x.value === d)?.label.toLowerCase()} shortage designation`,
      remove: { inShortageCountyFilter: state.inShortageCountyFilter.filter((x) => x !== d) },
    })
  const lists: [(typeof LIST_KEYS)[number], string][] = [
    ['entityTypeFilter', 'Type'],
    ['credentialFilter', 'Credential'],
    ['sexFilter', 'Sex'],
    ['stateFilter', 'State'],
    ['taxonomyFilter', 'Taxonomy'],
    ['facilityCcnFilter', 'Facility'],
    ['countyFipsFilter', 'County FIPS'],
    ['endpointTypeFilter', 'Endpoint'],
  ]
  for (const [key, label] of lists) {
    for (const v of state[key]) {
      chips.push({
        key: `${key}:${v}`,
        label: `${label}: ${v}`,
        remove: { [key]: (state[key] as string[]).filter((x) => x !== v) },
      })
    }
  }
  if (state.offersTelehealth)
    chips.push({
      key: 'offersTelehealth',
      label: 'Offers telehealth',
      remove: { offersTelehealth: false },
    })
  if (state.acceptsMedicareAssignment)
    chips.push({
      key: 'acceptsMedicareAssignment',
      label: 'Accepts Medicare assignment',
      remove: { acceptsMedicareAssignment: false },
    })
  if (state.medicareEnrolled)
    chips.push({
      key: 'medicareEnrolled',
      label: 'Enrolled in Medicare',
      remove: { medicareEnrolled: false },
    })
  if (state.medicareOptedOut)
    chips.push({
      key: 'medicareOptedOut',
      label: 'Opted out of Medicare',
      remove: { medicareOptedOut: false },
    })
  if (state.inUnderservedCounty)
    chips.push({
      key: 'inUnderservedCounty',
      label: 'County with a medically underserved area designation',
      remove: { inUnderservedCounty: false },
    })
  if (state.isOpioidTreatmentProgram)
    chips.push({
      key: 'isOpioidTreatmentProgram',
      label: 'Opioid treatment program',
      remove: { isOpioidTreatmentProgram: false },
    })
  if (state.canOrderAndRefer)
    chips.push({
      key: 'canOrderAndRefer',
      label: 'Can order and refer',
      remove: { canOrderAndRefer: false },
    })
  const signals: [keyof SearchState, (v: string) => string][] = [
    ['minLicenseStateCount', (v) => `Licensed in ${v} or more states`],
    ['outOfStateLicenseWithinDays', (v) => `License issued outside the practice state in the last ${v} days`],
    ['minBillingOrganizationCount', (v) => `Bills Medicare through ${v} or more organizations`],
    ['maxGroupSize', (v) => (v === '1' ? 'Listed with no group (solo)' : `Largest group ${v} or fewer`)],
    ['minMedicareVolumePercentile', (v) => `Medicare volume at or above the ${v}th percentile of its specialty and state`],
    ['practiceAddressChangedWithinDays', (v) => `Practice address changed in the last ${v} days`],
  ]
  for (const [key, label] of signals) {
    const v = state[key] as string
    if (v) chips.push({ key, label: label(v), remove: { [key]: '' } })
  }
  if (state.performsHcpcsFilter.length > 0)
    chips.push({
      key: 'performsHcpcsFilter',
      label: `Performs ${state.performsHcpcsFilter.join(', ')}`,
      remove: { performsHcpcsFilter: [] },
    })
  if (state.medicareSpecialtyFilter.length > 0)
    chips.push({
      key: 'medicareSpecialtyFilter',
      label: `Medicare specialty ${state.medicareSpecialtyFilter.join(', ')}`,
      remove: { medicareSpecialtyFilter: [] },
    })
  if (state.prescribesInPartD)
    chips.push({
      key: 'prescribesInPartD',
      label: 'Prescribes in Medicare Part D',
      remove: { prescribesInPartD: false },
    })
  if (state.status !== 'Active') {
    chips.push({ key: 'status', label: `Status: ${state.status}`, remove: { status: 'Active' } })
  }
  if (state.exclusionStatus !== 'Any') {
    chips.push({
      key: 'exclusionStatus',
      label: state.exclusionStatus === 'ExcludedOnly' ? 'On an exclusion list' : 'Not on an exclusion list',
      remove: { exclusionStatus: 'Any' },
    })
  }
  return chips
}
