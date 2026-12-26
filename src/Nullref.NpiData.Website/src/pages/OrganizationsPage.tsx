import { Link, useSearchParams } from 'react-router-dom'
import { BarList } from '../components/charts/BarList'
import { ChartFrame } from '../components/charts/ChartFrame'
import { Pager } from '../components/Pager'
import { SkeletonRows } from '../components/Skeleton'
import { TaxonomyPicker } from '../components/TaxonomyPicker'
import { formatName } from '../lib/format'
import {
  LEADERBOARD_PAGE_SIZE,
  ORGANIZATION_LIMIT_TEXT,
  ORGANIZATION_SOURCE,
  parseLeaderboardParams,
  serializeLeaderboardParams,
} from '../lib/organization'
import type { LeaderboardState } from '../lib/organization'
import { useOrganizationLeaderboard, useSupplyGroups } from '../lib/queries'
import { STATES } from '../lib/states'
import { useDocumentMeta } from '../lib/useDocumentMeta'

export default function OrganizationsPage() {
  const [params, setParams] = useSearchParams()
  const state = parseLeaderboardParams(params)
  const groups = useSupplyGroups()
  const query = useOrganizationLeaderboard({
    taxonomyCode: state.taxonomyCode || undefined,
    group: state.group || undefined,
    state: state.state || undefined,
    pageNumber: state.page,
    pageSize: LEADERBOARD_PAGE_SIZE,
  })
  useDocumentMeta(
    'Organizations by Medicare billing clinicians | NPI Data',
    `Organizations ranked by the clinicians who bill Medicare through them, by specialty and state. ${ORGANIZATION_LIMIT_TEXT}`,
    { canonical: true, noindex: state.page > 1 || !!state.taxonomyCode || !!state.group || !!state.state },
  )
  const change = (next: Partial<LeaderboardState>) =>
    setParams(serializeLeaderboardParams({ ...state, ...next, page: 1 }))
  const href = (page: number) => {
    const q = serializeLeaderboardParams({ ...state, page }).toString()
    return q ? `?${q}` : '?'
  }
  const items = query.data?.items ?? []
  const bars = items.slice(0, 10).map((x) => ({
    label: formatName(x.name),
    value: x.clinicianCount,
    href: `/organization/${x.npi}`,
  }))
  const pageCount = query.data ? Math.max(1, query.data.totalPages) : 1

  return (
    <article>
      <h1>Organizations by clinicians who bill Medicare through them</h1>
      <p className="muted">{ORGANIZATION_LIMIT_TEXT}</p>

      <div className="card" style={{ display: 'grid', gap: '0.75rem', margin: '1rem 0' }}>
        <TaxonomyPicker
          selected={state.taxonomyCode ? [state.taxonomyCode] : []}
          onChange={(codes) => change({ taxonomyCode: codes[codes.length - 1] ?? '', group: '' })}
        />
        <div className="field">
          <label htmlFor="org-group">Specialty group</label>
          <select
            id="org-group"
            value={state.group}
            disabled={!!state.taxonomyCode}
            onChange={(e) => change({ group: e.target.value })}
          >
            <option value="">All groups</option>
            {(groups.data?.items ?? []).map((g) => (
              <option key={g.name} value={g.name}>
                {g.name}
              </option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="org-state">State</label>
          <select id="org-state" value={state.state} onChange={(e) => change({ state: e.target.value })}>
            <option value="">All states</option>
            {STATES.map((s) => (
              <option key={s.code} value={s.code}>
                {s.name}
              </option>
            ))}
          </select>
        </div>
      </div>

      {query.isPending ? (
        <SkeletonRows rows={4} />
      ) : query.error ? (
        <div className="card" role="alert">
          <p>Could not load the organizations.</p>
        </div>
      ) : items.length === 0 ? (
        <p className="muted">
          No organization matches. Only organizations that clinicians in the CMS reassignment data bill through are listed.
        </p>
      ) : (
        <>
          {state.page === 1 ? (
            <ChartFrame
              title="Top 10 on this list"
              subtitle="Clinicians who bill Medicare through each organization."
              sourceKind={ORGANIZATION_SOURCE.kind}
              sourceLabel={ORGANIZATION_SOURCE.label}
              table={{ columns: ['Organization', 'Clinicians'], rows: bars.map((b) => [b.label, b.value]) }}
              summary={`${bars[0]?.label ?? 'The first organization'} has the most clinicians, ${bars[0]?.value.toLocaleString() ?? 0}.`}
            >
              <BarList items={bars} unit="clinicians" />
            </ChartFrame>
          ) : null}
          <p aria-live="polite" className="results-count">
            {query.data.totalItems.toLocaleString()} organization{query.data.totalItems === 1 ? '' : 's'}
          </p>
          <table className="top-services bordered">
            <thead>
              <tr>
                <th scope="col">Organization</th>
                <th scope="col">Location</th>
                <th scope="col">Clinicians</th>
              </tr>
            </thead>
            <tbody>
              {items.map((x) => (
                <tr key={x.npi}>
                  <th scope="row">
                    <Link to={`/organization/${x.npi}`}>{formatName(x.name)}</Link>
                  </th>
                  <td>{[formatName(x.city), x.state].filter(Boolean).join(', ')}</td>
                  <td>{x.clinicianCount.toLocaleString()}</td>
                </tr>
              ))}
            </tbody>
          </table>
          <Pager page={state.page} pageCount={pageCount} buildHref={href} />
        </>
      )}
    </article>
  )
}
