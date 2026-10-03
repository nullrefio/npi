import { Link } from 'react-router-dom'
import type { ProviderList } from '../lib/api'
import { formatCredential, formatDate, formatName, formatPhone } from '../lib/format'
import { sortOf } from '../lib/searchParams'
import type { SearchState } from '../lib/searchParams'
import { StatusBadge } from './StatusBadge'

interface Props {
  items: ProviderList[]
  state: SearchState
  sortableFields: string[]
  onSort: (field: string) => void
}

function title(p: ProviderList): string {
  const base =
    p.entityType === 'Organization' ? formatName(p.organizationName) : formatName(p.displayName)
  const cred = formatCredential(p.credential)
  return cred && p.entityType !== 'Organization' ? `${base}, ${cred}` : base
}

function place(p: ProviderList): string {
  return [formatName(p.practiceCity), p.practiceState].filter(Boolean).join(', ')
}

export function ResultsList({ items, state, sortableFields, onSort }: Props) {
  const sort = sortOf(state)
  const header = (label: string, field: string) => {
    if (!sortableFields.includes(field)) return label
    const active = sort?.field === field
    return (
      <button type="button" onClick={() => onSort(field)}>
        {label}
        {active ? (sort.direction === 'Asc' ? ' ▲' : ' ▼') : ''}
      </button>
    )
  }
  const ariaSort = (field: string) =>
    sort?.field === field ? (sort.direction === 'Asc' ? 'ascending' : 'descending') : undefined

  return (
    <>
      <table className="results-table">
        <thead>
          <tr>
            <th aria-sort={ariaSort('LastName')}>{header('Name', 'LastName')}</th>
            <th>NPI</th>
            <th>Specialty</th>
            <th aria-sort={ariaSort('PracticeCity')}>{header('Location', 'PracticeCity')}</th>
            <th>Phone</th>
            <th>Status</th>
          </tr>
        </thead>
        <tbody>
          {items.map((p) => (
            <tr key={p.npi}>
              <td>
                <Link to={`/provider/${p.npi}`}>{title(p) || p.npi}</Link>
              </td>
              <td>{p.npi}</td>
              <td>{p.primaryTaxonomy ?? p.primaryTaxonomyCode ?? ''}</td>
              <td>{place(p)}</td>
              <td>{formatPhone(p.practicePhone)}</td>
              <td>
                <StatusBadge isActive={p.isActive} />
              </td>
            </tr>
          ))}
        </tbody>
      </table>
      <div className="result-cards">
        {items.map((p) => (
          <article key={p.npi} className="card">
            <h2>
              <Link to={`/provider/${p.npi}`}>{title(p) || p.npi}</Link>
            </h2>
            <p className="muted">
              NPI {p.npi} · {p.primaryTaxonomy ?? p.primaryTaxonomyCode ?? ''}
            </p>
            <p>
              {place(p)}
              {p.enumerationDate ? ` · NPI since ${formatDate(p.enumerationDate)}` : ''}
            </p>
            <StatusBadge isActive={p.isActive} />
          </article>
        ))}
      </div>
    </>
  )
}
