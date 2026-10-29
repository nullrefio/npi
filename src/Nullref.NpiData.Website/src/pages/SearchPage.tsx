import { useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { ApiError } from '../lib/api'
import { ExportButton } from '../components/ExportButton'
import { FilterPanel } from '../components/FilterPanel'
import { Pager } from '../components/Pager'
import { ResultsList } from '../components/ResultsList'
import { SkeletonRows } from '../components/Skeleton'
import { useFeatures, useProviderSearch } from '../lib/queries'
import {
  MAX_DEEP_PAGE_ITEMS,
  PAGE_SIZES,
  activeFilters,
  clearedFilters,
  hasAnyFilter,
  parseSearchParams,
  serializeSearchParams,
  withFilters,
  withPage,
  withPageSize,
  withSort,
  withoutSignals,
} from '../lib/searchParams'
import type { SearchState } from '../lib/searchParams'
import { useDocumentMeta } from '../lib/useDocumentMeta'

export default function SearchPage() {
  const [params, setParams] = useSearchParams()
  const features = useFeatures()
  // Until the release switch is on the six recruiter signal filters do not exist, even in a shared URL.
  const parsed = parseSearchParams(params)
  const state = features.data?.recruiterSignals ? parsed : withoutSignals(parsed)
  const [filtersOpen, setFiltersOpen] = useState(false)
  const query = useProviderSearch(state)
  useDocumentMeta('Search providers | NPI Data', undefined, { noindex: true })

  const go = (next: SearchState) => setParams(serializeSearchParams(next))
  const href = (next: SearchState) => `/search?${serializeSearchParams(next).toString()}`

  const error =
    query.error instanceof ApiError
      ? query.error
      : query.error
        ? new ApiError(0, 'Something went wrong.')
        : null
  const data = query.data
  // keepPreviousData leaves the old results on screen while a new search loads; say so.
  const refreshing = query.isFetching && !query.isPending
  const chips = activeFilters(state)
  const filtered = hasAnyFilter(state)
  // The API refuses to page past 10,000 results; stop the pager there instead of offering dead links.
  const reachablePages = data
    ? Math.min(data.totalPages ?? 1, Math.floor(MAX_DEEP_PAGE_ITEMS / state.pageSize))
    : 1

  return (
    <div className="search-layout">
      <div>
        <button
          type="button"
          className="btn btn-quiet filters-toggle"
          aria-expanded={filtersOpen}
          onClick={() => setFiltersOpen((o) => !o)}
        >
          {filtersOpen ? 'Hide filters' : 'Show filters'}
        </button>
        <div className={filtersOpen ? 'filters-wrap is-open' : 'filters-wrap'}>
          <FilterPanel
            key={params.toString()}
            value={state}
            errors={error?.status === 422 ? error.fieldErrors : undefined}
            onSubmit={(next) => go(withFilters(state, next))}
            onReset={() => go(clearedFilters(state))}
          />
        </div>
      </div>

      <section aria-label="Results">
        <div className="results-head">
          <div>
            <span className="kicker">NPI registry</span>
            <h1>{filtered ? 'Search results' : 'All active providers'}</h1>
          </div>
        </div>
        {chips.length > 0 ? (
          <div className="chips" aria-label="Active filters">
            {chips.map((c) => (
              <button
                key={c.key}
                type="button"
                className="chip"
                aria-label={`Remove filter ${c.label}`}
                onClick={() => go(withFilters(state, c.remove))}
              >
                {c.label} ×
              </button>
            ))}
          </div>
        ) : null}

        {refreshing ? (
          <div className="refresh-bar" role="status">
            <span className="refresh-bar-track" aria-hidden="true" />
            <span className="refresh-bar-label">Updating results…</span>
          </div>
        ) : null}

        {query.isPending ? (
          <SkeletonRows />
        ) : error ? (
          <div className="card" role="alert">
            <p>{error.status === 422 ? 'Please adjust your search.' : error.message}</p>
            {error.status === 422 && Object.values(error.fieldErrors).length === 0 ? (
              <p>{error.message}</p>
            ) : null}
            {error.status === 422
              ? Object.entries(error.fieldErrors).map(([f, msgs]) =>
                  msgs.map((m) => (
                    <p key={f + m} className="field-error">
                      {m}
                    </p>
                  )),
                )
              : null}
          </div>
        ) : data && data.items && data.items.length > 0 ? (
          <div className={refreshing ? 'results-body is-refreshing' : 'results-body'} aria-busy={refreshing}>
            <div className="results-toolbar">
              <p aria-live="polite" className="results-count">
                {(data.totalItems ?? data.items.length) > 10000
                  ? '10,000+'
                  : (data.totalItems ?? data.items.length).toLocaleString()}{' '}
                result
                {data.totalItems === 1 ? '' : 's'}
                {filtered ? (
                  <>
                    {' · '}
                    <button
                      type="button"
                      className="link-button"
                      onClick={() => go(clearedFilters(state))}
                    >
                      Clear all filters
                    </button>
                  </>
                ) : null}
              </p>
              <ExportButton state={state} total={data.totalItems ?? data.items.length} />
            </div>
            <ResultsList
              items={data.items}
              state={state}
              sortableFields={(data.sortableFields as string[] | undefined) ?? []}
              onSort={(f) => go(withSort(state, f))}
            />
            <Pager
              page={state.pageNumber}
              pageCount={reachablePages}
              buildHref={(p) => href(withPage(state, p))}
              pageSizes={PAGE_SIZES}
              pageSize={state.pageSize}
              buildPageSizeHref={(s) => href(withPageSize(state, s))}
            />
            {(data.totalPages ?? 1) > reachablePages ? (
              <p className="muted">
                Showing the first {MAX_DEEP_PAGE_ITEMS.toLocaleString()} results. Narrow your search
                to see the rest.
              </p>
            ) : null}
          </div>
        ) : (
          <div className="card">
            <p>No providers match. Try removing a filter.</p>
            {filtered ? (
              <p>
                <button type="button" className="btn" onClick={() => go(clearedFilters(state))}>
                  Clear all filters and show everyone
                </button>
              </p>
            ) : null}
            {state.pageNumber > 1 ? (
              <p>
                <Link to={href(withPage(state, 1))}>Back to page 1</Link>
              </p>
            ) : null}
          </div>
        )}
      </section>
    </div>
  )
}
