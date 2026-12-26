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
  const filtered = !!state.search || !!state.state || state.acceptsAssignment || state.categories.length > 0
  const reset = () => setParams(new URLSearchParams())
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
        <label className="check switch">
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
                  <label key={c.category} className="check switch">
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
        {filtered && (
          <button type="button" className="btn btn-quiet btn-small" onClick={reset}>
            Reset filters
          </button>
        )}
      </form>

      <section aria-label="Results" style={{ marginTop: '1.25rem' }}>
        {query.isPending ? (
          <SkeletonRows rows={4} />
        ) : query.error ? (
          <div className="card" role="alert">
            <p>Could not load the suppliers. Please try again.</p>
          </div>
        ) : !data?.items || data.items.length === 0 ? (
          <p className="muted">
            No supplier matches. Try fewer filters
            {filtered && (
              <>
                {' '}
                or{' '}
                <button type="button" className="btn btn-quiet btn-small" onClick={reset}>
                  reset them all
                </button>
              </>
            )}
            .
          </p>
        ) : (
          <>
            <p aria-live="polite" className="results-count">
              {(data.totalItems ?? data.items.length).toLocaleString()} supplier location
              {data.totalItems === 1 ? '' : 's'}
            </p>
            <div className="table-scroll">
              <table className="supplier-table">
                <caption className="sr-only">Medicare equipment supplier locations</caption>
                <thead>
                  <tr>
                    <th scope="col">Supplier</th>
                    <th scope="col">Address</th>
                    <th scope="col">Phone</th>
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((s) => (
                    <tr key={s.supplierId}>
                      <th scope="row">
                        <Link to={`/equipment-suppliers/${encodeURIComponent(s.supplierId)}`}>{formatName(s.businessName)}</Link>
                      </th>
                      <td>
                        {[formatName(s.addressLine1), [formatName(s.city), s.state].filter(Boolean).join(', ')]
                          .filter(Boolean)
                          .join(' · ')}{' '}
                        {formatPostalCode(s.zip5)}
                      </td>
                      <td>
                        {s.phone ? <a href={`tel:${s.phone.replace(/\D/g, '')}`}>{formatPhone(s.phone)}</a> : null}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <Pager page={state.pageNumber} pageCount={pages} buildHref={href} />
          </>
        )}
      </section>
      <SourceNote kind="CmsDmeSuppliers" label="CMS Medical Equipment Suppliers" />
    </article>
  )
}
