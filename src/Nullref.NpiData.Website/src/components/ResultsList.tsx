import type { ReactNode } from 'react'
import { Link } from 'react-router-dom'
import type { ProviderList } from '../lib/api'
import { initials, joinParts, sortLabel, toneStyle } from '../lib/display'
import {
  formatCredential,
  formatDate,
  formatMiles,
  formatName,
  formatPhone,
  formatPostalCode,
} from '../lib/format'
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

/** "Atlanta, GA 30342" */
function place(p: ProviderList): string {
  const zip = formatPostalCode(p.practicePostalCode).slice(0, 10)
  return joinParts([joinParts([formatName(p.practiceCity), p.practiceState]), zip], ' ')
}

function Icon({ children }: { children: ReactNode }) {
  return (
    <svg
      width="15"
      height="15"
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="2"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      {children}
    </svg>
  )
}
const PulseIcon = () => (
  <Icon>
    <path d="M3 12h4l2-5 4 10 2-5h6" />
  </Icon>
)
const PinIcon = () => (
  <Icon>
    <path d="M12 21s7-6.2 7-11a7 7 0 10-14 0c0 4.8 7 11 7 11zM12 12a2.5 2.5 0 100-5 2.5 2.5 0 000 5z" />
  </Icon>
)
const PhoneIcon = () => (
  <Icon>
    <path d="M5 4h4l2 5-2.5 1.5a11 11 0 005 5L15 13l5 2v4a2 2 0 01-2 2A16 16 0 013 6a2 2 0 012-2z" />
  </Icon>
)

/** Sort controls: the table headers used to do this, the two-row items have no columns. */
function SortBar({ state, sortableFields: allFields, onSort }: Omit<Props, 'items'>) {
  // Distance only means something when searching near a ZIP, and then it is the order the API uses unless another is chosen.
  const near = !!state.nearPostalCode
  const sortableFields = allFields.filter((f) => near || f !== 'DistanceMiles')
  const sort = sortOf(state) ?? (near ? { field: 'DistanceMiles', direction: 'Asc' as const } : null)
  if (sortableFields.length === 0) return null
  return (
    <div className="sortbar" role="group" aria-label="Sort results">
      <span>Sort by</span>
      {sortableFields.map((f) => {
        const active = sort?.field === f
        return (
          <button
            key={f}
            type="button"
            className={active ? 'sort-pill is-active' : 'sort-pill'}
            aria-pressed={active}
            aria-label={`Sort by ${sortLabel(f)}${active ? (sort.direction === 'Asc' ? ', ascending' : ', descending') : ''}`}
            onClick={() => onSort(f)}
          >
            {sortLabel(f)}
            {active ? (sort.direction === 'Asc' ? ' ▲' : ' ▼') : ''}
          </button>
        )
      })}
    </div>
  )
}

export function ResultsList({ items, state, sortableFields, onSort }: Props) {
  return (
    <>
      <SortBar state={state} sortableFields={sortableFields} onSort={onSort} />
      <ul className="result-list" style={{ marginTop: '0.75rem' }}>
        {items.map((p) => {
          const isOrg = p.entityType === 'Organization'
          const name = title(p) || p.npi
          const specialty = p.primaryTaxonomy ?? p.primaryTaxonomyCode
          const where = place(p)
          const phone = formatPhone(p.practicePhone)
          return (
            <li key={p.npi} className="result" style={toneStyle(p.npi)}>
              <div className="result-top">
                <span className="avatar" aria-hidden="true">
                  {initials(isOrg ? p.organizationName : p.displayName)}
                </span>
                <div className="result-name">
                  <Link to={`/provider/${p.npi}`}>{name}</Link>
                  <small>{isOrg ? 'Organization' : 'Individual'}</small>
                </div>
                <span className="result-npi">NPI {p.npi}</span>
                <StatusBadge isActive={p.isActive} isExcluded={p.isExcluded} />
              </div>
              <div className="result-bottom">
                {specialty ? (
                  <span className="result-meta is-specialty">
                    <PulseIcon />
                    {specialty}
                  </span>
                ) : null}
                {where ? (
                  <span className="result-meta">
                    <PinIcon />
                    {where}
                    {p.distanceMiles != null ? ` · ${formatMiles(p.distanceMiles)}` : ''}
                    {p.secondaryLocationCount > 0
                      ? ` · +${p.secondaryLocationCount} ${p.secondaryLocationCount === 1 ? 'location' : 'locations'}`
                      : ''}
                  </span>
                ) : null}
                {p.matchedLocation ? (
                  <span className="result-meta">
                    <PinIcon />
                    Matched at {[p.matchedLocation.city, p.matchedLocation.state].filter(Boolean).join(', ')}
                  </span>
                ) : null}
                {phone ? (
                  <span className="result-meta">
                    <PhoneIcon />
                    {phone}
                  </span>
                ) : null}
                {isOrg && p.billingClinicianCount != null && p.billingClinicianCount > 0 ? (
                  <span className="result-meta">
                    <Link to={`/organization/${p.npi}`}>
                      {p.billingClinicianCount.toLocaleString('en-US')}{' '}
                      {p.billingClinicianCount === 1 ? 'clinician bills' : 'clinicians bill'} Medicare through this organization
                    </Link>
                  </span>
                ) : null}
                {p.enumerationDate || p.lastUpdateDate ? (
                  <span className="result-meta result-dates">
                    {p.enumerationDate ? `NPI since ${formatDate(p.enumerationDate)}` : ''}
                    {p.enumerationDate && p.lastUpdateDate ? ' · ' : ''}
                    {p.lastUpdateDate ? `Updated ${formatDate(p.lastUpdateDate)}` : ''}
                  </span>
                ) : null}
              </div>
            </li>
          )
        })}
      </ul>
    </>
  )
}
