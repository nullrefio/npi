import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { fetchLatestImportRun, fetchProvider, searchProviders, searchTaxonomies } from './api'
import { hasCriterion } from './searchParams'
import type { SearchState } from './searchParams'

export const queryKeys = {
  providerSearch: (state: SearchState) => ['provider', 'search', state] as const,
  provider: (npi: string) => ['provider', npi] as const,
  taxonomies: (search: string) => ['taxonomy', search] as const,
  latestImport: () => ['import-run', 'latest'] as const,
}

/** Disabled until a criterion is set, mirroring the API's "enter a name, NPI, location or specialty" rule. */
export function useProviderSearch(state: SearchState) {
  return useQuery({
    queryKey: queryKeys.providerSearch(state),
    queryFn: () => searchProviders(state),
    enabled: hasCriterion(state),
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
