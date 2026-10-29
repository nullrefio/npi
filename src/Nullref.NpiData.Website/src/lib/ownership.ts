import type { MapPoint, OwnerDetail, OwnershipSummary } from './api'
import { formatFull } from './chartScale'
import type { LabeledValue } from './chartScale'
import type { ChartTable } from '../components/charts/ChartFrame'
import { ownershipPercent, roleLabel } from './facilityEnrollment'
import { formatDate, formatName } from './format'
import { FACILITY_TYPE_LABELS } from './providerView'
import type { ZipPoint } from './zipPoints'

/** The one sentence that says what the ownership pages count, on the pages and in the documentation. */
export const OWNERSHIP_LIMIT_TEXT =
  "Counts what CMS publishes about the owners of Medicare-enrolled facilities. It says nothing about the quality of care, and a flag CMS leaves empty is “not published”, not “no”. Only organization owners are listed."

export const OWNERSHIP_SOURCES = [
  { kind: 'CmsFacilityEnrollment', label: 'CMS facility enrollment file' },
  { kind: 'CmsFacilityOwners', label: 'CMS facility All Owners file' },
] as const

export const OWNERS_PAGE_SIZE = 25

export type OwnershipFlag = 'PrivateEquity' | 'HoldingCompany' | 'Reit' | 'ForProfit' | 'NonProfit'

/** The five flags, in the order CMS's file and the page list them. */
export const FLAGS: readonly { value: OwnershipFlag; label: string; short: string }[] = [
  { value: 'PrivateEquity', label: 'Private equity company', short: 'Private equity' },
  { value: 'HoldingCompany', label: 'Holding company', short: 'Holding company' },
  { value: 'Reit', label: 'Real estate investment trust', short: 'REIT' },
  { value: 'ForProfit', label: 'For profit', short: 'For profit' },
  { value: 'NonProfit', label: 'Non-profit', short: 'Non-profit' },
]

export const flagLabel = (flag: string): string => FLAGS.find((f) => f.value === flag)?.label ?? ''

export const typeLabel = (type: string): string => FACILITY_TYPE_LABELS[type] ?? 'Facility'

export interface ExplorerState {
  flag: string
  facilityType: string
  state: string
  page: number
}

export const EMPTY_EXPLORER: ExplorerState = { flag: '', facilityType: '', state: '', page: 1 }

const FACILITY_TYPES = Object.keys(FACILITY_TYPE_LABELS)

/** URL <-> state for the explorer; unknown or malformed values are dropped. */
export function parseExplorerParams(p: URLSearchParams): ExplorerState {
  const flag = p.get('flag') ?? ''
  const type = p.get('facilityType') ?? ''
  const state = (p.get('state') ?? '').toUpperCase()
  const page = Number(p.get('page'))
  return {
    flag: FLAGS.some((f) => f.value === flag) ? flag : '',
    facilityType: FACILITY_TYPES.includes(type) ? type : '',
    state: /^[A-Z]{2}$/.test(state) ? state : '',
    page: Number.isInteger(page) && page >= 1 ? page : 1,
  }
}

export function serializeExplorerParams(s: ExplorerState): URLSearchParams {
  const q = new URLSearchParams()
  if (s.flag) q.set('flag', s.flag)
  if (s.facilityType) q.set('facilityType', s.facilityType)
  if (s.state) q.set('state', s.state)
  if (s.page > 1) q.set('page', String(s.page))
  return q
}

export interface FlagChartView {
  flag: OwnershipFlag
  label: string
  /** One 100% bar per facility type: yes, no, not published. */
  rows: { type: string; label: string; total: number; segments: LabeledValue[] }[]
  table: ChartTable
  summary: string
}

/** The small multiples: for each flag, how CMS answered for each facility type. "Not published" is its own segment, never folded into "no". */
export function summaryView(s: OwnershipSummary): FlagChartView[] {
  return FLAGS.map((f) => {
    const rows = s.flags
      .filter((x) => x.flag === f.value)
      .map((x) => ({
        type: x.facilityType,
        label: typeLabel(x.facilityType),
        total: x.yes + x.no + x.notPublished,
        segments: [
          { label: 'Yes', value: x.yes },
          { label: 'No', value: x.no },
          { label: 'Not published', value: x.notPublished },
        ],
      }))
      .sort((a, b) => b.total - a.total || a.label.localeCompare(b.label))
    const yes = rows.reduce((n, r) => n + r.segments[0].value, 0)
    const total = rows.reduce((n, r) => n + r.total, 0)
    return {
      flag: f.value,
      label: f.label,
      rows,
      table: {
        columns: ['Facility type', 'Yes', 'No', 'Not published'],
        rows: rows.map((r) => [r.label, r.segments[0].value, r.segments[1].value, r.segments[2].value]),
      },
      summary: `For ${f.label.toLowerCase()}, CMS publishes yes for ${formatFull(yes)} of ${formatFull(total)} enrolled facilities.`,
    }
  })
}

/** Facilities at the same position become one circle sized by how many there are. */
export function ownershipZipPoints(points: readonly MapPoint[]): ZipPoint[] {
  const byPlace = new Map<string, { latitude: number; longitude: number; names: string[] }>()
  for (const p of points) {
    const key = `${p.latitude.toFixed(4)},${p.longitude.toFixed(4)}`
    const entry = byPlace.get(key) ?? { latitude: p.latitude, longitude: p.longitude, names: [] }
    entry.names.push(p.name)
    byPlace.set(key, entry)
  }
  return [...byPlace.entries()].map(([id, e]) => ({
    id,
    latitude: e.latitude,
    longitude: e.longitude,
    count: e.names.length,
    label:
      e.names.length === 1
        ? formatName(e.names[0])
        : `${formatFull(e.names.length)} facilities, including ${formatName(e.names[0])}`,
  }))
}

export interface OwnerFacilityRowView {
  key: string
  ccn: string
  name: string
  place: string
  typeLabel: string
  role: string
  isFinancialInterest: boolean
  percent: string
  since: string
}

export interface OwnerView {
  name: string
  title: string
  description: string
  /** "CMS lists X as … of 3 facilities", the one sentence under the heading. */
  statement: string
  tiles: { value: string; label: string }[]
  flags: string[]
  states: LabeledValue[]
  stateTable: ChartTable
  stateSummary: string
  mapPoints: ZipPoint[]
  groups: { type: string; label: string; rows: OwnerFacilityRowView[] }[]
  /** True when there are more facilities than the page lists. */
  truncated: boolean
}

const plural = (n: number, one: string, many = `${one}s`) => `${formatFull(n)} ${n === 1 ? one : many}`

/** Everything the owner page draws, from the one API record. Roles that are not an ownership interest are labeled as roles. */
export function ownerView(o: OwnerDetail): OwnerView {
  const name = formatName(o.name) || `Owner ${o.ownerPacId}`
  const interests = o.facilities.filter((f) => f.isFinancialInterest)
  const roles = new Set(o.facilities.map((f) => roleLabel(f.role).toLowerCase()))
  const only = roles.size === 1 ? [...roles][0] : ''
  const how =
    interests.length === o.facilities.length
      ? 'as an owner or partner'
      : interests.length === 0
        ? only
          ? `as ${only}`
          : 'in a role that is not an ownership interest'
        : 'in the roles shown below'
  const flags: string[] = []
  const flagValues: [boolean | null | undefined, string][] = [
    [o.isPrivateEquity, 'Private equity company'],
    [o.isHoldingCompany, 'Holding company'],
    [o.isReit, 'Real estate investment trust'],
    [o.isForProfit, 'For profit'],
    [o.isNonProfit, 'Non-profit'],
  ]
  for (const [v, label] of flagValues) if (v) flags.push(label)
  const states = o.states.map((s) => ({ label: s.label, value: s.count }))
  const groups = new Map<string, OwnerFacilityRowView[]>()
  for (const f of o.facilities) {
    const row: OwnerFacilityRowView = {
      key: `${f.enrollmentId}-${f.roleCode}`,
      // the facility page route takes a six character CCN; CMS has shorter and longer ones, which get no link
      ccn: f.ccn && /^[0-9A-Za-z]{6}$/.test(f.ccn) ? f.ccn : '',
      name: formatName(f.name),
      place: f.state ?? '',
      typeLabel: typeLabel(f.facilityType),
      role: roleLabel(f.role),
      isFinancialInterest: f.isFinancialInterest,
      percent: ownershipPercent(f.ownershipPercent),
      since: f.associationDate ? formatDate(f.associationDate) : '',
    }
    groups.set(f.facilityType, [...(groups.get(f.facilityType) ?? []), row])
  }
  return {
    name,
    title: `${name}: facilities CMS lists it on | NPI Data`,
    description: `CMS lists ${name} on ${plural(o.facilityCount, 'Medicare-enrolled facility', 'Medicare-enrolled facilities')}, with its role on each. ${OWNERSHIP_LIMIT_TEXT}`,
    statement: `CMS lists ${name} ${how} of ${plural(o.facilityCount, 'facility', 'facilities')}.`,
    tiles: [
      { value: formatFull(o.facilityCount), label: o.facilityCount === 1 ? 'facility' : 'facilities' },
      { value: formatFull(o.states.length), label: o.states.length === 1 ? 'state' : 'states' },
      { value: formatFull(o.types.length), label: o.types.length === 1 ? 'facility type' : 'facility types' },
    ],
    flags,
    states,
    stateTable: { columns: ['State', 'Facilities'], rows: states.map((s) => [s.label, s.value]) },
    stateSummary: states[0]
      ? `${states[0].label} has the most facilities, ${formatFull(states[0].value)}.`
      : 'No states are listed.',
    mapPoints: ownershipZipPoints(o.points.map((x) => ({ id: x.ccn, name: x.name, latitude: x.latitude, longitude: x.longitude }))),
    groups: o.types.map((t) => ({ type: t.facilityType, label: typeLabel(t.facilityType), rows: groups.get(t.facilityType) ?? [] })),
    truncated: o.facilitiesTruncated,
  }
}
