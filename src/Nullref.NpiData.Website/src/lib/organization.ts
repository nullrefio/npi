import type { Organization } from './api'
import type { LabeledValue } from './chartScale'
import { formatFull } from './chartScale'
import { formatName } from './format'
import type { ChartTable } from '../components/charts/ChartFrame'
import type { ZipPoint } from './zipPoints'

/** The one sentence that says what an organization page is, on the page, in the search results and in the documentation. */
export const ORGANIZATION_LIMIT_TEXT =
  "Built from Medicare reassignments: where clinicians bill Medicare, not who employs them. Clinicians who don't bill Medicare aren't counted."

export const ORGANIZATION_SOURCE = { kind: 'CmsPpefReassignment', label: 'CMS Medicare Provider Enrollment (PPEF) reassignments' } as const

export const CLINICIANS_PAGE_SIZE = 25
export const LEADERBOARD_PAGE_SIZE = 25
export const SPECIALTY_ROWS = 12

const plural = (n: number, one: string, many = `${one}s`) => `${formatFull(n)} ${n === 1 ? one : many}`

export interface OrganizationView {
  name: string
  place: string
  /** Stat tiles: value is already formatted. */
  tiles: { value: string; label: string }[]
  specialties: LabeledValue[]
  credentials: LabeledValue[]
  hospitals: LabeledValue[]
  zipPoints: ZipPoint[]
  specialtyTable: ChartTable
  credentialTable: ChartTable
  hospitalTable: ChartTable
  zipTable: ChartTable
  specialtySummary: string
  credentialSummary: string
  hospitalSummary: string
  zipSummary: string
  title: string
  description: string
}

const table = (columns: string[], items: readonly LabeledValue[]): ChartTable => ({
  columns,
  rows: items.map((i) => [i.label, i.value]),
})

/** Everything the organization page draws, from the one API record (the charts and their tables cannot disagree). */
export function organizationView(o: Organization): OrganizationView {
  const name = formatName(o.name) || o.npi
  const place = [formatName(o.city), o.state].filter(Boolean).join(', ')
  const specialties = o.specialties.map((x) => ({ label: x.label, value: x.count }))
  const credentials = o.credentials.map((x) => ({ label: x.label, value: x.count }))
  const hospitals = o.hospitals.map((x) => ({
    label: [formatName(x.name), x.state].filter(Boolean).join(', '),
    value: x.clinicianCount,
    href: `/facility/${encodeURIComponent(x.ccn)}`,
  }))
  const zipPoints: ZipPoint[] = o.zips.map((z) => ({
    id: z.zip5,
    latitude: z.latitude,
    longitude: z.longitude,
    count: z.count,
    label: `${z.zip5}: ${plural(z.count, 'clinician')}`,
  }))
  const top = [...specialties].sort((a, b) => b.value - a.value)[0]
  return {
    name,
    place,
    tiles: [
      { value: formatFull(o.clinicianCount), label: o.clinicianCount === 1 ? 'clinician bills Medicare through this organization' : 'clinicians bill Medicare through this organization' },
      { value: formatFull(o.specialtyCount), label: o.specialtyCount === 1 ? 'specialty' : 'specialties' },
      { value: formatFull(o.stateCount), label: o.stateCount === 1 ? 'state' : 'states' },
    ],
    specialties,
    credentials,
    hospitals,
    zipPoints,
    specialtyTable: table(['Specialty', 'Clinicians'], specialties),
    credentialTable: table(['Credential', 'Clinicians'], credentials),
    hospitalTable: table(['Hospital', 'Clinicians'], hospitals),
    zipTable: {
      columns: ['ZIP', 'Clinicians'],
      rows: o.zips.map((z) => [z.zip5, z.count]),
    },
    specialtySummary: top
      ? `${top.label} is the largest specialty, with ${plural(top.value, 'clinician')} of ${formatFull(o.clinicianCount)}.`
      : 'No specialties.',
    credentialSummary: credentials[0]
      ? `${credentials[0].label} is the most common credential, with ${plural(credentials[0].value, 'clinician')}.`
      : 'No credentials.',
    hospitalSummary: hospitals[0]
      ? `${hospitals[0].label} has the most affiliated clinicians, ${formatFull(hospitals[0].value)}.`
      : 'No affiliated hospitals.',
    zipSummary: `Clinicians practice in ${plural(o.zips.length, 'ZIP code')}.`,
    title: `${name}: clinicians who bill Medicare through it | NPI Data`,
    description: `${plural(o.clinicianCount, 'clinician')} bill Medicare through ${name}${place ? ` (${place})` : ''}, by specialty, credential and ZIP. ${ORGANIZATION_LIMIT_TEXT}`,
  }
}

export interface LeaderboardState {
  taxonomyCode: string
  group: string
  state: string
  page: number
}

export const EMPTY_LEADERBOARD: LeaderboardState = { taxonomyCode: '', group: '', state: '', page: 1 }

/** URL <-> state for the leaderboard; unknown or malformed values are dropped. */
export function parseLeaderboardParams(p: URLSearchParams): LeaderboardState {
  const code = (p.get('taxonomyCode') ?? '').toUpperCase()
  const state = (p.get('state') ?? '').toUpperCase()
  const page = Number(p.get('page'))
  const taxonomyCode = /^[0-9A-Z]{10}$/.test(code) ? code : ''
  return {
    taxonomyCode,
    // A code and a group together are not allowed by the API: the code wins.
    group: taxonomyCode ? '' : (p.get('group') ?? '').trim(),
    state: /^[A-Z]{2}$/.test(state) ? state : '',
    page: Number.isInteger(page) && page >= 1 ? page : 1,
  }
}

export function serializeLeaderboardParams(s: LeaderboardState): URLSearchParams {
  const q = new URLSearchParams()
  if (s.taxonomyCode) q.set('taxonomyCode', s.taxonomyCode)
  else if (s.group) q.set('group', s.group)
  if (s.state) q.set('state', s.state)
  if (s.page > 1) q.set('page', String(s.page))
  return q
}
