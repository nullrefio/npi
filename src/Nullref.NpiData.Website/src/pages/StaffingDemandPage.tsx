import { useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { BarList } from '../components/charts/BarList'
import { ChartFrame } from '../components/charts/ChartFrame'
import { StatTile } from '../components/charts/StatTile'
import { Pager } from '../components/Pager'
import { SkeletonRows } from '../components/Skeleton'
import { SourceNote } from '../components/SourceNote'
import { ApiError, fetchStaffingHospitals, fetchStaffingNursingHomes } from '../lib/api'
import type { HospitalStaffing, NursingHomeStaffing } from '../lib/api'
import { saveCsv } from '../lib/bulk'
import { formatFull } from '../lib/chartScale'
import { formatDollars, quarterLabel } from '../lib/facilityStaffing'
import { formatName } from '../lib/format'
import { useStaffingHospitals, useStaffingNursingHomes, useStaffingSummary } from '../lib/queries'
import {
  HOSPITAL_SORTS,
  NURSING_HOME_SORTS,
  OUTLIER_NOTE,
  OUTLIER_PAGE_SIZE,
  OUTLIER_PERCENT,
  OWNER_FLAG_OPTIONS,
  STAFFING_EXPORT_MAX_ROWS,
  STAFFING_LIMIT_TEXT,
  STAFFING_PAGE_SIZE,
  STAFFING_SOURCES,
  asOfText,
  headlineTiles,
  hospitalName,
  hospitalsCsv,
  nursingHomeName,
  nursingHomesCsv,
  ownerFlagsText,
  parseStaffingParams,
  serializeStaffingParams,
  sharePercent,
  sortOrder,
  stateBars,
  trendText,
} from '../lib/staffing'
import type { StaffingState, StaffingTab } from '../lib/staffing'
import { STATES } from '../lib/states'
import { useDocumentMeta } from '../lib/useDocumentMeta'

const TABS: { value: StaffingTab; label: string }[] = [
  { value: 'hospitals', label: 'Hospitals' },
  { value: 'nursing-homes', label: 'Nursing homes' },
]

/** "Export CSV" for the list on screen: the same rows the page filters to, up to the cap. Over the cap it explains and suggests a state instead of downloading. */
function StaffingExportButton({ state, total }: { state: StaffingState; total: number }) {
  const [busy, setBusy] = useState(false)
  const [message, setMessage] = useState<{ kind: 'cap' | 'error'; text: string } | null>(null)

  const run = async () => {
    if (busy) return
    if (total > STAFFING_EXPORT_MAX_ROWS) {
      setMessage({
        kind: 'cap',
        text: `Exports hold at most ${formatFull(STAFFING_EXPORT_MAX_ROWS)} rows and this list has ${formatFull(total)}. Choose a state to narrow it, then export again.`,
      })
      return
    }
    setMessage(null)
    setBusy(true)
    try {
      const order = sortOrder(state.tab, state.sort)
      const filters = { state: state.state, order, ownerFlag: state.ownerFlag, chainId: state.chainId }
      const fetchPage = state.tab === 'hospitals' ? fetchStaffingHospitals : fetchStaffingNursingHomes
      const pages = Math.max(1, Math.ceil(total / OUTLIER_PAGE_SIZE))
      const parts: (HospitalStaffing | NursingHomeStaffing)[] = []
      for (let page = 1; page <= pages; page++) parts.push(...(await fetchPage(filters, page, OUTLIER_PAGE_SIZE)).items)
      if (state.tab === 'hospitals') parts.push(...(await fetchStaffingHospitals({ ...filters, outliers: true }, 1, OUTLIER_PAGE_SIZE)).items)
      const csv = state.tab === 'hospitals' ? hospitalsCsv(parts as HospitalStaffing[]) : nursingHomesCsv(parts as NursingHomeStaffing[])
      saveCsv(csv, `${state.tab === 'hospitals' ? 'hospital-contract-labor' : 'nursing-home-contract-hours'}${state.state ? `-${state.state.toLowerCase()}` : ''}.csv`)
    } catch (e) {
      setMessage({ kind: 'error', text: e instanceof ApiError ? e.message : 'The export failed. Try again.' })
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="export-csv">
      <button type="button" className="btn btn-quiet" aria-busy={busy} onClick={run}>
        {busy ? 'Preparing CSV…' : 'Export CSV'}
      </button>
      {message ? (
        <p role={message.kind === 'error' ? 'alert' : 'status'} className={message.kind === 'error' ? 'field-error' : 'muted'}>
          {message.text}
        </p>
      ) : null}
    </div>
  )
}

function OwnerCell({ row }: { row: HospitalStaffing | NursingHomeStaffing }) {
  return (
    <>
      <span>{ownerFlagsText(row)}</span>
      {row.flaggedOwners.length > 0 ? (
        <ul className="plain-list">
          {row.flaggedOwners.map((o) => (
            <li key={o.ownerPacId}>
              <Link to={`/owner/${o.ownerPacId}`}>{formatName(o.name) || o.ownerPacId}</Link>
            </li>
          ))}
        </ul>
      ) : null}
    </>
  )
}

function HospitalTable({ rows, ranked }: { rows: HospitalStaffing[]; ranked: boolean }) {
  return (
    <div className="table-scroll">
      <table className="top-services bordered cards-sm">
        <thead>
          <tr>
            {ranked ? <th scope="col">Rank</th> : null}
            <th scope="col">Hospital</th>
            <th scope="col">Type of control</th>
            <th scope="col">Beds</th>
            <th scope="col">Contract labor</th>
            <th scope="col">Share</th>
            <th scope="col">Stars</th>
            <th scope="col">Owners CMS marks</th>
          </tr>
        </thead>
        <tbody>
          {rows.map((r) => (
            <tr key={r.ccn}>
              {ranked ? <td data-label="Rank">{r.rank}</td> : null}
              <td data-label="Hospital" className="svc-desc">
                <Link to={`/facility/${r.ccn}`}>{hospitalName(r)}</Link>
                <div className="muted fine">{[formatName(r.city), r.state].filter(Boolean).join(', ')}</div>
                {r.note ? <div className="muted fine">{r.note}</div> : null}
              </td>
              <td data-label="Type of control">{r.typeOfControl ?? ''}</td>
              <td data-label="Beds">{r.beds == null ? '' : formatFull(r.beds)}</td>
              <td data-label="Contract labor">{formatDollars(r.contractLabor) || '$0'}</td>
              <td data-label="Share">{sharePercent(r.contractLaborShare)}</td>
              <td data-label="Stars">{r.starRating ?? ''}</td>
              <td data-label="Owners CMS marks">
                <OwnerCell row={r} />
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

function NursingHomeTable({ rows }: { rows: NursingHomeStaffing[] }) {
  return (
    <div className="table-scroll">
      <table className="top-services bordered cards-sm">
        <thead>
          <tr>
            <th scope="col">Rank</th>
            <th scope="col">Nursing home</th>
            <th scope="col">Contract share of hours</th>
            <th scope="col">Trend</th>
            <th scope="col">Turnover</th>
            <th scope="col">Staffing rating</th>
            <th scope="col">Chain</th>
            <th scope="col">Owners CMS marks</th>
          </tr>
        </thead>
        <tbody>
          {rows.map((r) => (
            <tr key={r.ccn}>
              <td data-label="Rank">{r.rank}</td>
              <td data-label="Nursing home" className="svc-desc">
                <Link to={`/facility/${r.ccn}`}>{nursingHomeName(r)}</Link>
                <div className="muted fine">{[r.state, r.certifiedBeds == null ? '' : `${formatFull(r.certifiedBeds)} certified beds`].filter(Boolean).join(', ')}</div>
              </td>
              <td data-label="Contract share of hours">
                {sharePercent(r.contractShare)}
                <div className="muted fine">{quarterLabel(r.quarter)}</div>
              </td>
              <td data-label="Trend">{trendText(r) || <span className="muted">One quarter</span>}</td>
              <td data-label="Turnover">{r.totalNursingTurnover == null ? '' : `${formatFull(r.totalNursingTurnover)}%`}</td>
              <td data-label="Staffing rating">{r.staffingRating ?? ''}</td>
              <td data-label="Chain">
                {r.chainId ? (
                  <Link to={`?${serializeStaffingParams({ tab: 'nursing-homes', state: '', sort: '', ownerFlag: '', chainId: r.chainId, page: 1 }).toString()}`}>
                    {formatName(r.chainName) || `Chain ${r.chainId}`}
                  </Link>
                ) : (
                  ''
                )}
              </td>
              <td data-label="Owners CMS marks">
                <OwnerCell row={r} />
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

function Failure({ what }: { what: string }) {
  return (
    <div className="card" role="alert">
      <p>Could not load {what}.</p>
    </div>
  )
}

export default function StaffingDemandPage() {
  const [params, setParams] = useSearchParams()
  const state = parseStaffingParams(params)
  const hospitalsTab = state.tab === 'hospitals'
  const summary = useStaffingSummary(state.state)
  const filters = { state: state.state, order: sortOrder(state.tab, state.sort), ownerFlag: state.ownerFlag, chainId: state.chainId }
  const hospitals = useStaffingHospitals(filters, state.page, STAFFING_PAGE_SIZE, hospitalsTab)
  const outliers = useStaffingHospitals({ state: state.state, order: filters.order, outliers: true }, 1, OUTLIER_PAGE_SIZE, hospitalsTab)
  const homes = useStaffingNursingHomes(filters, state.page, STAFFING_PAGE_SIZE, !hospitalsTab)
  useDocumentMeta(
    'Contract labor in hospitals and nursing homes | NPI Data',
    `Hospitals ranked by the contract labor share of their Medicare cost report and nursing homes by the contract share of nursing hours, as CMS publishes them. ${STAFFING_LIMIT_TEXT}`,
    { canonical: true, noindex: !!(state.state || state.sort || state.ownerFlag || state.chainId || state.page > 1 || !hospitalsTab) },
  )

  const change = (next: Partial<StaffingState>) => setParams(serializeStaffingParams({ ...state, ...next, page: 1 }))
  const href = (page: number) => {
    const q = serializeStaffingParams({ ...state, page }).toString()
    return q ? `?${q}` : '?'
  }
  const source = hospitalsTab ? STAFFING_SOURCES.hospitals : STAFFING_SOURCES.nursingHomes
  const tiles = summary.data ? headlineTiles(summary.data, state.tab) : []
  const bars = summary.data && !state.state ? stateBars(summary.data, state.tab) : null
  const list = hospitalsTab ? hospitals : homes
  const hospitalRows = hospitals.data?.items ?? []
  const homeRows = homes.data?.items ?? []
  const outlierRows = outliers.data?.items ?? []
  const pageBars = (hospitalsTab ? hospitalRows.map((r) => ({ label: hospitalName(r), value: Math.round(r.contractLaborShare * 1000) / 10, href: `/facility/${r.ccn}` })) : homeRows.map((r) => ({ label: nursingHomeName(r), value: Math.round(r.contractShare * 1000) / 10, href: `/facility/${r.ccn}` }))).slice(0, 10)
  const total = list.data?.totalItems ?? 0
  const pageCount = list.data ? Math.max(1, list.data.totalPages) : 1
  const sorts = hospitalsTab ? HOSPITAL_SORTS : NURSING_HOME_SORTS

  return (
    <article>
      <h1>Contract labor in hospitals and nursing homes</h1>
      <p className="muted">{STAFFING_LIMIT_TEXT}</p>

      <div className="card" style={{ display: 'grid', gap: '0.75rem', margin: '1rem 0' }}>
        <div className="field">
          <label htmlFor="staff-state">State</label>
          <select id="staff-state" value={state.state} onChange={(e) => change({ state: e.target.value })}>
            <option value="">All states</option>
            {STATES.map((s) => (
              <option key={s.code} value={s.code}>
                {s.name}
              </option>
            ))}
          </select>
        </div>
      </div>

      <div className="chips" role="tablist" aria-label="Facility kind">
        {TABS.map((t) => (
          <button
            key={t.value}
            type="button"
            role="tab"
            id={`staff-tab-${t.value}`}
            aria-selected={state.tab === t.value}
            aria-controls="staff-panel"
            className={state.tab === t.value ? 'chip is-on' : 'chip'}
            onClick={() => setParams(serializeStaffingParams({ ...state, tab: t.value, sort: '', ownerFlag: '', chainId: 0, page: 1 }))}
          >
            {t.label}
          </button>
        ))}
      </div>

      <div id="staff-panel" role="tabpanel" aria-labelledby={`staff-tab-${state.tab}`}>
        <h2>{hospitalsTab ? 'Hospitals' : 'Nursing homes'}{state.state ? `, ${STATES.find((s) => s.code === state.state)?.name ?? state.state}` : ''}</h2>
        {summary.isPending ? (
          <SkeletonRows rows={2} />
        ) : summary.error ? (
          <Failure what="the staffing figures" />
        ) : (
          <>
            <div className="stat-row">
              {tiles.map((t) => (
                <StatTile key={t.label} value={t.value} label={t.label} delta={t.delta} />
              ))}
            </div>
            <p className="muted fine">{asOfText(summary.data, state.tab)}</p>
          </>
        )}

        {bars ? (
          <ChartFrame
            title={hospitalsTab ? 'States with the highest median contract labor share' : 'States with the highest median contract share of nursing hours'}
            subtitle="The median over the facilities CMS lists in the state, for states with at least five. A median describes the files, not any one facility."
            sourceKind={source.kind}
            sourceLabel={source.label}
            table={bars.table}
            summary={bars.summary}
            empty={bars.items.length === 0}
            emptyText="No state has enough facilities for a median."
          >
            <BarList items={bars.items} unit="% median" formatValue={(v) => `${formatFull(v)}%`} />
          </ChartFrame>
        ) : null}

        <div className="card" style={{ display: 'grid', gap: '0.75rem', margin: '1rem 0' }}>
          <div className="field">
            <label htmlFor="staff-sort">Sort by</label>
            <select id="staff-sort" value={state.sort} onChange={(e) => change({ sort: e.target.value })}>
              {sorts.map((s) => (
                <option key={s.value} value={s.value}>
                  {s.label}
                </option>
              ))}
            </select>
          </div>
          {!hospitalsTab ? (
            <div className="field">
              <label htmlFor="staff-owner">Owner flag</label>
              <select id="staff-owner" value={state.ownerFlag} onChange={(e) => change({ ownerFlag: e.target.value })}>
                {OWNER_FLAG_OPTIONS.map((o) => (
                  <option key={o.value} value={o.value}>
                    {o.label}
                  </option>
                ))}
              </select>
            </div>
          ) : null}
          {!hospitalsTab && state.chainId ? (
            <p className="muted">
              Only the homes of one chain. <Link to={`?${serializeStaffingParams({ ...state, chainId: 0, page: 1 }).toString()}`}>Show all chains</Link>
            </p>
          ) : null}
        </div>

        {list.isPending ? (
          <SkeletonRows rows={4} />
        ) : list.error ? (
          <Failure what={hospitalsTab ? 'the hospitals' : 'the nursing homes'} />
        ) : total === 0 && (!hospitalsTab || outlierRows.length === 0) ? (
          <p className="muted">No {hospitalsTab ? 'hospital cost report' : 'nursing home'} matches these choices.</p>
        ) : (
          <>
            {pageBars.length > 0 && state.page === 1 ? (
              <ChartFrame
                title="Highest shares on this list"
                subtitle={hospitalsTab ? 'Contract labor over salaries plus contract labor, latest cost report of each hospital.' : 'Contract hours over employee plus contract hours of nurses and aides, latest quarter.'}
                sourceKind={source.kind}
                sourceLabel={source.label}
                table={{ columns: [hospitalsTab ? 'Hospital' : 'Nursing home', 'Share (%)'], rows: pageBars.map((b) => [b.label, b.value]) }}
                summary={`${pageBars[0].label} has the highest share on this list, ${formatFull(pageBars[0].value)}%.`}
              >
                <BarList items={pageBars} unit="%" formatValue={(v) => `${formatFull(v)}%`} />
              </ChartFrame>
            ) : null}
            <div className="results-bar" style={{ display: 'flex', flexWrap: 'wrap', gap: '0.75rem', alignItems: 'center', justifyContent: 'space-between' }}>
              <p aria-live="polite" className="results-count">
                {formatFull(total)} {hospitalsTab ? `hospital${total === 1 ? '' : 's'} ranked` : `nursing home${total === 1 ? '' : 's'}`}
              </p>
              <StaffingExportButton state={state} total={total} />
            </div>
            {hospitalsTab ? <HospitalTable rows={hospitalRows} ranked /> : <NursingHomeTable rows={homeRows} />}
            <Pager page={state.page} pageCount={pageCount} buildHref={href} />
          </>
        )}

        {hospitalsTab && outlierRows.length > 0 ? (
          <section className="staff-outliers" aria-labelledby="staff-outliers">
            <h2 id="staff-outliers">Reports above {OUTLIER_PERCENT}%, listed apart</h2>
            <p className="muted">{OUTLIER_NOTE}</p>
            <p aria-live="polite" className="results-count">
              {formatFull(outliers.data?.totalItems ?? outlierRows.length)} report{outlierRows.length === 1 ? '' : 's'}, not ranked
              {(outliers.data?.totalItems ?? 0) > outlierRows.length ? `; the first ${formatFull(outlierRows.length)} are shown` : ''}
            </p>
            <HospitalTable rows={outlierRows} ranked={false} />
          </section>
        ) : null}
      </div>

      <SourceNote kind={source.kind} label={source.label} />
      <p className="muted fine">
        “Owners CMS marks” are the organization owners CMS lists on the facility’s Medicare enrollment with a private equity, holding company or REIT flag marked yes; open an owner to see its role and every facility it is listed on.
        A flag CMS leaves empty is “not published”, not “no”. Hospital cost reports cover different fiscal years. See <Link to="/about#staffing">About</Link> for how the numbers are built.
      </p>
    </article>
  )
}
