import type { components } from './api-schema'
import { toApiQuery } from './searchParams'
import type { SearchState } from './searchParams'
import type { CountyGeo, StateOutlines } from './countyGeo'

/** Every wire type comes from the generated api-schema.d.ts; nothing here redeclares a response. */
type Schemas = components['schemas']
export type ProviderList = Schemas['ProviderListModel']
export type ProviderPage = Schemas['ProviderListModelPaginatedResponseModel']
export type Provider = Schemas['ProviderModel']
export type StateExclusionCoverage = Schemas['StateExclusionCoverageModel']
export type ProviderTaxonomy = Schemas['ProviderTaxonomyModel']
export type TaxonomyItem = Schemas['TaxonomyListModel']
export type TaxonomyPage = Schemas['TaxonomyListModelPaginatedResponseModel']
export type ImportRun = Schemas['ImportRunListModel']
export type Health = Schemas['HealthModel']
export type HealthSource = Schemas['HealthSourceModel']
export type Features = Schemas['FeatureFlagsModel']
export type SourceRun = Schemas['ImportRunModel']
export type SourceCatalog = Schemas['SourceCatalogModel']
export type SourceEntry = Schemas['SourceModel']
export type ProviderTraining = Schemas['ProviderTrainingModel']
export type ProviderGroup = Schemas['ProviderGroupModel']
export type ProviderFacility = Schemas['ProviderFacilityModel']
export type Facility = Schemas['FacilityModel']
export type Facility340B = Schemas['Facility340BModel']
export type FacilityEnrollment = Schemas['FacilityEnrollmentModel']
export type FacilityOwner = Schemas['FacilityOwnerModel']
export type VaFacility = Schemas['VaFacilityModel']
export type VaFacilityPage = Schemas['VaFacilityModelPaginatedResponseModel']
export type MapPoint = Schemas['MapPointModel']
export type SpecialtyInsights = Schemas['LandingSpecialtyInsightsModel']
export type LocationInsights = Schemas['LandingLocationInsightsModel']
export type CountyInsights = Schemas['LandingCountyInsightsModel']
export type InsightMonth = Schemas['InsightMonthModel']
export type InsightBar = Schemas['InsightBarModel']
export type FacilityClinicianSpecialties = Schemas['FacilityClinicianSpecialtiesModel']
export type WeeklyChanges = Schemas['ProviderChangeWeeklyModel']
export type LandingSpecialtyList = Schemas['LandingSpecialtyCountModelListItemsModel']
export type LandingStateList = Schemas['LandingStateCountModelListItemsModel']
export type LandingSpecialtyPage = Schemas['LandingSpecialtyPageModel']
export type LandingSpecialtyStatePage = Schemas['LandingSpecialtyStatePageModel']
export type LandingSpecialtyCityPage = Schemas['LandingSpecialtyCityPageModel']
export type LandingLocationStatePage = Schemas['LandingLocationStatePageModel']
export type LandingLocationCityPage = Schemas['LandingLocationCityPageModel']
export type Organization = Schemas['OrganizationModel']
export type OrganizationList = Schemas['OrganizationListModel']
export type OrganizationPage = Schemas['OrganizationListModelPaginatedResponseModel']
export type MarketBrief = Schemas['MarketBriefModel']
export type MarketSpecialty = Schemas['MarketSpecialtyModel']
export type MarketMetric = Schemas['MarketMetricConstants']
export type MarketMetricResult = Schemas['MarketMetricModel']
export type MarketSpecialtyList = Schemas['MarketSpecialtyModelListItemsModel']
export type OwnershipSummary = Schemas['OwnershipSummaryModel']
export type OwnerListItem = Schemas['OwnerListModel']
export type OwnerPage = Schemas['OwnerListModelPaginatedResponseModel']
export type OwnerDetail = Schemas['OwnerModel']
export type StaffingSummary = Schemas['StaffingSummaryModel']
export type HospitalStaffing = Schemas['HospitalStaffingModel']
export type HospitalStaffingPage = Schemas['HospitalStaffingModelPaginatedResponseModel']
export type NursingHomeStaffing = Schemas['NursingHomeStaffingModel']
export type NursingHomeStaffingPage = Schemas['NursingHomeStaffingModelPaginatedResponseModel']
export type FacilityList = Schemas['FacilityListModel']
export type FacilityPage = Schemas['FacilityListModelPaginatedResponseModel']
export type Supplier = Schemas['MedicalEquipmentSupplierModel']
export type SupplierList = Schemas['MedicalEquipmentSupplierListModel']
export type SupplierPage = Schemas['MedicalEquipmentSupplierListModelPaginatedResponseModel']
export type SupplierCategory = Schemas['MedicalEquipmentSupplierCategoryCountModel']
export type SupplierCategoryList = Schemas['MedicalEquipmentSupplierCategoryCountModelListItemsModel']
export type CountySummary = Schemas['ShortageCountySummaryModel']
export type CountyDetail = Schemas['ShortageCountyDetailModel']
export type CountyDesignation = Schemas['ShortageCountyDesignationModel']
export type FeeScheduleCode = Schemas['FeeScheduleCodeModel']
export type FeeScheduleLocalityRate = Schemas['FeeScheduleLocalityRateModel']
export type FeeScheduleCountyAmount = Schemas['FeeScheduleCountyAmountModel']
export type FeeScheduleProviderRate = Schemas['FeeScheduleProviderRateModel']
export type AreaCounty = Schemas['AreaCountyModel']
export type AreaCountySupply = Schemas['AreaCountySupplyModel']
export type AreaSupplyGroup = Schemas['AreaSupplyGroupModel']
export type AreaSupplyLine = Schemas['AreaSupplyLineModel']
export type AreaWage = Schemas['AreaWageModel']
export type ProviderAreaContext = Schemas['ProviderAreaContextModel']
export type ProviderChange = Schemas['ProviderChangeModel']
export type ProviderChangeType = Schemas['ProviderChangeTypeConstants']
export type ChangeFeed = Schemas['ProviderChangeFeedModel']
export type ChangeHistoryPage = Schemas['ProviderChangeModelPaginatedResponseModel']

const BASE = (import.meta.env?.VITE_API_URL as string | undefined) ?? '/api/v1'

export class ApiError extends Error {
  readonly status: number
  /** Field name (lower-cased) to messages, from a 422. */
  readonly fieldErrors: Record<string, string[]>

  constructor(status: number, message: string, fieldErrors: Record<string, string[]> = {}) {
    super(message)
    this.status = status
    this.fieldErrors = fieldErrors
  }
}

function parseFieldErrors(errors: unknown): Record<string, string[]> {
  const out: Record<string, string[]> = {}
  if (!errors || typeof errors !== 'object') return out
  for (const [key, value] of Object.entries(errors as Record<string, unknown>)) {
    const list = Array.isArray(value) ? value : [value]
    out[key.toLowerCase()] = list
      .map((v) => (typeof v === 'string' ? v : ((v as { message?: string } | null)?.message ?? '')))
      .filter(Boolean)
  }
  return out
}

function messageFor(status: number, fallback: string): string {
  if (status === 429) return 'Too many searches. Wait a moment and try again.'
  if (status === 404) return 'Not found.'
  return fallback
}

const request = <T>(path: string, init?: RequestInit): Promise<T> => requestUrl<T>(`${BASE}${path}`, init)

async function requestUrl<T>(url: string, init?: RequestInit): Promise<T> {
  const res = await send(url, init)
  return (await res.json()) as T
}

/** Sends the request and turns a transport failure or a non-2xx answer into an `ApiError`. */
async function send(url: string, init?: RequestInit): Promise<Response> {
  let res: Response
  try {
    res = await fetch(url, init)
  } catch {
    throw new ApiError(0, 'Could not reach the lookup service.')
  }
  if (!res.ok) {
    let message = `Request failed with status ${res.status}`
    let fieldErrors: Record<string, string[]> = {}
    try {
      // The API writes PascalCase error bodies; read keys case-insensitively.
      const raw = (await res.json()) as Record<string, unknown>
      const body = Object.fromEntries(
        Object.entries(raw).map(([k, v]) => [k.toLowerCase(), v]),
      ) as {
        title?: string
        detail?: string
        errormessage?: string
        errors?: unknown
      }
      // 409 and 503 carry their text in errorMessage, the problem-style bodies in detail/title.
      const text = body.detail ?? body.errormessage ?? body.title
      if (text) message = text
      fieldErrors = parseFieldErrors(body.errors)
    } catch {
      // not JSON: keep the status message
    }
    throw new ApiError(res.status, messageFor(res.status, message), fieldErrors)
  }
  return res
}

/** A CSV the API built: its text, the file name it suggests, and (for an export) how many providers the search matched. */
export interface CsvFile {
  csv: string
  filename: string
  total: number | null
  truncated: boolean
}

async function requestCsv(url: string, init: RequestInit | undefined, fallbackName: string): Promise<CsvFile> {
  const res = await send(url, init)
  const disposition = res.headers.get('Content-Disposition') ?? ''
  const total = Number(res.headers.get('X-Export-Total'))
  return {
    csv: await res.text(),
    filename: /filename="?([^";]+)"?/i.exec(disposition)?.[1] ?? fallbackName,
    total: res.headers.get('X-Export-Total') !== null && Number.isFinite(total) ? total : null,
    truncated: res.headers.get('X-Export-Truncated') === 'true',
  }
}

export const searchProviders = (state: SearchState) =>
  request<ProviderPage>(`/provider?${toApiQuery(state).toString()}`)

export const fetchProvider = (npi: string) =>
  request<Provider>(`/provider/${encodeURIComponent(npi)}`)

export const searchTaxonomies = (search: string) => {
  const q = new URLSearchParams({ search, pageNumber: '1', pageSize: '10' })
  return request<TaxonomyPage>(`/taxonomy?${q.toString()}`)
}

/** The catalog of every data source with its publisher, coverage, freshness and match rate. */
export const fetchSourceCatalog = () => request<SourceCatalog>('/source')

export const fetchLatestImportRun = () => request<ImportRun>('/import-run/latest')

/** The last successful load of one source (`CmsClinicians`, `OigLeie`, ...): the as-of date a profile section shows. 404 when it never ran. */
export const fetchSourceRun = (kind: string) =>
  request<SourceRun>(`/import-run/by-source/${encodeURIComponent(kind)}`)

/** The last successful load of every source, one each: the About page's sources table. */
export const fetchImportSources = () =>
  request<{ items: ImportRun[] }>('/import-run/sources')

/** The state Medicaid exclusion lists that are loaded, one per state: the About page's exclusion coverage table. */
export const fetchStateExclusionCoverage = () =>
  request<{ items: StateExclusionCoverage[] }>('/import-run/state-exclusion-coverage')

/**
 * The platform's health, with each monitored source's freshness. Not versioned (`/api/health`), so it is built from the base
 * address without its `/v1`. A 503 (database down) is an error here: callers show no stale marker then.
 */
export const fetchHealth = () => requestUrl<Health>(`${BASE.replace(/\/v\d+\/?$/, '')}/health`)

/** Which built-but-unreleased features the operator has switched on (plan W-D8). */
export const fetchFeatures = () => request<Features>('/feature')

export const fetchFacility = (ccn: string) =>
  request<Facility>(`/facility/${encodeURIComponent(ccn)}`)

export const fetchOrganization = (npi: string) =>
  request<Organization>(`/organization/${encodeURIComponent(npi)}`)

export interface OrganizationCliniciansRequest {
  taxonomyCode?: string
  state?: string
  pageNumber: number
  pageSize: number
}

/** The clinicians who bill Medicare through the organization (CMS reassignments), one page. */
export const fetchOrganizationClinicians = (npi: string, r: OrganizationCliniciansRequest) => {
  const q = new URLSearchParams({ pageNumber: String(r.pageNumber), pageSize: String(r.pageSize) })
  if (r.taxonomyCode) q.set('taxonomyCode', r.taxonomyCode)
  if (r.state) q.set('state', r.state)
  return request<ProviderPage>(`/organization/${encodeURIComponent(npi)}/clinicians?${q.toString()}`)
}

export interface OrganizationLeaderboardRequest {
  taxonomyCode?: string
  group?: string
  state?: string
  pageNumber: number
  pageSize: number
}

/** Organizations ranked by the clinicians who bill Medicare through them. */
export const fetchOrganizationLeaderboard = (r: OrganizationLeaderboardRequest) => {
  const q = new URLSearchParams({ pageNumber: String(r.pageNumber), pageSize: String(r.pageSize) })
  if (r.taxonomyCode) q.set('taxonomyCode', r.taxonomyCode)
  if (r.group) q.set('group', r.group)
  if (r.state) q.set('state', r.state)
  return request<OrganizationPage>(`/organization/leaderboard?${q.toString()}`)
}

/** The area of a market brief: at most one of the three; none is the whole country. */
export interface MarketAreaRequest {
  state?: string
  cbsa?: string
  county?: string
}

const marketAreaQuery = (a: MarketAreaRequest, q = new URLSearchParams()) => {
  if (a.state) q.set('state', a.state)
  else if (a.cbsa) q.set('cbsa', a.cbsa)
  else if (a.county) q.set('county', a.county)
  return q
}

/** The specialties the market picker offers, with national counts. */
export const fetchMarketSpecialties = () => request<MarketSpecialtyList>('/market/specialties')

/** One county metric for the opportunity map: for a specialty (landing slug) or a field (taxonomy group), not both. */
export const fetchMarketMetric = (metric: MarketMetric, target: { slug?: string; group?: string }) => {
  const q = new URLSearchParams({ metric })
  if (target.slug) q.set('slug', target.slug)
  else if (target.group) q.set('group', target.group)
  return request<MarketMetricResult>(`/market/metric?${q.toString()}`)
}

/** The market brief of one specialty (landing slug) nationally, or in a state, metro area or county. */
export const fetchMarketBrief = (slug: string, a: MarketAreaRequest) => {
  const q = marketAreaQuery(a).toString()
  return request<MarketBrief>(`/market/${encodeURIComponent(slug)}${q ? `?${q}` : ''}`)
}

export interface OwnershipFilters {
  flag?: string
  facilityType?: string
  state?: string
}

const ownershipQuery = (f: OwnershipFilters, q = new URLSearchParams()) => {
  if (f.flag) q.set('flag', f.flag)
  if (f.facilityType) q.set('facilityType', f.facilityType)
  if (f.state) q.set('state', f.state)
  return q
}

/** Facility counts by type and flag (yes, no, not published) from CMS's ownership files. */
export const fetchOwnershipSummary = (f: OwnershipFilters) => {
  const q = new URLSearchParams()
  if (f.facilityType) q.set('facilityType', f.facilityType)
  if (f.state) q.set('state', f.state)
  const s = q.toString()
  return request<OwnershipSummary>(`/ownership/summary${s ? `?${s}` : ''}`)
}

/** Organization owners of facilities, most facilities first. */
export const fetchOwners = (f: OwnershipFilters & { pageNumber: number; pageSize: number }) => {
  const q = ownershipQuery(f, new URLSearchParams({ pageNumber: String(f.pageNumber), pageSize: String(f.pageSize) }))
  return request<OwnerPage>(`/ownership/owners?${q.toString()}`)
}

export interface StaffingFilters {
  state?: string
  order?: string
  ownerFlag?: string
  chainId?: number
  outliers?: boolean
}

const staffingQuery = (f: StaffingFilters, page: number, pageSize: number) => {
  const q = new URLSearchParams({ pageNumber: String(page), pageSize: String(pageSize) })
  if (f.state) q.set('state', f.state)
  if (f.order) q.set('order', f.order)
  if (f.ownerFlag) q.set('ownerFlag', f.ownerFlag)
  if (f.chainId) q.set('chainId', String(f.chainId))
  if (f.outliers) q.set('outliers', 'true')
  return q.toString()
}

/** Medians and counts of the staffing page, for the country (with one row per state) or one state. */
export const fetchStaffingSummary = (state: string) =>
  request<StaffingSummary>(`/staffing/summary${state ? `?state=${encodeURIComponent(state)}` : ''}`)

/** Hospitals by the contract labor share of their latest cost report; `outliers` lists the reports above the outlier threshold instead. */
export const fetchStaffingHospitals = (f: StaffingFilters, page: number, pageSize: number) =>
  request<HospitalStaffingPage>(`/staffing/hospitals?${staffingQuery(f, page, pageSize)}`)

/** Nursing homes by the contract share of nursing hours in the latest quarter. */
export const fetchStaffingNursingHomes = (f: StaffingFilters, page: number, pageSize: number) =>
  request<NursingHomeStaffingPage>(`/staffing/nursing-homes?${staffingQuery(f, page, pageSize)}`)

export const fetchOwner = (pacId: string) => request<OwnerDetail>(`/ownership/owner/${encodeURIComponent(pacId)}`)

/** Facilities with an organization owner CMS marked yes for the flag, as map markers. */
export const fetchOwnershipPoints = (f: OwnershipFilters) => {
  const s = ownershipQuery({ flag: f.flag, facilityType: f.facilityType }).toString()
  return request<{ items: MapPoint[] }>(`/map-point/ownership${s ? `?${s}` : ''}`)
}

export const searchFacilities = (search: string, only340B = false) => {
  const q = new URLSearchParams({ search, pageNumber: '1', pageSize: '10' })
  if (only340B) q.set('is340B', 'true')
  return request<FacilityPage>(`/facility?${q.toString()}`)
}

/** Facilities whose CMS enrollment lists the owner (PAC ID), the other facilities of an owner (plan X6.2). */
export const searchFacilitiesByOwner = (ownerPacId: string) => {
  const q = new URLSearchParams({ ownerPacId, pageNumber: '1', pageSize: '25' })
  return request<FacilityPage>(`/facility?${q.toString()}`)
}

/** VA health facilities by name, city or id (plan W8.2). */
export const searchVaFacilities = (search: string) => {
  const q = new URLSearchParams({ search, pageNumber: '1', pageSize: '25' })
  return request<VaFacilityPage>(`/va-facility?${q.toString()}`)
}

export const fetchVaFacility = (id: string) =>
  request<VaFacility>(`/va-facility/${encodeURIComponent(id.toLowerCase())}`)

/** The markers of one optional map layer; `hrsa340b` or `vafacilities`. */
export const fetchMapPoints = (layer: string) =>
  request<{ items: MapPoint[] }>(`/map-point/${encodeURIComponent(layer)}`)

/** What the equipment supplier page filters on; empty fields are left out of the request. */
export interface SupplierSearch {
  search: string
  state: string
  categories: string[]
  acceptsAssignment: boolean
  pageNumber: number
  pageSize: number
}

export const searchSuppliers = (s: SupplierSearch) => {
  const q = new URLSearchParams({ pageNumber: String(s.pageNumber), pageSize: String(s.pageSize) })
  if (s.search.trim()) q.set('search', s.search.trim())
  if (s.state) q.append('stateFilter', s.state)
  for (const c of s.categories) q.append('categoryFilter', c)
  if (s.acceptsAssignment) q.set('acceptsAssignment', 'true')
  return request<SupplierPage>(`/equipment-supplier?${q.toString()}`)
}

export const fetchSupplier = (id: string) =>
  request<Supplier>(`/equipment-supplier/${encodeURIComponent(id)}`)

export const fetchSupplierCategories = () => request<SupplierCategoryList>('/equipment-supplier/category')

/** Every county with a HRSA designation, one row per county and layer: what the shortage map colors by. */
export const fetchCountySummary = () =>
  request<{ items: CountySummary[] }>('/shortage-area/county-summary')

export const fetchCountyDetail = (fips: string) =>
  request<CountyDetail>(`/shortage-area/county/${encodeURIComponent(fips)}`)

/** A county as a place (plan W7): Census figures, metro area, provider supply and metro wages. */
export const fetchAreaCounty = (fips: string) =>
  request<AreaCounty>(`/area/${encodeURIComponent(fips)}`)

/** Providers per 100,000 people in every county for one field: what the supply layer colors by. */
export const fetchCountySupply = (taxonomyGroup: string) =>
  request<{ items: AreaCountySupply[] }>(
    `/area/county-supply?taxonomyGroup=${encodeURIComponent(taxonomyGroup)}`,
  )

/** What Medicare pays for one code in every payment locality (plan W6); a code it does not price is a 404. */
export const fetchFeeSchedule = (code: string, year?: number) =>
  request<FeeScheduleCode>(
    `/fee-schedule/${encodeURIComponent(code)}${year ? `?year=${year}` : ''}`,
  )

/** The same amount in the locality of every county: what the price map colors by. */
export const fetchFeeScheduleCounties = (code: string, year?: number) =>
  request<{ items: FeeScheduleCountyAmount[] }>(
    `/fee-schedule/${encodeURIComponent(code)}/county-amounts${year ? `?year=${year}` : ''}`,
  )

export const fetchSupplyGroups = () => request<{ items: AreaSupplyGroup[] }>('/area/supply-group')

/** The county polygons and state outlines are static files (built by tools/build-county-geojson), not API calls. */
export const fetchCountyGeo = () => requestUrl<CountyGeo>('/geo/us-counties.geojson')

export const fetchStateOutlines = () => requestUrl<StateOutlines>('/geo/us-states.geojson')

/** What `/changes` asks the feed for: newest first, narrowed by type and practice state, paged backwards with `beforeSequence`. */
export interface ChangeFeedRequest {
  changeTypes: ProviderChangeType[]
  states: string[]
  before: number | null
  limit: number
}

export const fetchChangeFeed = (r: ChangeFeedRequest) => {
  const q = new URLSearchParams({ newestFirst: 'true', limit: String(r.limit) })
  if (r.before !== null) q.set('beforeSequence', String(r.before))
  r.changeTypes.forEach((t) => q.append('changeTypeFilter', t))
  r.states.forEach((s) => q.append('stateFilter', s))
  return request<ChangeFeed>(`/provider/changes?${q.toString()}`)
}

/** One provider's recorded changes, newest first. The API keeps 24 months; one page of 100 covers it for any real record. */
export const fetchProviderHistory = (npi: string) =>
  request<ChangeHistoryPage>(`/provider/${encodeURIComponent(npi)}/history?pageNumber=1&pageSize=100`)

/**
 * Bulk verify: one CSV file (or pasted text) in, one CSV out with a row per input row. The list is sent once, never kept by the server, and
 * never held here beyond the call. 404 means the operator has not released the feature.
 */
export const verifyBatch = (list: Blob) => {
  const form = new FormData()
  form.append('file', list, 'list.csv')
  return requestCsv(`${BASE}/provider/verify-batch/upload`, { method: 'POST', body: form }, 'npi-verify.csv')
}

/** The first 10,000 rows of a search as CSV: the same query as the search page, the same order. */
export const exportProviders = (state: SearchState) =>
  requestCsv(`${BASE}/provider/export?${toApiQuery(state).toString()}`, undefined, 'npi-search.csv')

/** Landing pages (plan W9). Slugs, states and cities are lowercase in the path; the API matches them without case. */
const seg = (v: string) => encodeURIComponent(v.toLowerCase())
export const fetchLandingSpecialties = () => request<LandingSpecialtyList>('/landing/specialty')
export const fetchSpecialtyInsights = (slug: string, state?: string) =>
  request<SpecialtyInsights>(`/landing/specialty/${seg(slug)}/insights${state ? `?state=${encodeURIComponent(state)}` : ''}`)
export const fetchLocationInsights = (state: string, city?: string) =>
  request<LocationInsights>(`/landing/location/${seg(state)}/area-insights${city ? `?city=${encodeURIComponent(city)}` : ''}`)
export const fetchRegistryInsights = () => request<LocationInsights>('/landing/insights')
export const fetchCountyInsights = (fips: string) => request<CountyInsights>(`/landing/county/${seg(fips)}/county-insights`)
export const fetchFacilityClinicianSpecialties = (ccn: string) =>
  request<FacilityClinicianSpecialties>(`/facility/${seg(ccn)}/clinician-specialties`)
export const fetchWeeklyChanges = () => request<WeeklyChanges>('/provider/changes/weekly')
export const fetchLandingStates = () => request<LandingStateList>('/landing/location')
export const fetchLandingSpecialty = (slug: string) =>
  request<LandingSpecialtyPage>(`/landing/specialty/${seg(slug)}`)
export const fetchLandingSpecialtyState = (slug: string, state: string) =>
  request<LandingSpecialtyStatePage>(`/landing/specialty/${seg(slug)}/${seg(state)}`)
export const fetchLandingSpecialtyCity = (slug: string, state: string, city: string) =>
  request<LandingSpecialtyCityPage>(`/landing/specialty/${seg(slug)}/${seg(state)}/${seg(city)}`)
export const fetchLandingLocationState = (state: string) =>
  request<LandingLocationStatePage>(`/landing/location/${seg(state)}`)
export const fetchLandingLocationCity = (state: string, city: string) =>
  request<LandingLocationCityPage>(`/landing/location/${seg(state)}/${seg(city)}`)
