import { Link } from 'react-router-dom'
import { SkeletonRows } from './Skeleton'
import { ResultsList } from './ResultsList'
import { landingFilters, landingSearchLink } from '../lib/landing'
import type { LandingSearch } from '../lib/landing'
import { useProviderSearch } from '../lib/queries'
import { EMPTY_SEARCH } from '../lib/searchParams'

const PREVIEW = 10

/** The first page of the providers a landing page stands for, and the link to the full search. Counts on the page come from the weekly recompute; this list is live. */
export function LandingResults({ search, label }: { search: LandingSearch; label: string }) {
  const state = { ...EMPTY_SEARCH, ...landingFilters(search), pageSize: PREVIEW }
  const query = useProviderSearch(state)
  const items = query.data?.items ?? []
  return (
    <section aria-label={`${label} providers`}>
      <h2>Providers</h2>
      {query.isPending ? (
        <SkeletonRows rows={4} />
      ) : query.error ? (
        <p role="alert">Could not load providers. Please try again.</p>
      ) : items.length === 0 ? (
        <p className="muted">No providers match.</p>
      ) : (
        <ResultsList items={items} state={state} sortableFields={[]} onSort={() => undefined} />
      )}
      <p>
        <Link to={landingSearchLink(search)}>Search and filter all of these providers</Link>
      </p>
    </section>
  )
}
