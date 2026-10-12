import type { Facility } from './api'
import { formatDate, formatName } from './format'

type Enrollment = NonNullable<Facility['enrollment']>
type Owner = Enrollment['owners'][number]

/** Role codes of the financial interests CMS lists: 5% or greater direct and indirect ownership, mortgage, security, partnership, and the nursing home variants. */
const INTEREST_CODES = new Set(['34', '35', '36', '37', '38', '39', '85', '86'])

export interface OwnerRowView {
  key: string
  /** The name CMS publishes, or a plain statement that it publishes none. */
  name: string
  hasName: boolean
  isOrganization: boolean
  /** The role in CMS's own words, in readable case. */
  role: string
  title: string
  /** "60%" or '' when CMS states none. A role without a percentage is never shown as 0%. */
  percent: string
  since: string
  /** What CMS marked about an organization owner: only the flags it answered "yes" to, never a guess for the ones it left empty. */
  flags: string[]
  pac: string
  /** On how many other enrollments CMS lists this owner. */
  otherCount: number
}

export interface EnrollmentView {
  found: boolean
  organizationName: string
  doingBusinessAs: string
  structure: string
  npi: string
  hasProfile: boolean
  pacId: string
  state: string
  /** Ownership, partnership, mortgage and security interests, largest percentage first. */
  interests: OwnerRowView[]
  /** Officers, directors, managers and others with control. */
  control: OwnerRowView[]
}

const EMPTY: EnrollmentView = {
  found: false,
  organizationName: '',
  doingBusinessAs: '',
  structure: '',
  npi: '',
  hasProfile: false,
  pacId: '',
  state: '',
  interests: [],
  control: [],
}

/** CMS writes roles in capitals ("5% OR GREATER DIRECT OWNERSHIP INTEREST"); show them as a sentence. */
export function roleLabel(value: string): string {
  const lower = value.toLowerCase()
  return (lower.charAt(0).toUpperCase() + lower.slice(1)).replace(/\b(w-2|adp|snf|llc)\b/gi, (m) => m.toUpperCase())
}

export function ownershipPercent(value: number | null | undefined): string {
  if (value === null || value === undefined) return ''
  return `${Number.isInteger(value) ? value : value.toFixed(2).replace(/0+$/, '').replace(/\.$/, '')}%`
}

export function ownerFlags(o: Pick<Owner, 'isHoldingCompany' | 'isPrivateEquity' | 'isReit' | 'isForProfit' | 'isNonProfit'>): string[] {
  const flags: string[] = []
  if (o.isPrivateEquity) flags.push('Private equity company')
  if (o.isHoldingCompany) flags.push('Holding company')
  if (o.isReit) flags.push('Real estate investment trust')
  if (o.isForProfit) flags.push('For profit')
  if (o.isNonProfit) flags.push('Non-profit')
  return flags
}

function row(o: Owner, index: number): OwnerRowView {
  const name = o.ownerName ? formatName(o.ownerName) : ''
  return {
    key: `${o.ownerPacId}-${o.roleCode}-${index}`,
    name: name || 'Name not published by CMS',
    hasName: name !== '',
    isOrganization: o.ownerType === 'Organization',
    role: roleLabel(o.role),
    title: o.ownerTitle ? formatName(o.ownerTitle) : '',
    percent: ownershipPercent(o.ownershipPercent),
    since: formatDate(o.associationDate),
    flags: ownerFlags(o),
    pac: o.ownerPacId,
    otherCount: o.otherEnrollmentCount,
  }
}

/** The "Enrollment and ownership" section of a facility page. Empty (not found) when CMS's enrollment files list no enrollment for the CCN. */
export function enrollmentView(f: Pick<Facility, 'enrollment'> | null | undefined): EnrollmentView {
  const e = f?.enrollment
  if (!e) return EMPTY
  const rows = e.owners.map(row)
  const isInterest = (o: Owner) => INTEREST_CODES.has(o.roleCode)
  return {
    found: true,
    organizationName: formatName(e.organizationName),
    doingBusinessAs: e.doingBusinessAs ? formatName(e.doingBusinessAs) : '',
    structure: e.organizationStructure ? roleLabel(e.organizationStructure) : '',
    npi: e.npi,
    hasProfile: e.hasProviderProfile,
    pacId: e.pacId,
    state: e.enrollmentState ?? '',
    interests: rows.filter((_, i) => isInterest(e.owners[i])),
    control: rows.filter((_, i) => !isInterest(e.owners[i])),
  }
}
