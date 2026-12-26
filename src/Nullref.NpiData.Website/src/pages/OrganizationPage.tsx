import { lazy, Suspense, useState } from 'react'
import { Link, useParams, useSearchParams } from 'react-router-dom'
import { BarList } from '../components/charts/BarList'
import { ChartFrame } from '../components/charts/ChartFrame'
import { StatTile } from '../components/charts/StatTile'
import { Pager } from '../components/Pager'
import { ResultsList } from '../components/ResultsList'
import { SkeletonRows } from '../components/Skeleton'
import { SourceNote } from '../components/SourceNote'
import { ApiError } from '../lib/api'
import { formatDate } from '../lib/format'
import { enrollmentView } from '../lib/facilityEnrollment'
import {
  CLINICIANS_PAGE_SIZE,
  ORGANIZATION_LIMIT_TEXT,
  ORGANIZATION_SOURCE,
  SPECIALTY_ROWS,
  organizationView,
} from '../lib/organization'
import { useOrganization, useOrganizationClinicians, useStateOutlines } from '../lib/queries'
import { EMPTY_SEARCH } from '../lib/searchParams'
import { useDocumentMeta } from '../lib/useDocumentMeta'

const ZipPointLayer = lazy(() => import('../components/charts/ZipPointLayer').then((m) => ({ default: m.ZipPointLayer })))

const SOURCE = ORGANIZATION_SOURCE

/** The clinicians who bill Medicare through the organization: the normal results list and a pager, page number in the URL. */
function Clinicians({ npi, total }: { npi: string; total: number }) {
  const [params] = useSearchParams()
  const requested = Number(params.get('page'))
  const page = Number.isInteger(requested) && requested >= 1 ? requested : 1
  const query = useOrganizationClinicians(npi, { pageNumber: page, pageSize: CLINICIANS_PAGE_SIZE })
  const pageCount = Math.max(1, Math.ceil(total / CLINICIANS_PAGE_SIZE))
  if (query.isPending) return <SkeletonRows rows={3} />
  if (query.error) {
    return (
      <div className="card" role="alert">
        <p>Could not load the clinicians who bill through this organization.</p>
      </div>
    )
  }
  const items = query.data?.items ?? []
  if (items.length === 0) return <p className="muted">No clinicians to list on this page.</p>
  return (
    <>
      <ResultsList items={items} state={EMPTY_SEARCH} sortableFields={[]} onSort={() => {}} />
      <Pager page={page} pageCount={pageCount} buildHref={(p) => (p > 1 ? `?page=${p}#clinicians` : '?')} />
    </>
  )
}

function ZipMap({ view }: { view: ReturnType<typeof organizationView> }) {
  const outlines = useStateOutlines()
  const [unavailable, setUnavailable] = useState(false)
  if (view.zipPoints.length === 0) return null
  return (
    <ChartFrame
      title="Where they practice"
      subtitle="Clinicians by practice ZIP code. A larger circle is more clinicians."
      sourceKind={SOURCE.kind}
      sourceLabel={SOURCE.label}
      table={view.zipTable}
      summary={view.zipSummary}
    >
      {unavailable ? (
        <p className="muted">The map is not available in this browser. Use the Table view.</p>
      ) : (
        <Suspense fallback={<p className="muted" role="status">Loading map…</p>}>
          <ZipPointLayer
            points={view.zipPoints}
            states={outlines.data ?? null}
            label={`Clinicians who bill Medicare through ${view.name}, by ZIP code`}
            onUnavailable={() => setUnavailable(true)}
          />
        </Suspense>
      )}
    </ChartFrame>
  )
}

function Owners({ enrollment }: { enrollment: Parameters<typeof enrollmentView>[0] }) {
  const view = enrollmentView(enrollment)
  if (!view.found) return null
  return (
    <section className="panel" style={{ marginTop: '1.25rem' }} aria-label="Owners">
      <h2>Ownership</h2>
      {view.interests.length === 0 ? (
        <p className="muted">CMS lists no ownership interest for this Medicare enrollment.</p>
      ) : (
        <table className="top-services">
          <thead>
            <tr>
              <th scope="col">Owner</th>
              <th scope="col">Role</th>
              <th scope="col">Share</th>
              <th scope="col">Since</th>
            </tr>
          </thead>
          <tbody>
            {view.interests.map((o) => (
              <tr key={o.key}>
                <th scope="row">{o.name}</th>
                <td>{o.role}</td>
                <td>{o.percent || <span className="muted">Not stated</span>}</td>
                <td>{o.since || <span className="muted">Not stated</span>}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      <p className="muted fine">What CMS lists for the Medicare enrollment. A role is not always an ownership stake. Addresses are not shown.</p>
    </section>
  )
}

export default function OrganizationPage() {
  const { npi = '' } = useParams()
  const query = useOrganization(npi)
  const view = query.data ? organizationView(query.data) : null
  useDocumentMeta(
    view ? view.title : 'Organization | NPI Data',
    view ? view.description : 'Clinicians who bill Medicare through an organization, from CMS reassignments.',
    { canonical: true, noindex: !view },
  )

  const wellFormed = /^\d{10}$/.test(npi)
  if (wellFormed && query.isPending) return <SkeletonRows rows={4} />
  if (!wellFormed || query.error || !query.data || !view) {
    const e = query.error instanceof ApiError ? query.error : null
    const missing = !wellFormed || e?.status === 404
    return (
      <section className="card" role="alert">
        <h1>{missing ? 'No clinicians bill Medicare through this NPI' : 'Could not load this organization'}</h1>
        <p>
          {missing
            ? `NPI ${npi} is not an organization that clinicians in the CMS reassignment data bill through.`
            : (e?.message ?? 'Please try again.')}
        </p>
        <p>
          <Link to="/organizations">Organizations with the most clinicians</Link>
        </p>
      </section>
    )
  }

  const o = query.data
  return (
    <article>
      <p className="crumbs">
        <Link to="/organizations">← Organizations</Link>
      </p>
      <header className="profile-hero">
        <div className="profile-id">
          <span className="kicker">Billing organization</span>
          <h1>{view.name}</h1>
          <p className="npi-big" style={{ margin: '0.4rem 0 0' }}>
            NPI <Link to={`/provider/${o.npi}`}>{o.npi}</Link>
            {view.place ? <span className="muted"> · {view.place}</span> : null}
          </p>
        </div>
      </header>
      <p className="muted" style={{ marginTop: '0.75rem' }}>{ORGANIZATION_LIMIT_TEXT}</p>

      <div className="stat-row">
        {view.tiles.map((t) => (
          <StatTile key={t.label} value={t.value} label={t.label} />
        ))}
      </div>

      <ChartFrame
        title="By specialty"
        subtitle="Clinicians by their primary Medicare specialty."
        sourceKind={SOURCE.kind}
        sourceLabel={SOURCE.label}
        table={view.specialtyTable}
        summary={view.specialtySummary}
        empty={view.specialties.length === 0}
      >
        <BarList items={view.specialties} maxItems={SPECIALTY_ROWS} unit="clinicians" />
      </ChartFrame>

      <ChartFrame
        title="By credential"
        subtitle="Clinicians by the credential NPPES lists."
        sourceKind={SOURCE.kind}
        sourceLabel={SOURCE.label}
        table={view.credentialTable}
        summary={view.credentialSummary}
        empty={view.credentials.length === 0}
      >
        <BarList items={view.credentials} maxItems={SPECIALTY_ROWS} unit="clinicians" />
      </ChartFrame>

      <ZipMap view={view} />

      {view.hospitals.length > 0 ? (
        <ChartFrame
          title="Affiliated hospitals"
          subtitle="Hospitals where these clinicians are affiliated (CMS clinician data). A clinician can be counted at more than one."
          sourceKind="CmsClinicians"
          sourceLabel="CMS Doctors and Clinicians"
          table={view.hospitalTable}
          summary={view.hospitalSummary}
        >
          <BarList items={view.hospitals} maxItems={10} unit="clinicians" />
        </ChartFrame>
      ) : null}

      <Owners enrollment={{ enrollment: o.enrollment }} />

      <section id="clinicians" className="panel" style={{ marginTop: '1.25rem' }} aria-label="Clinicians">
        <h2>Clinicians who bill through {view.name}</h2>
        <Clinicians npi={o.npi} total={o.clinicianCount} />
        <SourceNote kind={SOURCE.kind} label={SOURCE.label} />
        <p className="muted fine">
          Counted {formatDate(o.computedAt)}. Billing is not employment: a clinician can reassign Medicare payments to an organization without working for it.
        </p>
      </section>
    </article>
  )
}
