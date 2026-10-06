import { keepPreviousData, useQuery } from '@tanstack/react-query'
import {
  fetchCountyDetail,
  fetchCountyGeo,
  fetchCountySummary,
  fetchFacility,
  fetchImportSources,
  fetchLatestImportRun,
  fetchProvider,
  fetchSourceRun,
  fetchStateOutlines,
  searchFacilities,
  searchProviders,
  searchTaxonomies,
} from './api'
import type { SearchState } from './searchParams'

export const queryKeys = {
  providerSearch: (state: SearchState) => ['provider', 'search', state] as const,
  provider: (npi: string) => ['provider', npi] as const,
  taxonomies: (search: string) => ['taxonomy', search] as const,
  latestImport: () => ['import-run', 'latest'] as const,
  importSources: () => ['import-run', 'sources'] as const,
  sourceRun: (kind: string) => ['import-run', 'source', kind] as const,
  facility: (ccn: string) => ['facility', ccn] as const,
  facilities: (search: string) => ['facility', 'search', search] as const,
  countySummary: () => ['shortage-area', 'county-summary'] as const,
  countyDetail: (fips: string) => ['shortage-area', 'county', fips] as const,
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
