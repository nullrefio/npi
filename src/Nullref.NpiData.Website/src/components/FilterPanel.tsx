import { useState } from 'react'
import type { FormEvent } from 'react'
import { STATES } from '../lib/states'
import { clearedFilters, hasAnyFilter } from '../lib/searchParams'
import type { AddressType, EntityType, SearchState, Sex, StatusFilter } from '../lib/searchParams'
import { TaxonomyPicker } from './TaxonomyPicker'

interface Props {
  value: SearchState
  /** Field errors from a 422, keyed by lower-case field name. */
  errors?: Record<string, string[]>
  onSubmit: (next: SearchState) => void
  onReset: () => void
}

const CREDENTIALS = ['MD', 'DO', 'NP', 'PA', 'RN', 'DDS', 'DPT', 'PT', 'OT', 'PHD', 'PSYD', 'LCSW']

function toggle<T>(list: T[], item: T): T[] {
  return list.includes(item) ? list.filter((x) => x !== item) : [...list, item]
}

export function FilterPanel({ value, errors = {}, onSubmit, onReset }: Props) {
  const [draft, setDraft] = useState<SearchState>(value)
  const set = <K extends keyof SearchState>(key: K, v: SearchState[K]) =>
    setDraft((d) => ({ ...d, [key]: v }))
  const submit = (e: FormEvent) => {
    e.preventDefault()
    onSubmit(draft)
  }
  // Resets the form too, because the URL may not change (already everyone) and the panel is only re-keyed on a URL change.
  const clearAll = () => {
    setDraft(clearedFilters(value))
    onReset()
  }
  const err = (field: string) =>
    errors[field.toLowerCase()]?.map((m) => (
      <p key={m} className="field-error" role="alert">
        {m}
      </p>
    ))

  const text = (
    key: keyof SearchState & string,
    label: string,
    extra?: { placeholder?: string; type?: string },
  ) => (
    <div className="field">
      <label htmlFor={`f-${key}`}>{label}</label>
      <input
        id={`f-${key}`}
        type={extra?.type ?? 'text'}
        placeholder={extra?.placeholder}
        value={draft[key] as string}
        onChange={(e) => set(key, e.target.value as never)}
        aria-invalid={errors[key.toLowerCase()] ? true : undefined}
      />
      {err(key)}
    </div>
  )

  return (
    <form className="filters card" onSubmit={submit} aria-label="Search filters">
      <div className="filters-top">
        <button
          type="button"
          className="btn btn-quiet"
          onClick={clearAll}
          disabled={!hasAnyFilter(draft)}
        >
          Clear all
        </button>
      </div>
      <fieldset>
        <legend>Name</legend>
        {text('search', 'NPI or name')}
        {text('lastName', 'Last name (starts with)')}
        {text('firstName', 'First name (starts with)')}
        {text('organizationName', 'Organization name')}
        <label>
          <input
            type="checkbox"
            style={{ width: 'auto' }}
            checked={draft.includeOtherNames}
            onChange={(e) => set('includeOtherNames', e.target.checked)}
          />{' '}
          Include former names
        </label>
      </fieldset>
      <fieldset>
        <legend>Provider</legend>
        {(['Individual', 'Organization'] as EntityType[]).map((t) => (
          <label key={t}>
            <input
              type="checkbox"
              style={{ width: 'auto' }}
              checked={draft.entityTypeFilter.includes(t)}
              onChange={() => set('entityTypeFilter', toggle(draft.entityTypeFilter, t))}
            />{' '}
            {t === 'Individual' ? 'Individuals' : 'Organizations'}
          </label>
        ))}
        <div className="field">
          <label htmlFor="f-credential">Credential</label>
          <select
            id="f-credential"
            multiple
            size={4}
            value={draft.credentialFilter}
            onChange={(e) =>
              set(
                'credentialFilter',
                Array.from(e.target.selectedOptions, (o) => o.value),
              )
            }
          >
            {CREDENTIALS.map((c) => (
              <option key={c} value={c}>
                {c}
              </option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="f-sex">Sex</label>
          <select
            id="f-sex"
            multiple
            size={3}
            value={draft.sexFilter}
            onChange={(e) =>
              set(
                'sexFilter',
                Array.from(e.target.selectedOptions, (o) => o.value as Sex),
              )
            }
          >
            <option value="Male">Male</option>
            <option value="Female">Female</option>
            <option value="NotSpecified">Not specified</option>
          </select>
        </div>
        <TaxonomyPicker
          selected={draft.taxonomyFilter}
          onChange={(c) => set('taxonomyFilter', c)}
        />
        <label>
          <input
            type="checkbox"
            style={{ width: 'auto' }}
            checked={draft.primaryTaxonomyOnly}
            onChange={(e) => set('primaryTaxonomyOnly', e.target.checked)}
          />{' '}
          Primary specialty only
        </label>
      </fieldset>
      <fieldset>
        <legend>Location</legend>
        <div className="field">
          <label htmlFor="f-address">Address to search</label>
          <select
            id="f-address"
            value={draft.addressType}
            onChange={(e) => set('addressType', e.target.value as AddressType)}
          >
            <option value="PracticeLocation">Practice location</option>
            <option value="Mailing">Mailing address</option>
            <option value="Any">Either</option>
          </select>
        </div>
        <div className="field">
          <label htmlFor="f-state">State</label>
          <select
            id="f-state"
            multiple
            size={5}
            value={draft.stateFilter}
            onChange={(e) =>
              set(
                'stateFilter',
                Array.from(e.target.selectedOptions, (o) => o.value),
              )
            }
          >
            {STATES.map((s) => (
              <option key={s.code} value={s.code}>
                {s.name}
              </option>
            ))}
          </select>
        </div>
        {text('city', 'City')}
        {text('postalCode', 'ZIP code')}
        {text('phone', 'Phone')}
      </fieldset>
      <fieldset>
        <legend>License</legend>
        {text('licenseStateCode', 'License state')}
        {text('licenseNumber', 'License number')}
        {text('authorizedOfficialLastName', 'Authorized official last name')}
      </fieldset>
      <fieldset>
        <legend>Status and dates</legend>
        <div className="field">
          <label htmlFor="f-status">Status</label>
          <select
            id="f-status"
            value={draft.status}
            onChange={(e) => set('status', e.target.value as StatusFilter)}
          >
            <option value="Active">Active</option>
            <option value="Deactivated">Deactivated</option>
            <option value="All">All</option>
          </select>
        </div>
        {text('enumerationDateFrom', 'Enumerated from', { type: 'date' })}
        {text('enumerationDateTo', 'Enumerated to', { type: 'date' })}
        {text('lastUpdateDateFrom', 'Updated from', { type: 'date' })}
        {text('lastUpdateDateTo', 'Updated to', { type: 'date' })}
      </fieldset>
      <button type="submit" className="btn btn-block">
        Search
      </button>
    </form>
  )
}
