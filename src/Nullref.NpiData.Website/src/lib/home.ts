import { EMPTY_SEARCH, serializeSearchParams } from './searchParams'
import type { SearchState } from './searchParams'

/** The `/search` link for a set of filters, built the same way the search page writes its own URL. */
export function searchLink(filters: Partial<SearchState>): string {
  const query = serializeSearchParams({ ...EMPTY_SEARCH, ...filters }).toString()
  return query ? `/search?${query}` : '/search'
}

/** Real filters, so each chip is a normal shareable search; the label is just a name for it. */
export const POPULAR_SEARCHES: { label: string; filters: Partial<SearchState> }[] = [
  { label: 'Family medicine in Texas', filters: { stateFilter: ['TX'], taxonomyFilter: ['207Q00000X'] } },
  { label: 'Nurse practitioners in Florida', filters: { stateFilter: ['FL'], taxonomyFilter: ['363L00000X'] } },
  {
    label: 'Pharmacies in California',
    filters: { entityTypeFilter: ['Organization'], stateFilter: ['CA'], taxonomyFilter: ['333600000X'] },
  },
  { label: 'Cardiologists in Texas', filters: { stateFilter: ['TX'], taxonomyFilter: ['207RC0000X'] } },
  { label: 'Physical therapists in Florida', filters: { stateFilter: ['FL'], credentialFilter: ['PT'] } },
  {
    label: 'Hospitals in New York',
    filters: { entityTypeFilter: ['Organization'], stateFilter: ['NY'], organizationName: 'hospital' },
  },
]

/** 10 digits go straight to the provider page; blank goes to the search screen; anything else becomes a search. */
export function routeForQuery(raw: string): string {
  const q = raw.trim()
  if (!q) return '/search'
  if (/^\d{10}$/.test(q)) return `/provider/${q}`
  return `/search?search=${encodeURIComponent(q)}`
}
