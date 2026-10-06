import type { components } from './api-schema'
import { toApiQuery } from './searchParams'
import type { SearchState } from './searchParams'
import type { CountyGeo, StateOutlines } from './countyGeo'

/** Every wire type comes from the generated api-schema.d.ts; nothing here redeclares a response. */
type Schemas = components['schemas']
export type ProviderList = Schemas['ProviderListModel']
export type ProviderPage = Schemas['ProviderListModelPaginatedResponseModel']
export type Provider = Schemas['ProviderModel']
export type ProviderTaxonomy = Schemas['ProviderTaxonomyModel']
export type TaxonomyItem = Schemas['TaxonomyListModel']
export type TaxonomyPage = Schemas['TaxonomyListModelPaginatedResponseModel']
export type ImportRun = Schemas['ImportRunListModel']
export type SourceRun = Schemas['ImportRunModel']
export type ProviderTraining = Schemas['ProviderTrainingModel']
export type ProviderGroup = Schemas['ProviderGroupModel']
export type ProviderFacility = Schemas['ProviderFacilityModel']
export type Facility = Schemas['FacilityModel']
export type FacilityList = Schemas['FacilityListModel']
export type FacilityPage = Schemas['FacilityListModelPaginatedResponseModel']
export type CountySummary = Schemas['ShortageCountySummaryModel']
export type CountyDetail = Schemas['ShortageCountyDetailModel']
export type CountyDesignation = Schemas['ShortageCountyDesignationModel']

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
  return (await res.json()) as T
}

export const searchProviders = (state: SearchState) =>
  request<ProviderPage>(`/provider?${toApiQuery(state).toString()}`)

export const fetchProvider = (npi: string) =>
  request<Provider>(`/provider/${encodeURIComponent(npi)}`)

export const searchTaxonomies = (search: string) => {
  const q = new URLSearchParams({ search, pageNumber: '1', pageSize: '10' })
  return request<TaxonomyPage>(`/taxonomy?${q.toString()}`)
}

export const fetchLatestImportRun = () => request<ImportRun>('/import-run/latest')

/** The last successful load of one source (`CmsClinicians`, `OigLeie`, ...): the as-of date a profile section shows. 404 when it never ran. */
export const fetchSourceRun = (kind: string) =>
  request<SourceRun>(`/import-run/by-source/${encodeURIComponent(kind)}`)

/** The last successful load of every source, one each: the About page's sources table. */
export const fetchImportSources = () =>
  request<{ items: ImportRun[] }>('/import-run/sources')

export const fetchFacility = (ccn: string) =>
  request<Facility>(`/facility/${encodeURIComponent(ccn)}`)

export const searchFacilities = (search: string) => {
  const q = new URLSearchParams({ search, pageNumber: '1', pageSize: '10' })
  return request<FacilityPage>(`/facility?${q.toString()}`)
}

/** Every county with a HRSA designation, one row per county and layer: what the shortage map colours by. */
export const fetchCountySummary = () =>
  request<{ items: CountySummary[] }>('/shortage-area/county-summary')

export const fetchCountyDetail = (fips: string) =>
  request<CountyDetail>(`/shortage-area/county/${encodeURIComponent(fips)}`)

/** The county polygons and state outlines are static files (built by tools/build-county-geojson), not API calls. */
export const fetchCountyGeo = () => requestUrl<CountyGeo>('/geo/us-counties.geojson')

export const fetchStateOutlines = () => requestUrl<StateOutlines>('/geo/us-states.geojson')
