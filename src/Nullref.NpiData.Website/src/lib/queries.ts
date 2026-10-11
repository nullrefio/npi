import { keepPreviousData, useQuery } from '@tanstack/react-query'
import {
  fetchChangeFeed,
  fetchCountyDetail,
  fetchCountyGeo,
  fetchCountySummary,
  fetchFacility,
  fetchFeatures,
  fetchHealth,
  fetchImportSources,
  fetchLatestImportRun,
  fetchProvider,
  fetchProviderHistory,
  fetchSourceRun,
  fetchStateOutlines,
  searchFacilities,
  searchProviders,
  searchTaxonomies,
} from './api'
import type { ChangeFeedRequest } from './api'
import type { SearchState } from './searchParams'

export const queryKeys = {
  providerSearch: (state: SearchState) => ['provider', 'search', state] as const,
  provider: (npi: string) => ['provider', npi] as const,
  taxonomies: (search: string) => ['taxonomy', search] as const,
  latestImport: () => ['import-run', 'latest'] as const,
  importSources: () => ['import-run', 'sources'] as const,
  health: () => ['health'] as const,
  features: () => ['feature'] as const,
  sourceRun: (kind: string) => ['import-run', 'source', kind] as const,
  facility: (ccn: string) => ['facility', ccn] as const,
  facilities: (search: string) => ['facility', 'search', search] as const,
  countySummary: () => ['shortage-area', 'county-summary'] as const,
  countyDetail: (fips: string) => ['shortage-area', 'county', fips] as const,
  history: (npi: string) => ['provider', npi, 'history'] as const,
  changeFeed: (r: ChangeFeedRequest) => ['provider', 'changes', r] as const,
}

/** Always enabled: an empty search is valid and returns the first page of everyone (active providers). */
export function useProviderSearch(state: SearchState) {
  return useQuery({
    queryKey: queryKeys.providerSearch(state),
    queryFn: () => searchProviders(state),
    placeholderData: keepPreviousData,
  })
}

export const useProvider = (npi: string) =>
  useQuery({ queryKey: queryKeys.provider(npi), queryFn: () => fetchProvider(npi) })

export const useTaxonomySearch = (search: string) =>
  useQuery({
    queryKey: queryKeys.taxonomies(search),
    queryFn: () => searchTaxonomies(search),
    enabled: search.trim().length >= 2,
  })

export const useLatestImport = () =>
  useQuery({ queryKey: queryKeys.latestImport(), queryFn: fetchLatestImportRun, retry: false })

export const useImportSources = () =>
  useQuery({ queryKey: queryKeys.importSources(), queryFn: fetchImportSources, retry: false })

/** Which sources are stale, for the About page's table. Optional decoration: a failure just means no marker. */
export const useHealth = () =>
  useQuery({ queryKey: queryKeys.health(), queryFn: fetchHealth, retry: false })

/**
 * The release switches. A failure or a slow answer means every feature is off, never on: an unreleased feature must not appear by accident.
 * Cached for the session; a switch changes only on a deploy.
 */
export const useFeatures = () =>
  useQuery({
    queryKey: queryKeys.features(),
    queryFn: fetchFeatures,
    retry: false,
    staleTime: Infinity,
    select: (f) => ({ bulkVerify: f.bulkVerify === true, exclusionBanner: f.exclusionBanner === true }),
  })

/** The as-of date of one source. A 404 (never loaded) is an ordinary answer, so it is not retried; the section then shows no date. */
export const useSourceRun = (kind: string) =>
  useQuery({
    queryKey: queryKeys.sourceRun(kind),
    queryFn: () => fetchSourceRun(kind),
    retry: false,
  })

export const useFacility = (ccn: string) =>
  useQuery({
    queryKey: queryKeys.facility(ccn),
    queryFn: () => fetchFacility(ccn),
    enabled: ccn !== '',
  })

export const useFacilitySearch = (search: string) =>
  useQuery({
    queryKey: queryKeys.facilities(search),
    queryFn: () => searchFacilities(search),
    enabled: search.trim().length >= 2,
  })

/** The county summary changes only when HRSA data is reloaded, so it is kept for the whole visit. */
export const useCountySummary = () =>
  useQuery({
    queryKey: queryKeys.countySummary(),
    queryFn: fetchCountySummary,
    staleTime: 60 * 60 * 1000,
  })

export const useCountyDetail = (fips: string | null) =>
  useQuery({
    queryKey: queryKeys.countyDetail(fips ?? ''),
    queryFn: () => fetchCountyDetail(fips ?? ''),
    enabled: fips !== null,
  })

/** The boundary files never change within a deployment, so they are fetched once per visit. */
export const useCountyGeo = () =>
  useQuery({
    queryKey: ['geo', 'counties'] as const,
    queryFn: fetchCountyGeo,
    staleTime: Infinity,
    retry: 1,
  })

/** Only the outlines: if they fail to load the map is drawn without them. */
export const useStateOutlines = () =>
  useQuery({
    queryKey: ['geo', 'states'] as const,
    queryFn: fetchStateOutlines,
    staleTime: Infinity,
    retry: 1,
  })

/** The record history is a decoration of the profile: a failure just hides the section. */
export const useProviderHistory = (npi: string) =>
  useQuery({ queryKey: queryKeys.history(npi), queryFn: () => fetchProviderHistory(npi), retry: false, enabled: npi !== '' })

export const useChangeFeed = (request: ChangeFeedRequest) =>
  useQuery({
    queryKey: queryKeys.changeFeed(request),
    queryFn: () => fetchChangeFeed(request),
    placeholderData: keepPreviousData,
  })
