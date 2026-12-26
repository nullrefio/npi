import { lazy, Suspense } from 'react'
import { Link, useParams, useSearchParams } from 'react-router-dom'
import { Pager } from '../components/Pager'
import { ResultsList } from '../components/ResultsList'
import { SkeletonRows } from '../components/Skeleton'
import { SourceNote } from '../components/SourceNote'
import { ApiError } from '../lib/api'
import type { Facility } from '../lib/api'
import { formatDate, formatName, formatPhone, formatPostalCode } from '../lib/format'
import { searchLink } from '../lib/home'
import { useFacilitiesByOwner, useFacility, useProviderSearch } from '../lib/queries'
import {
  EMPTY_SEARCH,
  MAX_DEEP_PAGE_ITEMS,
  PAGE_SIZES,
  parseSearchParams,
  serializeSearchParams,
  withPage,
  withPageSize,
  withSort,
} from '../lib/searchParams'
import type { SearchState } from '../lib/searchParams'
import { enrollmentView } from '../lib/facilityEnrollment'
import type { OwnerRowView } from '../lib/facilityEnrollment'
import { FACILITY_TYPE_LABELS } from '../lib/providerView'
import { costReportView, nursingHomeView } from '../lib/facilityStaffing'
import { ChartFrame } from '../components/charts/ChartFrame'
import { StackedColumns } from '../components/charts/StackedColumns'
import { StatTile } from '../components/charts/StatTile'
import { useDocumentMeta } from '../lib/useDocumentMeta'

const FacilityClinicianChart = lazy(() => import('../components/InsightSections').then((m) => ({ default: m.FacilityClinicianChart })))

/** Whole stars out of five; the label is text so the rating is not color-only. */
function Stars({ rating }: { rating: number }) {
  return (
    <span aria-label={`${rating} out of 5 stars`}>
      <span className="stars" aria-hidden="true">
        {'★'.repeat(rating)}
        {'☆'.repeat(5 - rating)}
      </span>{' '}
      {rating} / 5
    </span>
  )
}

/** The providers CMS lists at this facility: the normal results list and pager, with the facility fixed. */
function Affiliated({ ccn }: { ccn: string }) {
  const [params, setParams] = useSearchParams()
  // Only paging and sorting come from the URL; the facility filter is fixed by the page.
  const fromUrl = parseSearchParams(params)
  const state: SearchState = {
    ...EMPTY_SEARCH,
    facilityCcnFilter: [ccn],
    pageNumber: fromUrl.pageNumber,
    pageSize: fromUrl.pageSize,
    order: fromUrl.order,
  }
  const query = useProviderSearch(state)
  const href = (next: SearchState) => {
    const q = serializeSearchParams({ ...next, facilityCcnFilter: [] }).toString()
    return q ? `?${q}` : '?'
  }
  const data = query.data
  const reachablePages = data
    ? Math.min(data.totalPages ?? 1, Math.floor(MAX_DEEP_PAGE_ITEMS / state.pageSize))
    : 1

  if (query.isPending) return <SkeletonRows rows={3} />
  if (query.error) {
    return (
      <div className="card" role="alert">
        <p>Could not load the providers affiliated with this facility.</p>
      </div>
    )
  }
  if (!data?.items || data.items.length === 0) {
    return (
      <p className="muted">
        CMS lists no providers at this facility in the data loaded here. Active providers only; use
        the <Link to={searchLink({ facilityCcnFilter: [ccn], status: 'All' })}>search page</Link> to
        include deactivated NPIs.
      </p>
    )
  }
  return (
    <>
      <p aria-live="polite" className="results-count">
        {(data.totalItems ?? data.items.length).toLocaleString()} active provider
        {data.totalItems === 1 ? '' : 's'} affiliated ·{' '}
        <Link to={searchLink({ facilityCcnFilter: [ccn] })}>Refine in search</Link>
      </p>
      <ResultsList
        items={data.items}
        state={state}
        sortableFields={(data.sortableFields as string[] | undefined) ?? []}
        onSort={(f) =>
          setParams(serializeSearchParams({ ...withSort(state, f), facilityCcnFilter: [] }))
        }
      />
      <Pager
        page={state.pageNumber}
        pageCount={reachablePages}
        buildHref={(p) => href(withPage(state, p))}
        pageSizes={PAGE_SIZES}
        pageSize={state.pageSize}
        buildPageSizeHref={(s) => href(withPageSize(state, s))}
      />
    </>
  )
}

/** One owner, officer or manager as CMS lists them, with the other enrollments that list the same PAC ID. */
function OwnerRow({ o, showPercent, ccn }: { o: OwnerRowView; showPercent: boolean; ccn: string }) {
  return (
    <tr>
      <th scope="row">
        <span className={o.hasName ? undefined : 'muted'}>{o.name}</span>
        {o.flags.length > 0 ? (
          <span className="owner-flags">
            {o.flags.map((x) => (
              <span key={x} className="badge badge-sky">
                {x}
              </span>
            ))}
          </span>
        ) : null}
      </th>
      <td>
        {o.role}
        {o.title ? <span className="muted"> · {o.title}</span> : null}
      </td>
      {showPercent ? <td>{o.percent || <span className="muted">Not stated</span>}</td> : null}
      <td>{o.since || <span className="muted">Not stated</span>}</td>
      <td>
        {o.isOrganization && o.pac ? (
          <Link to={`/owner/${encodeURIComponent(o.pac)}`}>
            {o.otherCount > 0
              ? `${o.otherCount.toLocaleString()} other enrollment${o.otherCount === 1 ? '' : 's'}`
              : 'About this owner'}
          </Link>
        ) : o.otherCount > 0 ? (
          <Link to={`/facility/${encodeURIComponent(ccn)}?owner=${o.pac}#owner-facilities`}>
            {`${o.otherCount.toLocaleString()} other enrollment${o.otherCount === 1 ? '' : 's'}`}
          </Link>
        ) : (
          <span className="muted">None other</span>
        )}
      </td>
    </tr>
  )
}

/** The facilities in the lookup whose enrollment lists the same owner (`?owner=PAC`); the owner is a filter, never a page of its own. */
function OwnerFacilities({ pac, ccn }: { pac: string; ccn: string }) {
  const query = useFacilitiesByOwner(pac)
  const others = (query.data?.items ?? []).filter((x) => x.ccn !== ccn)
  return (
    <div id="owner-facilities" className="owner-facilities">
      <h3>{`Other facilities listing owner ${pac}`}</h3>
      {query.isPending ? (
        <SkeletonRows rows={2} />
      ) : query.error ? (
        <p role="alert">Could not load the other facilities of this owner.</p>
      ) : others.length === 0 ? (
        <p className="muted">
          No other facility in this lookup lists this owner. The lookup holds hospitals for now, so
          the enrollment counts above can include nursing homes, home health agencies and other
          facility types that have no page here.
        </p>
      ) : (
        <ul className="plain-list">
          {others.map((x) => (
            <li key={x.ccn}>
              <Link to={`/facility/${encodeURIComponent(x.ccn)}`}>{formatName(x.name)}</Link>{' '}
              <span className="muted">
                {[formatName(x.city), x.state].filter(Boolean).join(', ')} · CCN {x.ccn}
              </span>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}

/** "Enrollment and ownership" (plan X6.2): CMS's enrollment record for the CCN and everyone it lists for it. Not shown when CMS lists no enrollment. */
function EnrollmentSection({ facility, ccn }: { facility: Parameters<typeof enrollmentView>[0]; ccn: string }) {
  const [params] = useSearchParams()
  const view = enrollmentView(facility)
  if (!view.found) return null
  const owner = /^\d{1,10}$/.test(params.get('owner') ?? '') ? (params.get('owner') as string) : ''
  return (
    <section className="panel" style={{ marginTop: '1.25rem' }} aria-label="Enrollment and ownership">
      <h2>Enrollment and ownership</h2>
      <dl className="facility-facts">
        <div className="kv">
          <dt>Enrolled as</dt>
          <dd>
            {view.organizationName}
            {view.doingBusinessAs ? <span className="muted"> (doing business as {view.doingBusinessAs})</span> : null}
          </dd>
        </div>
        {view.structure ? (
          <div className="kv">
            <dt>Organization type</dt>
            <dd>{view.structure}</dd>
          </div>
        ) : null}
        <div className="kv">
          <dt>Organization NPI</dt>
          <dd>
            {view.hasProfile ? <Link to={`/provider/${view.npi}`}>{view.npi}</Link> : view.npi}
            {view.hasProfile ? null : <span className="muted"> (no profile loaded for this NPI)</span>}
          </dd>
        </div>
        <div className="kv">
          <dt>PAC ID</dt>
          <dd>{view.pacId}</dd>
        </div>
      </dl>
      {view.interests.length > 0 ? (
        <>
          <h3>Ownership and financial interests</h3>
          <table className="top-services">
            <thead>
              <tr>
                <th scope="col">Owner</th>
                <th scope="col">Role</th>
                <th scope="col">Share</th>
                <th scope="col">Since</th>
                <th scope="col">Same owner elsewhere</th>
              </tr>
            </thead>
            <tbody>
              {view.interests.map((o) => (
                <OwnerRow key={o.key} o={o} showPercent ccn={ccn} />
              ))}
            </tbody>
          </table>
        </>
      ) : (
        <p className="muted">CMS lists no ownership interest for this enrollment.</p>
      )}
      {view.control.length > 0 ? (
        <details>
          <summary>
            Officers, directors and managers ({view.control.length.toLocaleString()})
          </summary>
          <table className="top-services">
            <thead>
              <tr>
                <th scope="col">Name</th>
                <th scope="col">Role</th>
                <th scope="col">Since</th>
                <th scope="col">Same person or company elsewhere</th>
              </tr>
            </thead>
            <tbody>
              {view.control.map((o) => (
                <OwnerRow key={o.key} o={o} showPercent={false} ccn={ccn} />
              ))}
            </tbody>
          </table>
        </details>
      ) : null}
      {owner ? <OwnerFacilities pac={owner} ccn={ccn} /> : null}
      <p className="muted fine">
        This is what CMS lists for the Medicare enrollment, as of the file below. A role is not
        always an ownership stake: officers, directors and managers are listed too. A company
        marked as a holding company, private equity company or similar is marked so by the
        enrollment, not by this site. Addresses are not shown. None of this describes the quality
        of care.
      </p>
      <SourceNote kind="CmsFacilityEnrollment" label="CMS facility enrollment file" />
      <SourceNote kind="CmsFacilityOwners" label="CMS facility All Owners file" />
    </section>
  )
}

/** What a hospital reported to CMS about its beds, payroll, contract labor and money. Facts only: nothing here is ranked or compared with another facility. */
function CostReportSection({ facility }: { facility: Facility }) {
  const report = facility.costReport
  if (!report) return null
  const view = costReportView(report)
  return (
    <section className="panel" style={{ marginTop: '1.25rem' }} aria-label="Staffing and finances">
      <h2>Staffing and finances</h2>
      <p className="muted">
        From the hospital&rsquo;s Medicare cost report for the fiscal year {view.period} (CMS file
        year {view.fileYear}).
      </p>
      {view.tiles.length > 0 ? (
        <div className="stat-row">
          {view.tiles.map((t) => (
            <StatTile key={t.label} value={t.value} label={t.label} />
          ))}
        </div>
      ) : null}
      {view.lines.length > 0 ? (
        <dl className="facility-facts">
          {view.lines.map((l) => (
            <div key={l.label} className="kv">
              <dt>{l.label}</dt>
              <dd>{l.value}</dd>
            </div>
          ))}
        </dl>
      ) : null}
      <p className="muted fine">
        Self-reported to CMS; contract labor is a CMS cost-report line and can include contracted
        physician groups. Fiscal years differ between hospitals, so figures of two hospitals do not
        cover the same months. Amounts are in dollars as reported.
      </p>
      <SourceNote kind="CmsHospitalCostReport" label="CMS Hospital Provider Cost Report" />
    </section>
  )
}

/** Care Compare facts and four quarters of reported nurse hours for a nursing home, employee and contract hours apart. Facts only. */
function NursingHomeSection({ facility }: { facility: Facility }) {
  const home = facility.nursingHome
  if (!home) return null
  const view = nursingHomeView(home)
  return (
    <section className="panel" style={{ marginTop: '1.25rem' }} aria-label="Nursing home staffing">
      <h2>Nursing home staffing</h2>
      {view.tiles.length > 0 ? (
        <div className="stat-row">
          {view.tiles.map((t) => (
            <StatTile key={t.label} value={t.value} label={t.label} />
          ))}
        </div>
      ) : null}
      {view.hasInfo ? (
        <dl className="facility-facts">
          {view.chain ? (
            <div className="kv">
              <dt>Chain</dt>
              <dd>{view.chain}</dd>
            </div>
          ) : null}
          {view.ownership ? (
            <div className="kv">
              <dt>Ownership type</dt>
              <dd>{view.ownership}</dd>
            </div>
          ) : null}
          {home.certifiedBeds != null ? (
            <div className="kv">
              <dt>Certified beds</dt>
              <dd>{home.certifiedBeds.toLocaleString('en-US')}</dd>
            </div>
          ) : null}
          {home.overallRating != null ? (
            <div className="kv">
              <dt>CMS overall rating</dt>
              <dd>
                <Stars rating={home.overallRating} />
              </dd>
            </div>
          ) : null}
          {view.changedOwnership ? (
            <div className="kv">
              <dt>Changed ownership in the last 12 months</dt>
              <dd>{view.changedOwnership}</dd>
            </div>
          ) : null}
        </dl>
      ) : (
        <p className="muted">The Care Compare file does not list this home.</p>
      )}
      {view.groups.length > 0 ? (
        view.groups.map((g) => (
          <ChartFrame
            key={g.key}
            title={`${g.label}: hours per quarter`}
            subtitle="Hours the home reported from payroll, summed over the days it reported in each quarter: its own employees and contract staff."
            sourceKind="CmsPbjNurseStaffing"
            sourceLabel="CMS Payroll Based Journal"
            table={g.table}
            summary={g.summary}
          >
            <StackedColumns series={['Employee hours', 'Contract hours']} columns={g.columns} unit="hours" />
          </ChartFrame>
        ))
      ) : (
        <p className="muted">The Payroll Based Journal file has no quarters for this home.</p>
      )}
      <p className="muted fine">
        Hours are self-reported by the home through payroll. Star ratings are CMS&rsquo;s and
        partly self-reported
        {view.asOf ? `; the Care Compare row was processed on ${view.asOf}` : ''}. Turnover is a
        percentage of the home&rsquo;s nursing staff. Nothing here ranks this home or compares it
        with another.
      </p>
      <SourceNote kind="CmsNursingHomeProviderInfo" label="CMS Care Compare nursing home information" />
    </section>
  )
}

export default function FacilityPage() {
  const { ccn = '' } = useParams()
  const valid = /^[0-9A-Za-z]{6}$/.test(ccn)
  const key = ccn.toUpperCase()
  const query = useFacility(valid ? key : '')
  useDocumentMeta(
    query.data
      ? `${formatName(query.data.name)} | NPI Data`
      : 'Facility | NPI Data',
  )

  if (!valid) {
    return (
      <section className="card" role="alert">
        <h1>Invalid facility number</h1>
        <p>
          A CMS Certification Number is 6 letters or digits.{' '}
          <Link to="/search">Search providers</Link>.
        </p>
      </section>
    )
  }
  if (query.isPending) return <SkeletonRows rows={4} />
  if (query.error) {
    const e = query.error instanceof ApiError ? query.error : null
    return (
      <section className="card" role="alert">
        <h1>
          {e?.status === 404 ? 'No facility with that number' : 'Could not load this facility'}
        </h1>
        <p>
          {e?.status === 404
            ? `CCN ${key} is not in the facility lookup (it holds hospitals only for now).`
            : (e?.message ?? 'Please try again.')}
        </p>
        <p>
          <Link to={searchLink({ facilityCcnFilter: [key] })}>
            Providers affiliated with CCN {key}
          </Link>
        </p>
      </section>
    )
  }

  const f = query.data
  const place = [formatName(f.city), f.state].filter(Boolean).join(', ')
  const lines = [
    formatName(f.addressLine1),
    `${place} ${formatPostalCode(f.postalCode)}`.trim(),
  ].filter(Boolean)
  return (
    <article>
      <p className="crumbs">
        <Link to="/search">← Back to search</Link>
      </p>
      <header className="profile-hero">
        <div className="profile-id">
          <span className="kicker">{FACILITY_TYPE_LABELS[f.facilityType] ?? 'Facility'}</span>
          <h1>{formatName(f.name)}</h1>
          <p className="npi-big" style={{ margin: '0.4rem 0 0' }}>
            CCN <strong>{f.ccn}</strong>
          </p>
        </div>
        <dl className="facility-facts">
          {f.hospitalType ? (
            <div className="kv">
              <dt>Hospital type</dt>
              <dd>{f.hospitalType}</dd>
            </div>
          ) : null}
          {f.ownership ? (
            <div className="kv">
              <dt>Ownership</dt>
              <dd>{f.ownership}</dd>
            </div>
          ) : null}
          {f.overallStarRating ? (
            <div className="kv">
              <dt>CMS overall rating</dt>
              <dd>
                <Stars rating={f.overallStarRating} />
              </dd>
            </div>
          ) : null}
          {f.program340B ? (
            <div className="kv">
              <dt>340B Drug Pricing Program</dt>
              <dd>
                {f.program340B.isActive
                  ? f.program340B.participatingSince
                    ? `Listed as a covered entity since ${formatDate(f.program340B.participatingSince)}`
                    : 'Listed as a covered entity'
                  : `Was listed as a covered entity${f.program340B.terminatedDate ? ` until ${formatDate(f.program340B.terminatedDate)}` : ''}`}{' '}
                <span className="muted">({f.program340B.entityType}, {f.program340B.entity340BId})</span>
              </dd>
            </div>
          ) : null}
          {lines.length > 0 ? (
            <div className="kv">
              <dt>Address</dt>
              <dd>
                {lines.map((l) => (
                  <div key={l}>{l}</div>
                ))}
              </dd>
            </div>
          ) : null}
          {f.phone ? (
            <div className="kv">
              <dt>Phone</dt>
              <dd>
                <a href={`tel:${f.phone.replace(/\D/g, '')}`}>{formatPhone(f.phone)}</a>
              </dd>
            </div>
          ) : null}
        </dl>
        <SourceNote kind="CmsFacility" label="CMS Hospital General Information" />
        {f.program340B ? (
          <>
            <p className="muted fine">
              The 340B line is a match on the CCN HRSA lists for the entity. A facility with no
              line may still take part under another entity listing. Taking part says nothing about
              the quality of care.
            </p>
            <SourceNote kind="Hrsa340B" label="HRSA 340B OPAIS covered entities" />
          </>
        ) : null}
      </header>

      <EnrollmentSection facility={f} ccn={key} />

      <CostReportSection facility={f} />
      <NursingHomeSection facility={f} />

      <section className="panel" style={{ marginTop: '1.25rem' }} aria-label="Affiliated providers">
        <h2>Providers affiliated with this facility</h2>
        {f.facilityType === 'Hospital' ? (
          <Suspense fallback={null}>
            <FacilityClinicianChart ccn={key} />
          </Suspense>
        ) : null}
        <Affiliated ccn={key} />
        <SourceNote kind="CmsFacilityAffiliation" label="CMS Facility Affiliation" />
      </section>
    </article>
  )
}
