import { Link, useSearchParams } from 'react-router-dom'
import { Pager } from '../components/Pager'
import { SkeletonRows } from '../components/Skeleton'
import { SourceNote } from '../components/SourceNote'
import type { SupplierSearch } from '../lib/api'
import { MAX_PAGES, parseSupplierParams, serializeSupplierParams } from '../lib/suppliers'
import { formatName, formatPhone, formatPostalCode } from '../lib/format'
import { useSupplierCategories, useSupplierSearch } from '../lib/queries'
import { STATES } from '../lib/states'
import { useDocumentMeta } from '../lib/useDocumentMeta'

export default function EquipmentSuppliersPage() {
  const [params, setParams] = useSearchParams()
  const state = parseSupplierParams(params)
  useDocumentMeta('Medicare equipment suppliers | NPI Data')
  const query = useSupplierSearch(state)
  const categories = useSupplierCategories()
  const update = (next: Partial<SupplierSearch>) =>
    setParams(serializeSupplierParams({ ...state, pageNumber: 1, ...next }))
  const href = (page: number) => {
    const q = serializeSupplierParams({ ...state, pageNumber: page }).toString()
    return q ? `?${q}` : '?'
  }
  const data = query.data
  const pages = data ? Math.min(data.totalPages ?? 1, MAX_PAGES) : 1

  return (
    <article>
      <header>
        <h1>Medicare equipment suppliers</h1>
        <p className="muted">
          Suppliers of durable medical equipment, prosthetics, orthotics and supplies that CMS lists
          as accepting Medicare, one row per location. The CMS file has no NPI, so a supplier is a
          lookup of its own and is not linked to any provider.
        </p>
      </header>

      <form className="panel" role="search" aria-label="Search equipment suppliers" onSubmit={(e) => e.preventDefault()}>
        <div className="field">
          <label htmlFor="supplier-search">Name or city</label>
          <input
            id="supplier-search"
            type="search"
            autoComplete="off"
            value={state.search}
            onChange={(e) => update({ search: e.target.value })}
          />
        </div>
        <div className="field">
          <label htmlFor="supplier-state">State</label>
          <select id="supplier-state" value={state.state} onChange={(e) => update({ state: e.target.value })}>
            <option value="">Any state</option>
            {STATES.map((s) => (
              <option key={s.code} value={s.code}>
                {s.name}
              </option>
            ))}
          </select>
        </div>
        <label className="check">
          <input
            type="checkbox"
            checked={state.acceptsAssignment}
            onChange={(e) => update({ acceptsAssignment: e.target.checked })}
          />
          Accepts Medicare assignment (as the file states)
        </label>
        <details open={state.categories.length > 0}>
          <summary>Kinds of equipment{state.categories.length > 0 ? ` (${state.categories.length} chosen)` : ''}</summary>
          <p className="muted">A supplier must carry every kind you choose (up to 10).</p>
          {categories.data?.items ? (
            <div className="supplier-categories">
              {categories.data.items.map((c) => {
                const checked = state.categories.includes(c.category)
                return (
                  <label key={c.category} className="check">
                    <input
                      type="checkbox"
                      checked={checked}
                      disabled={!checked && state.categories.length >= 10}
                      onChange={(e) =>
                        update({
                          categories: e.target.checked
                            ? [...state.categories, c.category]
                            : state.categories.filter((x) => x !== c.category),
                        })
                      }
                    />
                    {c.category} <span className="muted">({c.supplierCount.toLocaleString()})</span>
                  </label>
                )
              })}
            </div>
          ) : (
            <p className="muted">Loading the list of equipment kinds…</p>
          )}
        </details>
      </form>

      <section aria-label="Results" style={{ marginTop: '1.25rem' }}>
        {query.isPending ? (
          <SkeletonRows rows={4} />
        ) : query.error ? (
          <div className="card" role="alert">
            <p>Could not load the suppliers. Please try again.</p>
          </div>
        ) : !data?.items || data.items.length === 0 ? (
          <p className="muted">No supplier matches. Try fewer filters.</p>
        ) : (
          <>
            <p aria-live="polite" className="results-count">
              {(data.totalItems ?? data.items.length).toLocaleString()} supplier location
              {data.totalItems === 1 ? '' : 's'}
            </p>
            <ul className="supplier-list">
              {data.items.map((s) => (
                <li key={s.supplierId} className="card">
                  <h2>
                    <Link to={`/equipment-suppliers/${encodeURIComponent(s.supplierId)}`}>{formatName(s.businessName)}</Link>
                  </h2>
                  <p>
                    {[formatName(s.addressLine1), [formatName(s.city), s.state].filter(Boolean).join(', ')]
                      .filter(Boolean)
                      .join(' · ')}{' '}
                    {formatPostalCode(s.zip5)}
                  </p>
                  {s.phone ? (
                    <p>
                      <a href={`tel:${s.phone.replace(/\D/g, '')}`}>{formatPhone(s.phone)}</a>
                    </p>
                  ) : null}
                </li>
              ))}
            </ul>
            <Pager page={state.pageNumber} pageCount={pages} buildHref={href} />
          </>
        )}
      </section>
      <SourceNote kind="CmsDmeSuppliers" label="CMS Medical Equipment Suppliers" />
    </article>
  )
}
