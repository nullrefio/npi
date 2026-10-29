import { lazy, Suspense, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { BarList } from '../components/charts/BarList'
import { ChartFrame } from '../components/charts/ChartFrame'
import { StatTile } from '../components/charts/StatTile'
import { SkeletonRows } from '../components/Skeleton'
import { SourceNote } from '../components/SourceNote'
import { ApiError } from '../lib/api'
import { OWNERSHIP_LIMIT_TEXT, OWNERSHIP_SOURCES, ownerView } from '../lib/ownership'
import { useOwner, useStateOutlines } from '../lib/queries'
import { useDocumentMeta } from '../lib/useDocumentMeta'

const ZipPointLayer = lazy(() => import('../components/charts/ZipPointLayer').then((m) => ({ default: m.ZipPointLayer })))

const [SOURCE] = OWNERSHIP_SOURCES

function Map({ view }: { view: ReturnType<typeof ownerView> }) {
  const outlines = useStateOutlines()
  const [unavailable, setUnavailable] = useState(false)
  if (view.mapPoints.length === 0) return null
  return (
    <ChartFrame
      title="Where they are"
      subtitle="Facilities in the facility lookup, at the center of their ZIP code. Other facilities have no location here."
      sourceKind={SOURCE.kind}
      sourceLabel={SOURCE.label}
      table={{ columns: ['Location', 'Facilities'], rows: view.mapPoints.map((p) => [p.label, p.count]) }}
      summary={`${view.mapPoints.length} places on the map.`}
    >
      {unavailable ? (
        <p className="muted">The map is not available in this browser. Use the Table view.</p>
      ) : (
        <Suspense fallback={<p className="muted" role="status">Loading map…</p>}>
          <ZipPointLayer
            points={view.mapPoints}
            states={outlines.data ?? null}
            label={`Facilities CMS lists ${view.name} on, by ZIP code`}
            onUnavailable={() => setUnavailable(true)}
          />
        </Suspense>
      )}
    </ChartFrame>
  )
}

export default function OwnerPage() {
  const { pacId = '' } = useParams()
  const query = useOwner(pacId)
  const view = query.data ? ownerView(query.data) : null
  useDocumentMeta(
    view ? view.title : 'Owner | NPI Data',
    view ? view.description : 'An organization CMS lists as an owner of Medicare-enrolled facilities.',
    { canonical: true, noindex: !view },
  )

  const wellFormed = /^\d{1,10}$/.test(pacId)
  if (wellFormed && query.isPending) return <SkeletonRows rows={4} />
  if (!wellFormed || query.error || !query.data || !view) {
    const e = query.error instanceof ApiError ? query.error : null
    const missing = !wellFormed || e?.status === 404
    return (
      <section className="card" role="alert">
        <h1>{missing ? 'No organization owner with this ID' : 'Could not load this owner'}</h1>
        <p>
          {missing
            ? 'CMS lists no organization owner with this ID. People who own facilities do not have a page.'
            : (e?.message ?? 'Please try again.')}
        </p>
        <p>
          <Link to="/ownership">Who owns Medicare-enrolled facilities</Link>
        </p>
      </section>
    )
  }

  const o = query.data
  return (
    <article>
      <p className="crumbs">
        <Link to="/ownership">← Ownership</Link>
      </p>
      <header className="profile-hero">
        <div className="profile-id">
          <span className="kicker">Organization owner</span>
          <h1>{view.name}</h1>
          <p className="muted" style={{ margin: '0.4rem 0 0' }}>PAC ID {o.ownerPacId}</p>
        </div>
      </header>
      <p style={{ marginTop: '0.75rem' }}>{view.statement}</p>
      <p className="muted">{OWNERSHIP_LIMIT_TEXT}</p>
      {view.flags.length > 0 ? (
        <p>
          {view.flags.map((x) => (
            <span key={x} className="badge badge-sky" style={{ marginRight: '0.35rem' }}>
              {x}
            </span>
          ))}
          <span className="muted fine"> As CMS marks this organization on at least one facility.</span>
        </p>
      ) : null}

      <div className="stat-row">
        {view.tiles.map((t) => (
          <StatTile key={t.label} value={t.value} label={t.label} />
        ))}
      </div>

      <ChartFrame
        title="Facilities by state"
        subtitle="Facilities CMS lists this organization on, by the state of the enrollment."
        sourceKind={SOURCE.kind}
        sourceLabel={SOURCE.label}
        table={view.stateTable}
        summary={view.stateSummary}
        empty={view.states.length === 0}
      >
        <BarList items={view.states} maxItems={12} unit="facilities" />
      </ChartFrame>

      <Map view={view} />

      <section className="panel" style={{ marginTop: '1.25rem' }} aria-label="Facilities">
        <h2>Facilities</h2>
        {view.groups.map((g) => (
          <div key={g.type}>
            <h3>{g.label}</h3>
            <table className="top-services">
              <thead>
                <tr>
                  <th scope="col">Facility</th>
                  <th scope="col">State</th>
                  <th scope="col">Role</th>
                  <th scope="col">Share</th>
                  <th scope="col">Since</th>
                </tr>
              </thead>
              <tbody>
                {g.rows.map((r) => (
                  <tr key={r.key}>
                    <th scope="row">{r.ccn ? <Link to={`/facility/${encodeURIComponent(r.ccn)}`}>{r.name}</Link> : r.name}</th>
                    <td>{r.place}</td>
                    <td>
                      {r.role}
                      {r.isFinancialInterest ? null : <span className="muted"> · not an ownership interest</span>}
                    </td>
                    <td>{r.percent || <span className="muted">Not stated</span>}</td>
                    <td>{r.since || <span className="muted">Not stated</span>}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ))}
        {view.truncated ? <p className="muted fine">Showing the first rows only; the counts above cover all of them.</p> : null}
        <SourceNote kind={OWNERSHIP_SOURCES[0].kind} label={OWNERSHIP_SOURCES[0].label} />
        <SourceNote kind={OWNERSHIP_SOURCES[1].kind} label={OWNERSHIP_SOURCES[1].label} />
        <p className="muted fine">A facility without a link has no page here yet. An enrollment can list the same organization in more than one role.</p>
      </section>
    </article>
  )
}
