import type { ProviderChange, ProviderChangeType } from './api'
import { nppesUrl } from './format'

/**
 * Change history (plan W3.4). The wording is neutral: a change is a dated fact about a public record, never a judgment about the provider.
 * The text of each entry comes from the API (built from the new values only); this file only names the type and points to the source.
 */
export const CHANGE_TYPE_LABELS: Record<ProviderChangeType, string> = {
  Unknown: 'Change',
  NewProvider: 'New NPI',
  Deactivated: 'Deactivated',
  Reactivated: 'Reactivated',
  NameChanged: 'Name',
  PracticeAddressChanged: 'Practice address',
  MailingAddressChanged: 'Mailing address',
  TaxonomyChanged: 'Specialty or license listing',
  CredentialChanged: 'Credential',
  ExclusionAdded: 'Exclusion listed',
  ExclusionRemoved: 'Exclusion removed or reinstated',
  MedicareRevoked: 'Medicare revocation',
  MedicareOptOutStarted: 'Medicare opt-out',
  MedicareOptOutEnded: 'Medicare opt-out end',
  LicenseStatusChanged: 'License status',
  PendingEnrollmentAdded: 'Pending Medicare enrollment',
  PendingEnrollmentCleared: 'Pending Medicare enrollment cleared',
}

/** The types the `/changes` filter offers: every one the importers can write today. */
export const FEED_TYPES: readonly ProviderChangeType[] = [
  'NewProvider',
  'Deactivated',
  'Reactivated',
  'NameChanged',
  'PracticeAddressChanged',
  'MailingAddressChanged',
  'TaxonomyChanged',
  'CredentialChanged',
  'ExclusionAdded',
  'ExclusionRemoved',
  'MedicareRevoked',
  'MedicareOptOutStarted',
  'MedicareOptOutEnded',
  'PendingEnrollmentAdded',
  'PendingEnrollmentCleared',
]

export const typeLabel = (type: string): string =>
  CHANGE_TYPE_LABELS[type as ProviderChangeType] ?? 'Change'

/** Where a reader can check the change: the registry or list the importer read it from. */
export function changeSource(change: Pick<ProviderChange, 'changeType' | 'npi'>): { label: string; url: string } {
  switch (change.changeType) {
    case 'ExclusionAdded':
    case 'ExclusionRemoved':
      return { label: 'HHS-OIG exclusions list', url: 'https://oig.hhs.gov/exclusions/exclusions_list.asp' }
    case 'MedicareRevoked':
      return { label: 'CMS revoked Medicare providers', url: 'https://data.cms.gov/' }
    case 'MedicareOptOutStarted':
    case 'MedicareOptOutEnded':
      return { label: 'CMS opt-out affidavits', url: 'https://data.cms.gov/' }
    case 'PendingEnrollmentAdded':
    case 'PendingEnrollmentCleared':
      return { label: 'CMS pending enrollment files', url: 'https://data.cms.gov/' }
    default:
      return { label: 'NPPES registry', url: nppesUrl(change.npi) }
  }
}

/** A profile's history shows open up to this many entries and collapsed above it. */
export const HISTORY_OPEN_LIMIT = 5

export interface ChangesState {
  types: ProviderChangeType[]
  state: string
  /** The cursor of the page being shown (`beforeSequence`); null is the newest page. */
  before: number | null
  /** The cursors of the pages before this one, newest first page first, so Previous needs no extra request. */
  trail: number[]
}

export const EMPTY_CHANGES: ChangesState = { types: [], state: '', before: null, trail: [] }
export const CHANGES_PAGE_SIZE = 50

const known = new Set<string>(FEED_TYPES)

export function parseChangesParams(params: URLSearchParams): ChangesState {
  const num = (v: string | null) => (v && /^\d{1,15}$/.test(v) && Number(v) > 0 ? Number(v) : null)
  const state = (params.get('state') ?? '').trim().toUpperCase()
  const trail = (params.get('trail') ?? '')
    .split(',')
    .filter((x) => /^\d{1,15}$/.test(x))
    .map(Number)
  return {
    types: params.getAll('type').filter((t): t is ProviderChangeType => known.has(t)),
    state: /^[A-Z]{2}$/.test(state) ? state : '',
    before: num(params.get('before')),
    trail,
  }
}

export function serializeChangesParams(s: ChangesState): URLSearchParams {
  const q = new URLSearchParams()
  s.types.forEach((t) => q.append('type', t))
  if (s.state) q.set('state', s.state)
  if (s.before !== null) q.set('before', String(s.before))
  if (s.trail.length > 0) q.set('trail', s.trail.join(','))
  return q
}

/** Next page: the page we are on joins the trail, and the API's cursor becomes the position. */
export const nextState = (s: ChangesState, nextBefore: number): ChangesState => ({
  ...s,
  before: nextBefore,
  trail: s.before === null ? [...s.trail, 0] : [...s.trail, s.before],
})

/** Previous page: the last cursor of the trail (0 stands for the newest page). */
export function previousState(s: ChangesState): ChangesState | null {
  if (s.trail.length === 0) return null
  const last = s.trail[s.trail.length - 1]
  return { ...s, before: last === 0 ? null : last, trail: s.trail.slice(0, -1) }
}

/** Changing a filter starts again from the newest change. */
export const withFilters = (types: ProviderChangeType[], state: string): ChangesState => ({
  types,
  state,
  before: null,
  trail: [],
})
