import type { SourceCatalog, SourceEntry } from './api'

export type FreshnessFilter = 'all' | 'loaded' | 'stale' | 'missing'

export const FRESHNESS_FILTERS: { value: FreshnessFilter; label: string }[] = [
  { value: 'all', label: 'All' },
  { value: 'loaded', label: 'Loaded' },
  { value: 'stale', label: 'Stale' },
  { value: 'missing', label: 'Not loaded' },
]

/** What the freshness state means, in plain words. `Unknown` is a source nobody monitors. */
export function stateLabel(source: SourceEntry): string {
  switch (source.state) {
    case 'Fresh':
      return 'Up to date'
    case 'Stale':
      return 'Overdue'
    case 'Missing':
      return 'Not loaded'
    default:
      return source.lastLoadedTimestamp ? 'Loaded' : 'Not loaded'
  }
}

export function keyLabel(key: SourceEntry['keyedBy']): string {
  switch (key) {
    case 'Npi':
      return 'Matched by NPI'
    case 'LicenseNumber':
      return 'Matched by license number'
    case 'Facility':
      return 'Matched to a facility'
    case 'Geography':
      return 'Matched by place'
    case 'Standalone':
      return 'Stands on its own'
    default:
      return ''
  }
}

function matchesFilter(source: SourceEntry, filter: FreshnessFilter): boolean {
  switch (filter) {
    case 'loaded':
      return !!source.lastLoadedTimestamp
    case 'stale':
      return source.state === 'Stale'
    case 'missing':
      return !source.lastLoadedTimestamp
    default:
      return true
  }
}

/** The catalog narrowed by a search over name, publisher and coverage and by a freshness filter. Groups left empty are dropped. */
export function filterCatalog(catalog: SourceCatalog, search: string, filter: FreshnessFilter): SourceCatalog['groups'] {
  const q = search.trim().toLowerCase()
  return catalog.groups
    .map((g) => ({
      ...g,
      sources: g.sources.filter(
        (s) =>
          matchesFilter(s, filter) &&
          (q === '' || `${s.name} ${s.publisher} ${s.coverage} ${s.kind}`.toLowerCase().includes(q)),
      ),
    }))
    .filter((g) => g.sources.length > 0)
}

/** "97.5%" for a share of rows matched, or an empty string when the source has no match rate. */
export function matchedPercent(share: number | null | undefined): string {
  if (share == null) return ''
  return `${(share * 100).toFixed(share >= 0.995 || share === 0 ? 0 : 1)}%`
}
