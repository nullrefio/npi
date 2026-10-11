import { Link } from 'react-router-dom'
import type { ProviderChange } from '../lib/api'
import { HISTORY_OPEN_LIMIT, changeSource, typeLabel } from '../lib/changes'
import { formatDate } from '../lib/format'

/** One dated entry: the type, what changed (the API's neutral summary) and where to check it. */
export function ChangeEntry({ change, showNpi = false }: { change: ProviderChange; showNpi?: boolean }) {
  const source = changeSource(change)
  return (
    <li className="change-entry">
      <span className="change-date">{formatDate(change.detectedTimestamp)}</span>
      <span className="change-type">{typeLabel(change.changeType)}</span>
      <span className="change-summary">{change.summary}</span>{' '}
      <a className="fine" href={source.url} target="_blank" rel="noreferrer">
        {source.label}
      </a>
      {showNpi ? (
        <>
          {' '}
          <Link className="fine" to={`/provider/${change.npi}`}>
            NPI {change.npi}
          </Link>
        </>
      ) : null}
    </li>
  )
}

/**
 * "Record history": the changes our importers detected in the last 24 months, newest first. Open when there are a few, collapsed when
 * there are more than {@link HISTORY_OPEN_LIMIT}. Nothing renders when there are none: no entries says nothing either way.
 */
export function RecordHistory({ items }: { items: ProviderChange[] }) {
  if (items.length === 0) return null
  return (
    <details className="panel span-2 record-history" open={items.length <= HISTORY_OPEN_LIMIT}>
      <summary>Record history ({items.length})</summary>
      <p className="muted fine">
        Changes this site detected when it loaded new data, newest first. The date is when we saw the
        change, not when the source says it happened. Only the last 24 months are kept.
      </p>
      <ul className="plain-list change-list">
        {items.map((c) => (
          <ChangeEntry key={c.sequence} change={c} />
        ))}
      </ul>
    </details>
  )
}
