import { Link, useParams, useSearchParams } from 'react-router-dom'
import { Pager } from '../components/Pager'
import { ResultsList } from '../components/ResultsList'
import { SkeletonRows } from '../components/Skeleton'
import { SourceNote } from '../components/SourceNote'
import { ApiError } from '../lib/api'
import { formatDate, formatName, formatPhone, formatPostalCode } from '../lib/format'
import { searchLink } from '../lib/home'
import { useFacility, useProviderSearch } from '../lib/queries'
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
import { FACILITY_TYPE_LABELS } from '../lib/providerView'
import { useDocumentMeta } from '../lib/useDocumentMeta'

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

      <section className="panel" style={{ marginTop: '1.25rem' }} aria-label="Affiliated providers">
        <h2>Providers affiliated with this facility</h2>
        <Affiliated ccn={key} />
        <SourceNote kind="CmsFacilityAffiliation" label="CMS Facility Affiliation" />
      </section>
    </article>
  )
}
