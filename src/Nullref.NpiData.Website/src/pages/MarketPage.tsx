import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { BarList } from '../components/charts/BarList'
import { ChartFrame } from '../components/charts/ChartFrame'
import { ColumnChart } from '../components/charts/ColumnChart'
import { StatTile } from '../components/charts/StatTile'
import { SkeletonRows } from '../components/Skeleton'
import { SourceNote } from '../components/SourceNote'
import { ApiError } from '../lib/api'
import { formatFull } from '../lib/chartScale'
import { CLINICIANS_SOURCE, NPPES_SOURCE, PPEF_SOURCE } from '../lib/insights'
import { itemListScript } from '../lib/landing'
import { MARKET_LIMIT_TEXT, marketPath, marketView, parseMarketRoute } from '../lib/market'
import type { MarketView, Row } from '../lib/market'
import { serializeLeaderboardParams } from '../lib/organization'
import { useMarketBrief, useMarketSpecialties } from '../lib/queries'
import { STATES } from '../lib/states'
import { useDocumentMeta } from '../lib/useDocumentMeta'
import type { MarketBrief } from '../lib/api'

const UTILIZATION_SOURCE = { kind: 'CmsUtilizationByProvider', label: 'CMS Provider Utilization' } as const
const CENSUS_SOURCE = { kind: 'CensusAcs', label: 'Census American Community Survey' } as const
const BLS_SOURCE = { kind: 'BlsOews', label: 'BLS Occupational Employment and Wage Statistics' } as const

const rate = (n: number) => n.toLocaleString('en-US', { minimumFractionDigits: 1, maximumFractionDigits: 1 })
const money = (n: number) => `$${Math.round(n).toLocaleString('en-US')}`

/** A small label and value table, for the sections that are facts rather than a chart. */
function Facts({ title, rows, source, note }: { title: string; rows: Row[]; source: { kind: string; label: string }; note?: string }) {
  if (rows.length === 0) return null
  return (
    <section className="panel" style={{ marginTop: '1.25rem' }} aria-label={title}>
      <h2>{title}</h2>
      <dl className="facility-facts">
        {rows.map((r) => (
          <div className="kv" key={r.label}>
            <dt>{r.label}</dt>
            <dd>{r.value}</dd>
          </div>
        ))}
      </dl>
      {note ? <p className="muted fine">{note}</p> : null}
      <SourceNote kind={source.kind} label={source.label} />
    </section>
  )
}

/** The picker of the hub: a specialty, an optional state, and the list of every specialty with its national count. */
function MarketHub() {
  const navigate = useNavigate()
  const specialties = useMarketSpecialties()
  const [slug, setSlug] = useState('')
  const [state, setState] = useState('')
  useDocumentMeta(
    'Market briefs by specialty | NPI Data',
    'Supply, age of the workforce, new registrations, demand, pay and the organizations clinicians bill Medicare through, for every specialty, from public data.',
    { canonical: true },
  )
  const items = specialties.data?.items ?? []
  const open = (e: FormEvent) => {
    e.preventDefault()
    if (slug) void navigate(marketPath(slug, state ? { state } : {}))
  }
  return (
    <article>
      <h1>Market briefs</h1>
      <p className="muted">
        Pick a specialty and, if you like, a state. Each brief shows how many clinicians practice there, how long ago they graduated, how many registered recently, what the
        area needs and what the occupation pays. {MARKET_LIMIT_TEXT}
      </p>
      <form className="card" style={{ display: 'grid', gap: '0.75rem', margin: '1rem 0' }} onSubmit={open}>
        <div className="field">
          <label htmlFor="market-specialty">Specialty</label>
          <select id="market-specialty" value={slug} onChange={(e) => setSlug(e.target.value)}>
            <option value="">Choose a specialty</option>
            {items.map((s) => (
              <option key={s.slug} value={s.slug}>
                {s.name}
              </option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="market-state">State</label>
          <select id="market-state" value={state} onChange={(e) => setState(e.target.value)}>
            <option value="">All states</option>
            {STATES.map((s) => (
              <option key={s.code} value={s.code}>
                {s.name}
              </option>
            ))}
          </select>
        </div>
        <div>
          <button type="submit" className="btn btn-mint" disabled={!slug}>
            Open the brief
          </button>
        </div>
      </form>
      {specialties.isPending ? (
        <SkeletonRows rows={3} />
      ) : specialties.error ? (
        <div className="card" role="alert">
          <p>Could not load the specialties.</p>
        </div>
      ) : items.length === 0 ? (
        <p className="muted">The market figures have not been computed yet.</p>
      ) : (
        <ul className="plain-list" aria-label="Specialties">
          {items.map((s) => (
            <li key={s.slug}>
              <Link to={marketPath(s.slug)}>{s.name}</Link> <span className="muted">{formatFull(s.providerCount)}</span>
            </li>
          ))}
        </ul>
      )}
    </article>
  )
}

function Charts({ brief, view }: { brief: MarketBrief; view: MarketView }) {
  return (
    <>
      {view.hasSupply ? (
        <ChartFrame
          title="Supply"
          subtitle="Clinicians per 100,000 residents, against the state and the country."
          sourceKind={NPPES_SOURCE.kind}
          sourceLabel={NPPES_SOURCE.label}
          table={view.supplyTable}
          summary={view.supplySummary}
          empty={view.supplyBars.length === 0}
          emptyText="No rate to show: Census has no population for this area."
        >
          <BarList items={view.supplyBars} unit="per 100,000 residents" formatValue={rate} />
        </ChartFrame>
      ) : (
        <p className="muted">The market figures have not been computed yet.</p>
      )}
      {brief.supply ? (
        <p className="muted fine">
          {formatFull(brief.supply.countiesWithSupply)} of {formatFull(brief.supply.countiesWithPopulation)} counties in this area have a clinician in this specialty.
          {brief.supply.populationYear ? ` Population: Census ACS ${brief.supply.populationYear}.` : ''}
        </p>
      ) : null}
      {brief.age ? (
        <ChartFrame
          title="Years since graduation"
          subtitle="Clinicians by how long ago they graduated, from CMS Doctors and Clinicians."
          sourceKind={CLINICIANS_SOURCE.kind}
          sourceLabel={CLINICIANS_SOURCE.label}
          table={view.ageTable}
          summary={view.ageSummary}
          empty={brief.age.providerCount === 0}
          emptyText="No clinicians in this specialty and area."
        >
          <ColumnChart items={view.ageItems} unit="clinicians" />
        </ChartFrame>
      ) : null}
      {view.ageNote ? <p className="muted fine">{view.ageNote}</p> : null}
      {view.payBars.length > 0 ? (
        <ChartFrame
          title="Pay"
          subtitle="Annual pay for the occupation in this metro area."
          sourceKind={BLS_SOURCE.kind}
          sourceLabel={BLS_SOURCE.label}
          table={view.payTable}
          summary={view.paySummary}
        >
          <BarList items={view.payBars} unit="a year" formatValue={money} />
        </ChartFrame>
      ) : (
        <p className="muted fine">
          No pay figures: BLS publishes pay for metro areas only, and withholds small cells and occupations it does not cover.
        </p>
      )}
      {view.payNote ? <p className="muted fine">{view.payNote}</p> : null}
    </>
  )
}

function Organizations({ brief, view }: { brief: MarketBrief; view: MarketView }) {
  const level = view.level
  const board =
    level === 'National' || level === 'State'
      ? `/organizations?${serializeLeaderboardParams({ taxonomyCode: brief.specialty.taxonomyCode, group: '', state: level === 'State' ? (brief.area.code ?? '') : '', page: 1 }).toString()}`
      : null
  return (
    <>
      {view.orgBars.length > 0 ? (
        <ChartFrame
          title="Organizations clinicians bill Medicare through"
          subtitle="Clinicians in this specialty and area who bill Medicare through each organization. Billing is not employment."
          sourceKind={PPEF_SOURCE.kind}
          sourceLabel={PPEF_SOURCE.label}
          table={view.orgTable}
          summary={view.orgSummary}
        >
          <BarList items={view.orgBars} unit="clinicians" />
        </ChartFrame>
      ) : (
        <p className="muted fine">No organization in the CMS reassignment data has clinicians in this specialty and area.</p>
      )}
      {board && view.orgBars.length > 0 ? (
        <p>
          <Link to={board}>See the full list of organizations</Link>
        </p>
      ) : null}
    </>
  )
}

function Brief({ brief }: { brief: MarketBrief }) {
  const navigate = useNavigate()
  const view = marketView(brief)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const thin = (brief.supply?.providerCount ?? 0) < 5
  useDocumentMeta(view.title, view.description, { canonical: true, noindex: view.level === 'Metro' || view.level === 'County' || thin })

  const downloadPdf = async () => {
    setBusy(true)
    setError('')
    try {
      // Loaded on demand: the PDF library is large and most visitors never ask for the PDF.
      const { downloadMarketPdf } = await import('../lib/marketPdf')
      await downloadMarketPdf(brief)
    } catch {
      setError('Could not build the PDF. Please try again.')
    } finally {
      setBusy(false)
    }
  }

  const slug = brief.specialty.slug
  const items = view.upLinks.map((l) => ({ name: l.label, path: l.href }))
  return (
    <article>
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: itemListScript(`${view.heading}: related pages`, items, typeof window === 'undefined' ? '' : window.location.origin) }} />
      <p className="muted">
        <Link to="/market">Market briefs</Link>
      </p>
      <h1>{view.heading}</h1>
      <p className="muted">{MARKET_LIMIT_TEXT}</p>

      <div className="profile-actions">
        <button type="button" className="btn btn-mint" onClick={() => void downloadPdf()} disabled={busy}>
          {busy ? 'Building PDF…' : 'Download market brief (PDF)'}
        </button>
        {view.searchHref ? (
          <Link className="btn btn-quiet" to={view.searchHref}>
            Find these clinicians
          </Link>
        ) : null}
        {view.countyHref ? (
          <Link className="btn btn-quiet" to={view.countyHref}>
            County shortage details
          </Link>
        ) : null}
      </div>
      {error ? (
        <p className="field-error" role="alert">
          {error}
        </p>
      ) : null}

      <div className="field" style={{ maxWidth: '22rem', margin: '1rem 0' }}>
        <label htmlFor="market-area">State</label>
        <select
          id="market-area"
          value={view.level === 'State' ? (brief.area.code ?? '') : ''}
          onChange={(e) => void navigate(marketPath(slug, e.target.value ? { state: e.target.value } : {}))}
        >
          <option value="">{view.level === 'State' ? 'All states' : `${view.areaPhrase.replace(/^the /, '')}`}</option>
          {STATES.map((s) => (
            <option key={s.code} value={s.code}>
              {s.name}
            </option>
          ))}
        </select>
      </div>

      {view.tiles.length > 0 ? (
        <div className="stat-row">
          {view.tiles.map((t) => (
            <StatTile key={t.label} value={t.value} label={t.label} delta={t.delta} source={t.source} />
          ))}
        </div>
      ) : null}

      <Charts brief={brief} view={view} />
      <Facts title="New registrations" rows={view.pipelineRows} source={NPPES_SOURCE} note="New NPI registrations are new registrations, not proof of a new graduate." />
      <Facts title="Demand context" rows={view.demandRows} source={CENSUS_SOURCE} note={view.demandNote} />
      <Facts title="Medicare activity" rows={view.medicareRows} source={UTILIZATION_SOURCE} note={view.medicareNote} />
      <Organizations brief={brief} view={view} />

      <nav aria-label="Related pages" style={{ marginTop: '1.5rem' }}>
        <ul className="plain-list">
          {view.upLinks.map((l) => (
            <li key={l.href}>
              <Link to={l.href}>{l.label}</Link>
            </li>
          ))}
        </ul>
      </nav>
    </article>
  )
}

function NotFound({ message }: { message: string }) {
  return (
    <section className="card" role="alert">
      <h1>Market brief not found</h1>
      <p>{message}</p>
      <p>
        <Link to="/market">Choose a specialty</Link>
      </p>
    </section>
  )
}

function BriefPage({ slug, area }: { slug: string; area: ReturnType<typeof parseMarketRoute>['area'] }) {
  const query = useMarketBrief(slug, area)
  useDocumentMeta('Market brief | NPI Data', 'Supply, age, demand and pay for a specialty and area, from public data.', { noindex: !query.data })
  if (query.isPending) return <SkeletonRows rows={4} />
  if (query.error || !query.data) {
    const e = query.error instanceof ApiError ? query.error : null
    if (e?.status === 404) return <NotFound message="That specialty or area is not in our data." />
    return (
      <section className="card" role="alert">
        <h1>Could not load this market brief</h1>
        <p>{e?.message ?? 'Please try again.'}</p>
      </section>
    )
  }
  return <Brief brief={query.data} />
}

export default function MarketPage() {
  const params = useParams()
  const route = parseMarketRoute({ slug: params.slug, state: params.state, cbsa: params.cbsa, fips: params.fips })
  if (!route.valid) return <NotFound message="That address is not a market brief." />
  if (!route.slug) return <MarketHub />
  return <BriefPage slug={route.slug} area={route.area} />
}
