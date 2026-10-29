import { lazy, Suspense } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { ChangeEntry } from '../components/RecordHistory'
import { SkeletonRows } from '../components/Skeleton'
import type { ProviderChangeType } from '../lib/api'
import {
  CHANGES_PAGE_SIZE,
  FEED_TYPES,
  nextState,
  parseChangesParams,
  previousState,
  serializeChangesParams,
  typeLabel,
  withFilters,
} from '../lib/changes'
import { useChangeFeed } from '../lib/queries'
import { STATES } from '../lib/states'
import { useDocumentMeta } from '../lib/useDocumentMeta'

const WeeklyChangesChart = lazy(() => import('../components/InsightSections').then((m) => ({ default: m.WeeklyChangesChart })))

/** Public "recent changes": the newest detected changes to provider records, filtered by type and practice state, paged with Next and Previous. */
export default function ChangesPage() {
  const [params, setParams] = useSearchParams()
  const state = parseChangesParams(params)
  const feed = useChangeFeed({ changeTypes: state.types, states: state.state ? [state.state] : [], before: state.before, limit: CHANGES_PAGE_SIZE })
  useDocumentMeta(
    'Recent changes to provider records | NPI Data',
    'The newest changes detected in the NPPES registry, the OIG exclusions list and Medicare lists, filtered by type and state.',
  )

  const href = (s: typeof state) => {
    const q = serializeChangesParams(s).toString()
    return q ? `/changes?${q}` : '/changes'
  }
  const previous = previousState(state)
  const nextCursor = feed.data?.nextBeforeSequence ?? null
  const toggleType = (type: ProviderChangeType) => {
    const types = state.types.includes(type) ? state.types.filter((t) => t !== type) : [...state.types, type]
    setParams(serializeChangesParams(withFilters(types, state.state)))
  }

  return (
    <article className="prose">
      <h1>Recent changes</h1>
      <p>
        What this site detected when it loaded new data: a provider deactivated, a name or address
        changed, an entry added to or removed from the OIG exclusions list, a Medicare revocation or
        opt-out. Each entry is a dated fact about a public record. The date is when we saw the change.
        Corrections go to the source: <Link to="/removal">corrections and removal</Link>. To follow
        a list of NPIs in your own software, use the <Link to="/documentation">change feed API</Link>.
      </p>

      <Suspense fallback={null}>
        <WeeklyChangesChart />
      </Suspense>

      <form className="changes-filters" onSubmit={(e) => e.preventDefault()}>
        <label>
          Practice state{' '}
          <select
            value={state.state}
            onChange={(e) => setParams(serializeChangesParams(withFilters(state.types, e.target.value)))}
          >
            <option value="">All states</option>
            {STATES.map((s) => (
              <option key={s.code} value={s.code}>
                {s.name}
              </option>
            ))}
          </select>
        </label>
        <fieldset>
          <legend>Type</legend>
          {FEED_TYPES.map((t) => (
            <label key={t} className="check">
              <input type="checkbox" checked={state.types.includes(t)} onChange={() => toggleType(t)} /> {typeLabel(t)}
            </label>
          ))}
        </fieldset>
      </form>

      {feed.isPending ? (
        <SkeletonRows />
      ) : feed.isError ? (
        <p role="alert">The changes could not be loaded. Try again in a moment.</p>
      ) : feed.data.items.length === 0 ? (
        <p>
          No changes match. Changes are recorded from the second data load on, and kept for 24 months.
        </p>
      ) : (
        <ul className="plain-list change-list">
          {feed.data.items.map((c) => (
            <ChangeEntry key={c.sequence} change={c} showNpi />
          ))}
        </ul>
      )}

      <nav className="pager" aria-label="Change pages">
        <div className="pager-numbers">
          {previous ? (
            <Link className="page-link" to={href(previous)} rel="prev">
              Newer
            </Link>
          ) : (
            <span className="page-link is-disabled" aria-disabled="true">
              Newer
            </span>
          )}
          {nextCursor !== null ? (
            <Link className="page-link" to={href(nextState(state, nextCursor))} rel="next">
              Older
            </Link>
          ) : (
            <span className="page-link is-disabled" aria-disabled="true">
              Older
            </span>
          )}
        </div>
      </nav>
    </article>
  )
}
