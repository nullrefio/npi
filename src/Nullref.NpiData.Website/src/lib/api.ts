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
export type Health = Schemas['HealthModel']
export type HealthSource = Schemas['HealthSourceModel']
export type Features = Schemas['FeatureFlagsModel']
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

export const fetchLatestImportRun = () => request<ImportRun>('/import-run/latest')

/** The last successful load of one source (`CmsClinicians`, `OigLeie`, ...): the as-of date a profile section shows. 404 when it never ran. */
export const fetchSourceRun = (kind: string) =>
  request<SourceRun>(`/import-run/by-source/${encodeURIComponent(kind)}`)

/** The last successful load of every source, one each: the About page's sources table. */
export const fetchImportSources = () =>
  request<{ items: ImportRun[] }>('/import-run/sources')

/**
 * The platform's health, with each monitored source's freshness. Not versioned (`/api/health`), so it is built from the base
 * address without its `/v1`. A 503 (database down) is an error here: callers show no stale marker then.
 */
export const fetchHealth = () => requestUrl<Health>(`${BASE.replace(/\/v\d+\/?$/, '')}/health`)

/** Which built-but-unreleased features the operator has switched on (plan W-D8). */
export const fetchFeatures = () => request<Features>('/feature')

export const fetchFacility = (ccn: string) =>
  request<Facility>(`/facility/${encodeURIComponent(ccn)}`)

export const searchFacilities = (search: string) => {
  const q = new URLSearchParams({ search, pageNumber: '1', pageSize: '10' })
  return request<FacilityPage>(`/facility?${q.toString()}`)
}

/** Every county with a HRSA designation, one row per county and layer: what the shortage map colors by. */
export const fetchCountySummary = () =>
  request<{ items: CountySummary[] }>('/shortage-area/county-summary')

export const fetchCountyDetail = (fips: string) =>
  request<CountyDetail>(`/shortage-area/county/${encodeURIComponent(fips)}`)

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
