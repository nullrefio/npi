import { lazy, Suspense, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { BarList } from '../components/charts/BarList'
import { ChartFrame } from '../components/charts/ChartFrame'
import { StackedBar100 } from '../components/charts/StackedBar100'
import { Pager } from '../components/Pager'
import { SkeletonRows } from '../components/Skeleton'
import { formatFull } from '../lib/chartScale'
import { formatName } from '../lib/format'
import {
  FLAGS,
  OWNERS_PAGE_SIZE,
  OWNERSHIP_LIMIT_TEXT,
  OWNERSHIP_SOURCES,
  flagLabel,
  ownershipZipPoints,
  parseExplorerParams,
  serializeExplorerParams,
  summaryView,
  typeLabel,
} from '../lib/ownership'
import type { ExplorerState } from '../lib/ownership'
import { useOwners, useOwnershipPoints, useOwnershipSummary, useStateOutlines } from '../lib/queries'
import { FACILITY_TYPE_LABELS } from '../lib/providerView'
import { STATES } from '../lib/states'
import { useDocumentMeta } from '../lib/useDocumentMeta'

const ZipPointLayer = lazy(() => import('../components/charts/ZipPointLayer').then((m) => ({ default: m.ZipPointLayer })))

const [SOURCE] = OWNERSHIP_SOURCES

function FacilityMap({ state }: { state: ExplorerState }) {
  const outlines = useStateOutlines()
  const [unavailable, setUnavailable] = useState(false)
  const query = useOwnershipPoints({ flag: state.flag, facilityType: state.facilityType })
  const points = ownershipZipPoints(query.data?.items ?? [])
  const total = (query.data?.items ?? []).length
  const what = state.flag ? `with an owner CMS marks as ${flagLabel(state.flag).toLowerCase()}` : 'with an organization owner'
  return (
    <ChartFrame
      title="Where the facilities are"
      subtitle={`Enrolled facilities ${what}${state.facilityType ? `, ${typeLabel(state.facilityType).toLowerCase()} only` : ''}, at the center of their ZIP code. A larger circle is more facilities. Only facilities in the facility lookup are placed.`}
      sourceKind={SOURCE.kind}
      sourceLabel={SOURCE.label}
      table={{ columns: ['Location', 'Facilities'], rows: points.map((p) => [p.label, p.count]) }}
      summary={`${formatFull(total)} facilities on the map.`}
      empty={!query.isPending && points.length === 0}
      emptyText="No facilities in the lookup match these choices."
    >
      {query.isPending ? (
        <p className="muted" role="status">Loading map…</p>
      ) : unavailable ? (
        <p className="muted">The map is not available in this browser. Use the Table view.</p>
      ) : (
        <Suspense fallback={<p className="muted" role="status">Loading map…</p>}>
          <ZipPointLayer
            points={points}
            states={outlines.data ?? null}
            label="Enrolled facilities by owner flag, by ZIP code"
            onUnavailable={() => setUnavailable(true)}
          />
        </Suspense>
      )}
    </ChartFrame>
  )
}

export default function OwnershipPage() {
  const [params, setParams] = useSearchParams()
  const state = parseExplorerParams(params)
  const summary = useOwnershipSummary({ facilityType: state.facilityType, state: state.state })
  const owners = useOwners({ flag: state.flag, facilityType: state.facilityType, state: state.state }, state.page, OWNERS_PAGE_SIZE)
  useDocumentMeta(
    'Who owns Medicare-enrolled facilities | NPI Data',
    `Facilities by ownership flag as CMS publishes it: private equity, holding company, REIT, for profit and non-profit. ${OWNERSHIP_LIMIT_TEXT}`,
    { canonical: true, noindex: !!(state.flag || state.facilityType || state.state || state.page > 1) },
  )
  const change = (next: Partial<ExplorerState>) => setParams(serializeExplorerParams({ ...state, ...next, page: 1 }))
  const href = (page: number) => {
    const q = serializeExplorerParams({ ...state, page }).toString()
    return q ? `?${q}` : '?'
  }
  const charts = summary.data ? summaryView(summary.data) : []
  const items = owners.data?.items ?? []
  const bars = items.slice(0, 10).map((x) => ({ label: formatName(x.name) || x.ownerPacId, value: x.facilityCount, href: `/owner/${x.ownerPacId}` }))
  const pageCount = owners.data ? Math.max(1, owners.data.totalPages) : 1

  return (
    <article>
      <h1>Who owns Medicare-enrolled facilities</h1>
      <p className="muted">{OWNERSHIP_LIMIT_TEXT}</p>

      <div className="card" style={{ display: 'grid', gap: '0.75rem', margin: '1rem 0' }}>
        <div className="field">
          <label htmlFor="own-state">State</label>
          <select id="own-state" value={state.state} onChange={(e) => change({ state: e.target.value })}>
            <option value="">All states</option>
            {STATES.map((s) => (
              <option key={s.code} value={s.code}>
                {s.name}
              </option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="own-type">Facility type</label>
          <select id="own-type" value={state.facilityType} onChange={(e) => change({ facilityType: e.target.value })}>
            <option value="">All types</option>
            {Object.entries(FACILITY_TYPE_LABELS).map(([value, label]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="own-flag">Owner flag (map and owners list)</label>
          <select id="own-flag" value={state.flag} onChange={(e) => change({ flag: e.target.value })}>
            <option value="">Any organization owner</option>
            {FLAGS.map((f) => (
              <option key={f.value} value={f.value}>
                {f.label}
              </option>
            ))}
          </select>
        </div>
      </div>

      <h2>How CMS answered, by flag</h2>
      {summary.isPending ? (
        <SkeletonRows rows={4} />
      ) : summary.error ? (
        <div className="card" role="alert">
          <p>Could not load the ownership counts.</p>
        </div>
      ) : summary.data.facilityCount === 0 ? (
        <p className="muted">No enrolled facility matches these choices.</p>
      ) : (
        <>
          <p className="muted" aria-live="polite">
            {formatFull(summary.data.facilityCount)} enrolled facilit{summary.data.facilityCount === 1 ? 'y' : 'ies'}. Each bar splits one facility type into yes, no and not published; “not published” means CMS has no answer for any organization owner of the facility.
          </p>
          {charts.map((c) => (
            <ChartFrame
              key={c.flag}
              title={c.label}
              subtitle="Facilities where an organization owner is marked yes, where CMS answered no, and where it published no answer."
              sourceKind={SOURCE.kind}
              sourceLabel={SOURCE.label}
              table={c.table}
              summary={c.summary}
              empty={c.rows.length === 0}
            >
              <div className="small-multiples">
                {c.rows.map((r) => (
                  <div key={r.type} className="small-multiple">
                    <p className="small-multiple-label">
                      {r.label} <span className="muted">({formatFull(r.total)})</span>
                    </p>
                    <StackedBar100 segments={r.segments} unit="facilities" />
                  </div>
                ))}
              </div>
            </ChartFrame>
          ))}
        </>
      )}

      <FacilityMap state={state} />

      <h2>Organization owners</h2>
      {owners.isPending ? (
        <SkeletonRows rows={4} />
      ) : owners.error ? (
        <div className="card" role="alert">
          <p>Could not load the owners.</p>
        </div>
      ) : items.length === 0 ? (
        <p className="muted">No organization owner matches these choices.</p>
      ) : (
        <>
          {state.page === 1 ? (
            <ChartFrame
              title="Top 10 owners on this list"
              subtitle="Facilities CMS lists each organization on, in any role."
              sourceKind={SOURCE.kind}
              sourceLabel={SOURCE.label}
              table={{ columns: ['Owner', 'Facilities'], rows: bars.map((b) => [b.label, b.value]) }}
              summary={`${bars[0]?.label ?? 'The first owner'} is listed on the most facilities, ${formatFull(bars[0]?.value ?? 0)}.`}
            >
              <BarList items={bars} unit="facilities" />
            </ChartFrame>
          ) : null}
          <p aria-live="polite" className="results-count">
            {formatFull(owners.data.totalItems)} organization{owners.data.totalItems === 1 ? '' : 's'}
          </p>
          <table className="top-services bordered">
            <thead>
              <tr>
                <th scope="col">Owner</th>
                <th scope="col">Facilities</th>
                <th scope="col">Facility types</th>
                <th scope="col">CMS flags</th>
              </tr>
            </thead>
            <tbody>
              {items.map((x) => {
                const flags = [
                  x.isPrivateEquity && 'Private equity',
                  x.isHoldingCompany && 'Holding company',
                  x.isReit && 'REIT',
                  x.isForProfit && 'For profit',
                  x.isNonProfit && 'Non-profit',
                ].filter(Boolean) as string[]
                return (
                  <tr key={x.ownerPacId}>
                    <th scope="row">
                      <Link to={`/owner/${x.ownerPacId}`}>{formatName(x.name) || x.ownerPacId}</Link>
                    </th>
                    <td>{formatFull(x.facilityCount)}</td>
                    <td>{x.types.map((t) => `${typeLabel(t.facilityType)} (${formatFull(t.count)})`).join(', ')}</td>
                    <td>{flags.length > 0 ? flags.join(', ') : <span className="muted">None marked yes</span>}</td>
                  </tr>
                )
              })}
            </tbody>
          </table>
          <Pager page={state.page} pageCount={pageCount} buildHref={href} />
        </>
      )}
      <p className="muted fine">
        A role is not always an ownership stake: CMS also lists officers, directors and managers. Open an owner to see its role at each facility. People who own facilities are not listed here.
      </p>
    </article>
  )
}
