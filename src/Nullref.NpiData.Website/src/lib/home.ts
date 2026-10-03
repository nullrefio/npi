export const QUICK_SEARCHES: { label: string; to: string }[] = [
  { label: 'Cardiologists in Texas', to: '/search?stateFilter=TX&taxonomyFilter=207RC0000X' },
  { label: 'Physical therapists in Florida', to: '/search?stateFilter=FL&credentialFilter=PT' },
  {
    label: 'Hospitals in New York',
    to: '/search?entityTypeFilter=Organization&stateFilter=NY&organizationName=hospital',
  },
]

/** 10 digits go straight to the provider page; anything else becomes a search. */
export function routeForQuery(raw: string): string | null {
  const q = raw.trim()
  if (!q) return null
  if (/^\d{10}$/.test(q)) return `/provider/${q}`
  return `/search?search=${encodeURIComponent(q)}`
}
