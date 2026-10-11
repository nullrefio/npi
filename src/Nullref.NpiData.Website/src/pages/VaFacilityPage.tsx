import { useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { SkeletonRows } from '../components/Skeleton'
import { SourceNote } from '../components/SourceNote'
import { ApiError } from '../lib/api'
import { formatName, formatPhone, formatPostalCode } from '../lib/format'
import { useVaFacility, useVaFacilitySearch } from '../lib/queries'
import { useDocumentMeta } from '../lib/useDocumentMeta'

/** `/va-facility` searches the VA health facilities; `/va-facility/:id` shows one. Separate from providers: VA facilities have no NPI link. */
export default function VaFacilityPage() {
  const { id = '' } = useParams()
  return id ? <One id={id} /> : <Search />
}

function Search() {
  const [text, setText] = useState('')
  const query = useVaFacilitySearch(text.trim())
  useDocumentMeta(
    'VA health facilities | NPI Data',
    'Look up Department of Veterans Affairs medical centers and clinics by name, city or state.',
  )
  const items = query.data?.items ?? []
  return (
    <section>
      <h1>VA health facilities</h1>
      <p className="section-lead">
        Medical centers and clinics of the Department of Veterans Affairs, from the VA Lighthouse
        Facilities API. VA facilities are not linked to providers in the NPI registry.
      </p>
      <div className="field">
        <label htmlFor="va-search">Name, city or facility id</label>
        <input
          id="va-search"
          type="search"
          autoComplete="off"
          placeholder="e.g. atlanta"
          value={text}
          onChange={(e) => setText(e.target.value)}
        />
      </div>
      {text.trim().length < 2 ? (
        <p className="muted">Type at least two letters.</p>
      ) : query.isPending ? (
        <SkeletonRows rows={3} />
      ) : query.error ? (
        <p role="alert">Could not search VA facilities. Please try again.</p>
      ) : items.length === 0 ? (
        <p className="muted">No VA facility matches that search.</p>
      ) : (
        <ul className="plain-list" aria-label="VA facilities">
          {items.map((f) => (
            <li key={f.vaFacilityId}>
              <Link to={`/va-facility/${f.vaFacilityId}`}>{f.name}</Link>{' '}
              <span className="muted">
                {[f.classification, [formatName(f.city), f.state].filter(Boolean).join(', ')]
                  .filter(Boolean)
                  .join(' · ')}
              </span>
            </li>
          ))}
        </ul>
      )}
      <SourceNote kind="VaFacilities" label="VA Lighthouse Facilities API" />
    </section>
  )
}

function One({ id }: { id: string }) {
  const valid = /^[0-9A-Za-z_]{1,20}$/.test(id)
  const query = useVaFacility(valid ? id : '')
  useDocumentMeta(query.data ? `${query.data.name} | NPI Data` : 'VA facility | NPI Data')

  if (!valid) {
    return (
      <section className="card" role="alert">
        <h1>Invalid VA facility id</h1>
        <p>
          A VA facility id is letters, digits and underscores, like vha_508.{' '}
          <Link to="/va-facility">Search VA facilities</Link>.
        </p>
      </section>
    )
  }
  if (query.isPending) return <SkeletonRows rows={4} />
  if (query.error) {
    const e = query.error instanceof ApiError ? query.error : null
    return (
      <section className="card" role="alert">
        <h1>{e?.status === 404 ? 'No VA facility with that id' : 'Could not load this facility'}</h1>
        <p>
          <Link to="/va-facility">Search VA facilities</Link>
        </p>
      </section>
    )
  }
  const f = query.data
  const place = [formatName(f.city), f.state].filter(Boolean).join(', ')
  const services = (f.services ?? '').split(';').map((x) => x.trim()).filter(Boolean)
  return (
    <article>
      <p className="crumbs">
        <Link to="/va-facility">← VA facility search</Link>
      </p>
      <header className="profile-hero">
        <div className="profile-id">
          <span className="kicker">{f.classification ?? 'VA facility'}</span>
          <h1>{f.name}</h1>
        </div>
        <dl className="facility-facts">
          <div className="kv">
            <dt>Address</dt>
            <dd>
              {f.addressLine1 ? <div>{formatName(f.addressLine1)}</div> : null}
              <div>{`${place} ${formatPostalCode(f.zip5)}`.trim()}</div>
            </dd>
          </div>
          {f.phone ? (
            <div className="kv">
              <dt>Phone</dt>
              <dd>
                <a href={`tel:${f.phone.replace(/\D/g, '')}`}>{formatPhone(f.phone)}</a>
              </dd>
            </div>
          ) : null}
          {services.length > 0 ? (
            <div className="kv">
              <dt>Services listed</dt>
              <dd>{services.join(', ')}</dd>
            </div>
          ) : null}
        </dl>
        <SourceNote kind="VaFacilities" label="VA Lighthouse Facilities API" />
      </header>
    </article>
  )
}
