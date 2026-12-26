import { useState } from 'react'
import { Link } from 'react-router-dom'
import { ExternalLink } from '../components/ExternalLink'
import { formatDate } from '../lib/format'
import { useSourceCatalog } from '../lib/queries'
import { FRESHNESS_FILTERS, filterCatalog, keyLabel, matchedPercent, stateLabel } from '../lib/sourceCatalog'
import type { FreshnessFilter } from '../lib/sourceCatalog'
import { useDocumentMeta } from '../lib/useDocumentMeta'

/** An element id for a group heading: its title in lower case with dashes. */
const groupId = (title: string) => `group-${title.toLowerCase().replace(/[^a-z0-9]+/g, '-')}`

/** Every data source the site loads: who publishes it, what it can and cannot say, how it is matched, how often it refreshes and when we last loaded it. */
export default function SourcesPage() {
  const catalog = useSourceCatalog()
  const [search, setSearch] = useState('')
  const [filter, setFilter] = useState<FreshnessFilter>('all')
  useDocumentMeta(
    'Data sources | NPI Data',
    'Every public data source behind this site: the publisher, what it covers, how often it refreshes and when it was last loaded.',
  )

  const groups = catalog.data ? filterCatalog(catalog.data, search, filter) : []

  return (
    <article className="prose">
      <h1>Data sources</h1>
      <p>
        Everything on this site comes from public files. This page lists each one, who publishes it,
        what it can and cannot say, and when we last loaded it. The same list is available as JSON at{' '}
        <Link to="/documentation">
          <code>/api/v1/source</code>
        </Link>
        . For how matching works, read <Link to="/about">about the data</Link>.
      </p>

      {catalog.isLoading ? <p role="status">Loading the source list…</p> : null}
      {catalog.isError ? <p role="alert">The source list could not be loaded. Try again in a moment.</p> : null}

      {catalog.data ? (
        <>
          <p className="muted">
            {catalog.data.sourceCount} sources, {catalog.data.loadedCount} loaded
            {catalog.data.staleCount > 0 ? `, ${catalog.data.staleCount} overdue for a refresh` : ''}.
          </p>
          <form className="changes-filters" onSubmit={(e) => e.preventDefault()}>
            <label>
              Search{' '}
              <input type="search" value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Name or publisher" />
            </label>
            <label>
              Show{' '}
              <select value={filter} onChange={(e) => setFilter(e.target.value as FreshnessFilter)}>
                {FRESHNESS_FILTERS.map((f) => (
                  <option key={f.value} value={f.value}>
                    {f.label}
                  </option>
                ))}
              </select>
            </label>
          </form>
          {groups.length === 0 ? <p>No source matches.</p> : null}
          {groups.map((group) => (
            <section key={group.title} aria-labelledby={groupId(group.title)}>
              <h2 id={groupId(group.title)}>{group.title}</h2>
              {group.value ? <p className="muted">{group.value}</p> : null}
              <div className="data-table-wrap">
                <table className="data-table">
                  <thead>
                    <tr>
                      <th scope="col">Source</th>
                      <th scope="col">What it says</th>
                      <th scope="col">Refresh</th>
                      <th scope="col">Last loaded</th>
                    </tr>
                  </thead>
                  <tbody>
                    {group.sources.map((s) => (
                      <tr key={s.kind}>
                        <th scope="row">
                          {s.officialUrl ? (
                            <ExternalLink href={s.officialUrl}>{s.name}</ExternalLink>
                          ) : (
                            s.name
                          )}
                          <div className="muted">{s.publisher}</div>
                        </th>
                        <td>
                          {s.coverage}
                          {keyLabel(s.keyedBy) ? <div className="muted">{keyLabel(s.keyedBy)}</div> : null}
                          {matchedPercent(s.matchedShare) ? <div className="muted">{matchedPercent(s.matchedShare)} of rows matched</div> : null}
                        </td>
                        <td>{s.updateSchedule}</td>
                        <td>
                          {s.lastLoadedTimestamp ? formatDate(s.lastLoadedTimestamp) : '—'}
                          <div className="muted">{stateLabel(s)}</div>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </section>
          ))}
        </>
      ) : null}
    </article>
  )
}
