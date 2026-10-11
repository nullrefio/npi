import { formatName } from './format'
import { searchLink } from './home'
import type { SearchState } from './searchParams'

/** Slugs and city names the API returns are lowercase slugs or NPPES text (usually upper case). */
export const specialtyPath = (slug: string, state?: string, city?: string): string =>
  ['/specialty', slug, state?.toLowerCase(), city].filter(Boolean).join('/')

export const locationPath = (state?: string, city?: string): string =>
  ['/location', state?.toLowerCase(), city].filter(Boolean).join('/')

export interface LandingSearch {
  taxonomyCode?: string
  state?: string
  cityName?: string
  countyFips?: string | null
}

/**
 * The filters a landing page stands for. Specialties count primary taxonomy only, so the link says so; a city page
 * matches the NPPES city text, and a split city adds its county.
 */
export function landingFilters(s: LandingSearch): Partial<SearchState> {
  return {
    entityTypeFilter: ['Individual'],
    ...(s.taxonomyCode ? { taxonomyFilter: [s.taxonomyCode], primaryTaxonomyOnly: true } : {}),
    ...(s.state ? { stateFilter: [s.state] } : {}),
    ...(s.cityName ? { city: s.cityName } : {}),
    ...(s.countyFips ? { countyFipsFilter: [s.countyFips] } : {}),
  }
}

export const landingSearchLink = (s: LandingSearch): string => searchLink(landingFilters(s))

/** schema.org ItemList of the pages a landing page links to, safe inside a script element. */
export function itemListScript(name: string, items: { name: string; path: string }[], origin: string): string {
  return JSON.stringify({
    '@context': 'https://schema.org',
    '@type': 'ItemList',
    name,
    itemListElement: items.map((x, i) => ({
      '@type': 'ListItem',
      position: i + 1,
      name: x.name,
      url: `${origin}${x.path}`,
    })),
  }).replace(/</g, '\\u003c')
}

/** "Springfield, MO", with the county for a city that shares its name with another in the state ("Springfield (Greene County), MO"). */
export function placeName(city: {
  cityName: string
  state: string
  countyName?: string | null
  splitByCounty: boolean
}): string {
  const base = formatName(city.cityName)
  const county = city.splitByCounty && city.countyName ? ` (${formatName(city.countyName)})` : ''
  return `${base}${county}, ${city.state}`
}
