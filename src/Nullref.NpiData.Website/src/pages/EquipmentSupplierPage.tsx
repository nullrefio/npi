import { Link, useParams } from 'react-router-dom'
import { SkeletonRows } from '../components/Skeleton'
import { SourceNote } from '../components/SourceNote'
import { ApiError } from '../lib/api'
import { formatDate, formatName, formatPhone, formatPostalCode } from '../lib/format'
import { useSupplier } from '../lib/queries'
import { assignmentText } from '../lib/suppliers'
import { useDocumentMeta } from '../lib/useDocumentMeta'

export default function EquipmentSupplierPage() {
  const { id = '' } = useParams()
  const valid = /^\d{1,12}$/.test(id)
  const query = useSupplier(valid ? id : '')
  useDocumentMeta(query.data ? `${formatName(query.data.businessName)} | NPI Data` : 'Equipment supplier | NPI Data')

  if (!valid) {
    return (
      <section className="card" role="alert">
        <h1>Invalid supplier number</h1>
        <p>
          A CMS supplier number is digits only. <Link to="/equipment-suppliers">Search suppliers</Link>.
        </p>
      </section>
    )
  }
  if (query.isPending) return <SkeletonRows rows={4} />
  if (query.error) {
    const e = query.error instanceof ApiError ? query.error : null
    return (
      <section className="card" role="alert">
        <h1>{e?.status === 404 ? 'No supplier with that number' : 'Could not load this supplier'}</h1>
        <p>
          {e?.status === 404 ? `Supplier ${id} is not in the directory.` : (e?.message ?? 'Please try again.')}{' '}
          <Link to="/equipment-suppliers">Search suppliers</Link>.
        </p>
      </section>
    )
  }

  const s = query.data
  const place = [formatName(s.city), s.state].filter(Boolean).join(', ')
  const lines = [formatName(s.addressLine1), `${place} ${formatPostalCode(s.zip5)}`.trim()].filter(Boolean)
  return (
    <article>
      <p className="crumbs">
        <Link to="/equipment-suppliers">← Back to suppliers</Link>
      </p>
      <header className="profile-hero">
        <div className="profile-id">
          <span className="kicker">Medicare equipment supplier</span>
          <h1>{formatName(s.businessName)}</h1>
          {s.practiceName && s.practiceName.toLowerCase() !== s.businessName.toLowerCase() ? (
            <p className="muted">Practice name: {formatName(s.practiceName)}</p>
          ) : null}
        </div>
        <dl className="facility-facts">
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
          {s.phone ? (
            <div className="kv">
              <dt>Phone</dt>
              <dd>
                <a href={`tel:${s.phone.replace(/\D/g, '')}`}>{formatPhone(s.phone)}</a>
              </dd>
            </div>
          ) : null}
          <div className="kv">
            <dt>Medicare assignment</dt>
            <dd>{assignmentText(s.acceptsAssignment)}</dd>
          </div>
          {s.participationBeginDate ? (
            <div className="kv">
              <dt>Participating since</dt>
              <dd>{formatDate(s.participationBeginDate)}</dd>
            </div>
          ) : null}
          {s.specialties ? (
            <div className="kv">
              <dt>Certified specialties</dt>
              <dd>{s.specialties}</dd>
            </div>
          ) : null}
          <div className="kv">
            <dt>CMS supplier number</dt>
            <dd>{s.supplierId}</dd>
          </div>
        </dl>
        <SourceNote kind="CmsDmeSuppliers" label="CMS Medical Equipment Suppliers" />
      </header>

      <section className="panel" style={{ marginTop: '1.25rem' }} aria-label="Equipment and supplies">
        <h2>Equipment and supplies this location carries</h2>
        {s.categories.length > 0 ? (
          <ul className="supplier-categories">
            {s.categories.map((c) => (
              <li key={c}>
                <Link to={`/equipment-suppliers?category=${encodeURIComponent(c)}`}>{c}</Link>
              </li>
            ))}
          </ul>
        ) : (
          <p className="muted">The file lists no equipment or supplies for this location.</p>
        )}
      </section>
    </article>
  )
}
