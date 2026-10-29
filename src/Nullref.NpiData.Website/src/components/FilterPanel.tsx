import { useState } from 'react'
import type { CSSProperties, FormEvent, ReactNode } from 'react'
import { STATES } from '../lib/states'
import { useFeatures } from '../lib/queries'
import { SEARCH_PRESETS, hasMovedHistory, isPresetApplied, togglePreset } from '../lib/searchPresets'
import {
  DEFAULT_RADIUS_MILES,
  ENDPOINT_TYPES,
  HPSA_DISCIPLINES,
  RADIUS_MILES,
  SIGNAL_BILLING_ORGANIZATIONS,
  SIGNAL_GROUP_SIZES,
  SIGNAL_LICENSE_STATES,
  SIGNAL_MOVED_DAYS,
  SIGNAL_OUT_OF_STATE_DAYS,
  SIGNAL_VOLUME_PERCENTILES,
  clearedFilters,
  hasAnyFilter,
} from '../lib/searchParams'
import type {
  AddressType,
  EntityType,
  ExclusionFilter,
  SearchState,
  Sex,
  StatusFilter,
} from '../lib/searchParams'
import { FacilityPicker } from './FacilityPicker'
import { HcpcsInput } from './HcpcsInput'
import { MedicareSpecialtyInput } from './MedicareSpecialtyInput'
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

type SectionKey = 'name' | 'provider' | 'location' | 'clinician' | 'license' | 'signals' | 'status'

/** How many filters in each section are set, so a collapsed section still shows it is doing something. */
function sectionCounts(d: SearchState): Record<SectionKey, number> {
  const n = (...flags: boolean[]) => flags.filter(Boolean).length
  return {
    name: n(!!d.search, !!d.lastName, !!d.firstName, !!d.organizationName, d.includeOtherNames),
    provider: n(
      d.entityTypeFilter.length > 0,
      d.credentialFilter.length > 0,
      d.sexFilter.length > 0,
      d.taxonomyFilter.length > 0,
      d.primaryTaxonomyOnly,
      d.endpointTypeFilter.length > 0,
    ),
    location: n(
      d.stateFilter.length > 0,
      !!d.city,
      !!d.postalCode,
      !!d.nearPostalCode,
      d.inShortageCountyFilter.length > 0,
      d.inUnderservedCounty,
      d.countyFipsFilter.length > 0,
      !!d.phone,
      d.addressType !== 'PracticeLocation',
      d.includeSecondaryLocations,
    ),
    clinician: n(
      !!d.graduationYearFrom,
      !!d.graduationYearTo,
      !!d.medicalSchool,
      d.facilityCcnFilter.length > 0,
      d.performsHcpcsFilter.length > 0,
      d.prescribesInPartD,
      !!d.groupPacId,
      d.offersTelehealth,
      d.acceptsMedicareAssignment,
      d.medicareEnrolled,
      d.medicareOptedOut,
      d.isOpioidTreatmentProgram,
      d.canOrderAndRefer,
      !!d.reassignsToNpi,
      d.medicareSpecialtyFilter.length > 0,
    ),
    license: n(!!d.licenseStateCode, !!d.licenseNumber, !!d.authorizedOfficialLastName),
    signals: n(
      !!d.minLicenseStateCount,
      !!d.outOfStateLicenseWithinDays,
      !!d.minBillingOrganizationCount,
      !!d.maxGroupSize,
      !!d.minMedicareVolumePercentile,
      !!d.practiceAddressChangedWithinDays,
    ),
    status: n(
      d.status !== 'Active',
      d.exclusionStatus !== 'Any',
      !!d.enumerationDateFrom,
      !!d.enumerationDateTo,
      !!d.lastUpdateDateFrom,
      !!d.lastUpdateDateTo,
    ),
  }
}

function Section({
  id,
  title,
  color,
  count,
  open,
  onToggle,
  children,
}: {
  id: SectionKey
  title: string
  color: string
  count: number
  open: boolean
  onToggle: (id: SectionKey, open: boolean) => void
  children: ReactNode
}) {
  return (
    <details
      className="fsec"
      open={open}
      style={{ '--sec': color } as CSSProperties}
      onToggle={(e) => onToggle(id, (e.currentTarget as HTMLDetailsElement).open)}
    >
      <summary>
        <span className="fsec-dot" aria-hidden="true" />
        {title}
        {count > 0 ? (
          <span className="fsec-count" aria-label={`${count} filter${count === 1 ? '' : 's'} set`}>
            {count}
          </span>
        ) : null}
        <span className="fsec-chevron" aria-hidden="true" />
      </summary>
      <div className="fsec-body">{children}</div>
    </details>
  )
}

export function FilterPanel({ value, errors = {}, onSubmit, onReset }: Props) {
  const [draft, setDraft] = useState<SearchState>(value)
  // Name is always open to start; any other section opens on its own when it already holds a filter.
  const [openSections, setOpenSections] = useState<Record<SectionKey, boolean>>(() => {
    const c = sectionCounts(value)
    return {
      name: true,
      provider: c.provider > 0,
      location: c.location > 0,
      clinician: c.clinician > 0,
      license: c.license > 0,
      signals: c.signals > 0,
      status: c.status > 0,
    }
  })
  const toggleSection = (id: SectionKey, open: boolean) =>
    setOpenSections((o) => (o[id] === open ? o : { ...o, [id]: open }))
  const counts = sectionCounts(draft)
  const features = useFeatures()
  const signalsOn = features.data?.recruiterSignals === true
  const movedOn = signalsOn && hasMovedHistory(features.data?.changeHistoryStart, new Date())
  const set = <K extends keyof SearchState>(key: K, v: SearchState[K]) =>
    // Emptying the last name disables the first name box, so it is cleared with it.
    setDraft((d) => ({ ...d, [key]: v, ...(key === 'lastName' && !String(v).trim() ? { firstName: '' } : {}) }))
  const submit = (e: FormEvent) => {
    e.preventDefault()
    // A first name only refines a last name search, so one left over from a cleared last name is dropped.
    const next = draft.lastName.trim() ? draft : { ...draft, firstName: '' }
    onSubmit(next.nearPostalCode ? next : { ...next, radiusMiles: '' })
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
    extra?: { placeholder?: string; type?: string; disabled?: boolean },
  ) => (
    <div className="field">
      <label htmlFor={`f-${key}`}>{label}</label>
      <input
        id={`f-${key}`}
        type={extra?.type ?? 'text'}
        placeholder={extra?.placeholder}
        disabled={extra?.disabled}
        value={draft[key] as string}
        onChange={(e) => set(key, e.target.value as never)}
        aria-invalid={errors[key.toLowerCase()] ? true : undefined}
      />
      {err(key)}
    </div>
  )

  /** A choice of whole numbers, with "Any" for none. `suffix` completes each option ("30 days"). */
  const choice = (
    key: keyof SearchState & string,
    label: string,
    values: readonly number[],
    option: (n: number) => string,
  ) => (
    <div className="field">
      <label htmlFor={`f-${key}`}>{label}</label>
      <select id={`f-${key}`} value={draft[key] as string} onChange={(e) => set(key, e.target.value as never)}>
        <option value="">Any</option>
        {values.map((n) => (
          <option key={n} value={String(n)}>
            {option(n)}
          </option>
        ))}
      </select>
      {err(key)}
    </div>
  )

  return (
    <form className="filters card" onSubmit={submit} aria-label="Search filters">
      <div className="filters-top">
        <span className="filters-title">Filters</span>
        <button
          type="button"
          className="btn btn-quiet btn-small"
          onClick={clearAll}
          disabled={!hasAnyFilter(draft)}
        >
          Clear all
        </button>
      </div>
      {signalsOn ? (
        <div className="chips" role="group" aria-label="Search presets">
          {SEARCH_PRESETS.map((preset) => {
            const now = new Date()
            const applied = isPresetApplied(draft, preset, now)
            return (
              <button
                key={preset.id}
                type="button"
                className={applied ? 'chip is-on' : 'chip'}
                aria-pressed={applied}
                onClick={() => onSubmit({ ...draft, ...togglePreset(draft, preset, now) })}
              >
                {preset.name}
              </button>
            )
          })}
        </div>
      ) : null}
      <div className="filters-scroll">
        <Section
          id="name"
          title="Name"
          color="var(--color-accent)"
          count={counts.name}
          open={openSections.name}
          onToggle={toggleSection}
        >
          {text('search', 'NPI or name')}
          {text('lastName', 'Last name (starts with)')}
          {text('firstName', 'First name (starts with)', {
            disabled: !draft.lastName.trim(),
            placeholder: draft.lastName.trim() ? undefined : 'Enter a last name first',
          })}
          {text('organizationName', 'Organization name')}
          <label className="check">
            <input
              type="checkbox"
              checked={draft.includeOtherNames}
              onChange={(e) => set('includeOtherNames', e.target.checked)}
            />
            Include former and other names
          </label>
        </Section>
        <Section
          id="provider"
          title="Provider and specialty"
          color="var(--color-violet)"
          count={counts.provider}
          open={openSections.provider}
          onToggle={toggleSection}
        >
          {(['Individual', 'Organization'] as EntityType[]).map((t) => (
            <label key={t} className="check">
              <input
                type="checkbox"
                checked={draft.entityTypeFilter.includes(t)}
                onChange={() => set('entityTypeFilter', toggle(draft.entityTypeFilter, t))}
              />
              {t === 'Individual' ? 'Individuals' : 'Organizations'}
            </label>
          ))}
          <div className="field" style={{ marginTop: '0.7rem' }}>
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
          <label className="check">
            <input
              type="checkbox"
              checked={draft.primaryTaxonomyOnly}
              onChange={(e) => set('primaryTaxonomyOnly', e.target.checked)}
            />
            Primary specialty only
          </label>
          <div className="field" style={{ marginTop: '0.7rem' }}>
            <span className="field-label">Electronic endpoint</span>
            {ENDPOINT_TYPES.map((t) => (
              <label key={t} className="check">
                <input
                  type="checkbox"
                  checked={draft.endpointTypeFilter.includes(t)}
                  onChange={() => set('endpointTypeFilter', toggle(draft.endpointTypeFilter, t))}
                />
                {t}
              </label>
            ))}
          </div>
        </Section>
        <Section
          id="location"
          title="Location"
          color="var(--color-amber)"
          count={counts.location}
          open={openSections.location}
          onToggle={toggleSection}
        >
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
          <label className="check">
            <input
              type="checkbox"
              checked={draft.includeSecondaryLocations}
              onChange={(e) => set('includeSecondaryLocations', e.target.checked)}
            />
            Include other practice locations
          </label>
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
          {text('nearPostalCode', 'Near ZIP code', { placeholder: 'e.g. 30303' })}
          <div className="field">
            <label htmlFor="f-radiusMiles">Within</label>
            <select
              id="f-radiusMiles"
              value={draft.radiusMiles}
              disabled={!draft.nearPostalCode}
              onChange={(e) => set('radiusMiles', e.target.value)}
              aria-invalid={errors.radiusmiles ? true : undefined}
            >
              {RADIUS_MILES.map((m) => (
                <option key={m} value={m === DEFAULT_RADIUS_MILES ? '' : String(m)}>
                  {m} miles
                </option>
              ))}
            </select>
            {err('radiusMiles')}
            <p className="muted fine">
              Practice locations only, measured from ZIP center to ZIP center, so distances are approximate.
            </p>
          </div>
          {text('phone', 'Phone')}
          <fieldset className="field">
            <legend>County has a HRSA shortage designation</legend>
            {HPSA_DISCIPLINES.map((d) => (
              <label key={d.value} className="check">
                <input
                  type="checkbox"
                  checked={draft.inShortageCountyFilter.includes(d.value)}
                  onChange={() =>
                    set('inShortageCountyFilter', toggle(draft.inShortageCountyFilter, d.value))
                  }
                />
                {d.label}
              </label>
            ))}
            <p className="muted fine">
              Matches providers whose practice ZIP code lies mostly in a county with a geographic
              or population designation. Many designations cover only part of a county, so this is
              approximate.
            </p>
          </fieldset>
          <label className="check">
            <input
              type="checkbox"
              checked={draft.inUnderservedCounty}
              onChange={(e) => set('inUnderservedCounty', e.target.checked)}
            />
            County has a medically underserved area designation
          </label>
        </Section>
        <Section
          id="clinician"
          title="Training and affiliations"
          color="var(--color-primary)"
          count={counts.clinician}
          open={openSections.clinician}
          onToggle={toggleSection}
        >
          {text('medicalSchool', 'Medical school')}
          <div className="field-row">
            {text('graduationYearFrom', 'Graduated from', {
              placeholder: 'e.g. 1995',
              type: 'number',
            })}
            {text('graduationYearTo', 'Graduated to', { placeholder: 'e.g. 2010', type: 'number' })}
          </div>
          <FacilityPicker
            selected={draft.facilityCcnFilter}
            onChange={(c) => set('facilityCcnFilter', c)}
          />
          {text('groupPacId', 'Group PAC ID')}
          <div className="field">
            <label htmlFor="f-reassignsToNpi">Bills Medicare through (organization NPI)</label>
            <input
              id="f-reassignsToNpi"
              type="text"
              inputMode="numeric"
              maxLength={10}
              placeholder="10 digits"
              value={draft.reassignsToNpi}
              onChange={(e) => set('reassignsToNpi', e.target.value.replace(/\D/g, '').slice(0, 10))}
              aria-invalid={
                draft.reassignsToNpi.length > 0 && draft.reassignsToNpi.length < 10 ? true : undefined
              }
            />
            {draft.reassignsToNpi.length > 0 && draft.reassignsToNpi.length < 10 ? (
              <p className="field-error" role="alert">
                The organization NPI must be 10 digits.
              </p>
            ) : null}
            {err('reassignsToNpi')}
            <p className="muted fine">
              Clinicians who reassign their Medicare benefits to this organization. Where a clinician bills, not who
              employs them.
            </p>
          </div>
          <MedicareSpecialtyInput
            codes={draft.medicareSpecialtyFilter}
            onChange={(c) => set('medicareSpecialtyFilter', c)}
          />
          <HcpcsInput
            codes={draft.performsHcpcsFilter}
            onChange={(c) => set('performsHcpcsFilter', c)}
          />
          <label className="check">
            <input
              type="checkbox"
              checked={draft.offersTelehealth}
              onChange={(e) => set('offersTelehealth', e.target.checked)}
            />
            Offers telehealth
          </label>
          <label className="check">
            <input
              type="checkbox"
              checked={draft.acceptsMedicareAssignment}
              onChange={(e) => set('acceptsMedicareAssignment', e.target.checked)}
            />
            Accepts Medicare assignment
          </label>
          <label className="check">
            <input
              type="checkbox"
              checked={draft.medicareEnrolled}
              onChange={(e) => set('medicareEnrolled', e.target.checked)}
            />
            Enrolled in Medicare
          </label>
          <label className="check">
            <input
              type="checkbox"
              checked={draft.canOrderAndRefer}
              onChange={(e) => set('canOrderAndRefer', e.target.checked)}
            />
            Can order and refer Medicare services
          </label>
          <label className="check">
            <input
              type="checkbox"
              checked={draft.medicareOptedOut}
              onChange={(e) => set('medicareOptedOut', e.target.checked)}
            />
            Opted out of Medicare
          </label>
          <label className="check">
            <input
              type="checkbox"
              checked={draft.isOpioidTreatmentProgram}
              onChange={(e) => set('isOpioidTreatmentProgram', e.target.checked)}
            />
            Medicare-enrolled opioid treatment program
          </label>
          <label className="check">
            <input
              type="checkbox"
              checked={draft.prescribesInPartD}
              onChange={(e) => set('prescribesInPartD', e.target.checked)}
            />
            Prescribes in Medicare Part D
          </label>
          <p className="muted fine">
            From CMS Doctors and Clinicians and the CMS Medicare enrollment files. A provider a file
            does not list is never matched by these filters, and not being listed does not mean
            &ldquo;no&rdquo;.
          </p>
        </Section>
        <Section
          id="license"
          title="License and official"
          color="var(--color-pink)"
          count={counts.license}
          open={openSections.license}
          onToggle={toggleSection}
        >
          {text('licenseStateCode', 'License state')}
          {text('licenseNumber', 'License number')}
          {text('authorizedOfficialLastName', 'Authorized official last name')}
        </Section>
        {signalsOn ? (
          <Section
            id="signals"
            title="Licenses and billing"
            color="var(--color-violet)"
            count={counts.signals}
            open={openSections.signals}
            onToggle={toggleSection}
          >
            {choice('minLicenseStateCount', 'Licensed in at least', SIGNAL_LICENSE_STATES, (n) => `${n} states`)}
            {choice('outOfStateLicenseWithinDays', 'License issued outside the practice state', SIGNAL_OUT_OF_STATE_DAYS, (n) => `in the last ${n} days`)}
            {choice('minBillingOrganizationCount', 'Bills Medicare through at least', SIGNAL_BILLING_ORGANIZATIONS, (n) => `${n} organizations`)}
            {choice('maxGroupSize', 'Largest group listed', SIGNAL_GROUP_SIZES, (n) => (n === 1 ? 'solo (1)' : `${n} or fewer`))}
            {choice('minMedicareVolumePercentile', 'Medicare volume at or above', SIGNAL_VOLUME_PERCENTILES, (n) => `the ${n}th percentile`)}
            {movedOn
              ? choice('practiceAddressChangedWithinDays', 'Practice address changed', SIGNAL_MOVED_DAYS, (n) => `in the last ${n} days`)
              : null}
            <p className="muted fine">
              Counts and dates from state board files, CMS Medicare reassignments and the change feed. Billing is not
              employment, and a provider a file does not list is never matched by these filters.
            </p>
          </Section>
        ) : null}
        <Section
          id="status"
          title="Status and dates"
          color="var(--color-sky)"
          count={counts.status}
          open={openSections.status}
          onToggle={toggleSection}
        >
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
          <div className="field">
            <label htmlFor="f-exclusion">Exclusion lists (HHS-OIG, SAM.gov, some states)</label>
            <select
              id="f-exclusion"
              value={draft.exclusionStatus}
              onChange={(e) => set('exclusionStatus', e.target.value as ExclusionFilter)}
            >
              <option value="Any">Any</option>
              <option value="ExcludedOnly">Listed (exclusion in effect)</option>
              <option value="NotExcluded">Not listed</option>
            </select>
          </div>
          {text('enumerationDateFrom', 'Enumerated from', { type: 'date' })}
          {text('enumerationDateTo', 'Enumerated to', { type: 'date' })}
          {text('lastUpdateDateFrom', 'Updated from', { type: 'date' })}
          {text('lastUpdateDateTo', 'Updated to', { type: 'date' })}
        </Section>
      </div>
      <div className="filters-submit">
        <button type="submit" className="btn btn-block">
          Search
        </button>
      </div>
    </form>
  )
}
