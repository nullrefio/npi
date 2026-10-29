import { STATE_MEDICAID_LISTS } from './stateMedicaid'
import { formatDollars, pricePath } from './priceMap'
import type { Provider } from './api'
import { supplyText, wageText } from './area'
import { initials, joinParts, yearsSince } from './display'
import { formatAddress, formatDate, formatName, formatPhone } from './format'
import { searchLink } from './home'

/**
 * Everything the detail page and the PDF both show, worked out once from the API record so the
 * two can never disagree. Only fields the API actually returned appear; nothing is invented.
 */
export interface Row {
  label: string
  value: string
}

export interface TaxonomyView {
  key: string
  slot: number
  code: string
  name: string
  isPrimary: boolean
  grouping: string
  classification: string
  specialization: string
  licenseState: string
  licenseNumber: string
  /** What the state board's own file says about this license; null for a state with no board file loaded (nothing is said then). */
  board: BoardView | null
}

/** A license checked against a state board's public file, in the board's own words. */
export interface BoardView {
  /** The import source that dates this section, for `SourceNote`. */
  kind: string
  /** What the data is called, for `SourceNote`. */
  label: string
  found: boolean
  /** "Texas Medical Board: Physician and Surgeon, Active, expires Jun 30, 2027", or "Not found in ..." when `found` is false. */
  summary: string
  /** True when the board's file says there is a public disciplinary action. The board's flag, never our judgment. */
  hasDiscipline: boolean
  /** The board's own text, verbatim. */
  disciplineText: string
  /** The board's own look-up page, for the license holder's full record. */
  boardUrl: string
}

const BOARDS: Record<string, { kind: string; label: string; url: string }> = {
  TX: { kind: 'StateBoardTx', label: 'Texas Medical Board', url: 'https://public.tmb.state.tx.us/' },
  CA: {
    kind: 'StateBoardCa',
    label: 'California Department of Consumer Affairs license data',
    url: 'https://search.dca.ca.gov/',
  },
  WA: {
    kind: 'StateBoardWa',
    label: 'Washington State Department of Health',
    url: 'https://wahelms.my.site.com/s/license-search',
  },
  DE: {
    kind: 'StateBoardDe',
    label: 'Delaware Division of Professional Regulation',
    url: 'https://delpros.delaware.gov/',
  },
}

export interface TimelineEvent {
  label: string
  date: string
  iso: string
  note: string
}

export interface Fact {
  label: string
  value: string
  unit?: string
}

export interface AddressView {
  lines: string[]
  phone: string
  /** True when the street address is withheld at the provider's documented request (W-D9). City, state and ZIP still show. */
  withheld: boolean
}

/** One secondary practice location NPPES lists (plan X1). */
export interface SecondaryLocationView {
  key: string
  lines: string[]
  phone: string
  /** True when the street lines are withheld at the provider's documented request, like the main address. */
  withheld: boolean
}

/** One electronic endpoint from the NPPES Endpoint Reference File, shown as published and never made a link. */
export interface EndpointView {
  key: string
  typeLabel: string
  value: string
  details: string[]
}

/** One group practice from CMS Doctors and Clinicians. */
export interface GroupView {
  key: string
  name: string
  members: string
  lines: string[]
  phone: string
  assignment: string
  /** Search for the group's other clinicians; empty when CMS gave no group ID. */
  to: string
}

/** One hospital or other facility the clinician is affiliated with. */
export interface FacilityView {
  key: string
  ccn: string
  /** The facility's name, or "Facility CCN 110001" when the lookup has no row for it. */
  name: string
  typeLabel: string
  place: string
  to: string
}

export interface ProviderView {
  npi: string
  isOrg: boolean
  /** Hero name: "Bryan R Ferroni" for a person, the legal business name for an organization. */
  name: string
  credential: string
  initials: string
  specialty: string
  specialtyCode: string
  isActive: boolean
  statusNote: string
  practice: AddressView
  mailing: AddressView
  identity: Row[]
  otherNames: Row[]
  secondaryLocations: SecondaryLocationView[]
  endpoints: EndpointView[]
  official: Row[]
  taxonomies: TaxonomyView[]
  licensedStates: string[]
  timeline: TimelineEvent[]
  facts: Fact[]
  /** CMS says there is a clinician record for this NPI. False means "no CMS data", never "no training". */
  trainingFound: boolean
  training: Row[]
  groups: GroupView[]
  facilities: FacilityView[]
  /** Short plain-language flags: "Offers telehealth", "Accepts Medicare assignment". Only what CMS states. */
  clinicianBadges: string[]
  /** HHS-OIG exclusion entries in effect (no reinstatement). Empty means "not on the list", which is all the list can say. */
  currentExclusions: ExclusionView[]
  /** SAM.gov exclusion entries that name this NPI and are current. Empty never means "not on SAM": the extract carries an NPI on about one row in nine. */
  currentSamExclusions: SamExclusionView[]
  /** Entries of the loaded state Medicaid lists that name this NPI and are current. Empty never means "not on a state list": only some states' lists are loaded. */
  currentStateMedicaidExclusions: StateMedicaidExclusionView[]
  medicare: MedicareView
  /** The "Licenses and billing" lines (executive release V6); empty while the release switch is off or when no fact exists. Counts and dates, never a score. */
  signals: string[]
  /** Medicare utilization and Part D (not the practice address, which is `practice`). */
  activity: ActivityView
  /** HRSA shortage designations in the practice ZIP's county. `found` false shows nothing at all: no data, and no designation, say nothing about the area. */
  shortage: ShortageView
  /** The county around the practice: population, supply in the provider's field and the metro wage. Describes the place; `found` false shows nothing. */
  area: AreaView
  /** CMS Open Payments totals, shown collapsed at the bottom. `found` false shows no section: not being in the files says nothing about payments. */
  payments: PaymentsView
  /** CMS MIPS scores, shown collapsed after the payments. `found` false shows no section: not being in the file says nothing about quality. */
  mips: MipsView
}

export interface MipsView {
  found: boolean
  /** The performance year ("2024"), or empty when the rows disagree. */
  year: string
  rows: Row[]
}

export interface AreaView {
  found: boolean
  countyFips: string
  countyName: string
  population: string
  /** "Primary care providers: 77 per 100,000 people (the state: 80)", or empty when the provider's field is in no supply group. */
  supply: string
  /** "BLS median wage for ...: not this provider's pay", or empty. */
  wage: string
  /** "VA medical facilities within 25 miles: 2", or empty when VA data is not loaded or the ZIP has no location. */
  va: string
  /** "Practices in a county with a medically underserved area designation", or empty when the county has none. */
  underservedHeadline: string
  /** One line per MUA/P designation: name and type, score, rural. */
  underserved: string[]
  /** "Health center sites within 10 miles: 2", or empty when sites are not loaded or the ZIP has no location. */
  healthCenters: string
  /** The shortage map, opened on this county. */
  mapPath: string
}

export interface PaymentsView {
  found: boolean
  /** "2024" when every category is the same program year, otherwise empty (each row then carries its own year). */
  year: string
  rows: Row[]
}

/** One discipline's shortage designations, ready to print. */
export interface ShortageItemView {
  key: string
  /** "Practices in a county with a primary care shortage designation". Never "in a shortage area": many designations cover part of a county. */
  headline: string
  details: string[]
}

export interface ShortageView {
  found: boolean
  items: ShortageItemView[]
}

/** One of the ten most frequent Medicare services, ready to print. */
export interface TopServiceView {
  key: string
  rank: number
  code: string
  description: string
  services: string
  patients: string
  /** Search for others with this code among their top services. */
  to: string
  /** The Medicare price page of the code. */
  priceTo: string
  /** What Medicare allows for it where the provider practices (plan W6), or null when the schedule has no rate there. */
  rate: { office: string; facility: string; locality: string; year: string } | null
}

/**
 * Medicare utilization and Part D, in plain language. `found` false means none of the three CMS files has the NPI. A count that is null inside
 * a section CMS did publish was suppressed (under 11) and prints as "fewer than 11".
 */
export interface ActivityView {
  found: boolean
  /** "2023" when every section is the same year, otherwise empty (each row then carries its own year). */
  year: string
  rows: Row[]
  topServices: TopServiceView[]
  topServicesYear: string
  sources: string[]
}

export const SUPPRESSED = 'fewer than 11'

/** The Medicare section in plain language. `found` false means none of the four CMS files has the NPI: "no data", never "not enrolled". */
export interface MedicareView {
  found: boolean
  /** Neutral lines for what the files state: enrollment, order and refer, current opt-out, past opt-outs. */
  lines: string[]
  /** Revocations as the file states them, kept apart from the other lines so the page can show them factually. */
  revocations: string[]
  /** Which sources contributed, to print one source note each. */
  sources: string[]
  /** PPEF: who the provider bills Medicare through, the Medicare specialties and the enrollment locations. */
  billing: MedicareBillingView
}

export interface MedicareBillingView {
  /** Organizations the provider reassigns Medicare billing to. Billing, not employment. */
  billsThrough: { npi: string; name: string; state: string; to: string }[]
  specialties: { code: string; label: string; primary: boolean; nucc: string }[]
  locations: string[]
  /** Source kinds behind the block above, one dated source note each. */
  sources: string[]
  /** The same facts as plain label/value rows, for the PDF. */
  rows: Row[]
}

export interface ExclusionView {
  /** "Mar 12, 2024" */
  since: string
  /** The authority as OIG writes it, e.g. "1128(b)(4)". */
  authority: string
  /** The plain text for the authority, e.g. "license revocation, suspension or surrender"; empty when unknown. */
  description: string
  /** How OIG lists the provider, e.g. "PHYSICIAN (MD), FAMILY PRACTICE". */
  listedAs: string
}

export interface SamExclusionView {
  /** "Mar 12, 2024"; empty when SAM gives no active date. */
  since: string
  /** The excluding agency as SAM writes it, e.g. "HHS"; empty when SAM leaves it empty. */
  agency: string
  /** SAM's classification, e.g. "Individual". */
  classification: string
  /** SAM's exclusion type, e.g. "Prohibition/Restriction"; empty when absent. */
  type: string
  /** SAM's exclusion program, e.g. "Reciprocal"; empty when absent. */
  program: string
  /** "Indefinite", or "until Jan 1, 2030". */
  until: string
}

export interface StateMedicaidExclusionView {
  stateCode: string
  /** The list as the state names it. */
  listName: string
  /** The state's own action or reason text; empty when the list gives none. */
  action: string
  /** "Mar 12, 2024"; empty when the list gives no date. */
  since: string
  /** "Permanent or open-ended", or "until Jan 1, 2030". */
  until: string
  /** The state's page for the list, when known, so the reader can verify. */
  url: string
}

export const FACILITY_TYPE_LABELS: Record<string, string> = {
  Hospital: 'Hospital',
  InpatientRehab: 'Inpatient rehabilitation',
  LongTermCare: 'Long-term care hospital',
  Hospice: 'Hospice',
  HomeHealth: 'Home health agency',
  Dialysis: 'Dialysis facility',
  SkilledNursing: 'Skilled nursing facility',
  FederallyQualifiedHealthCenter: 'Federally qualified health center',
  RuralHealthClinic: 'Rural health clinic',
  Other: 'Other facility',
}

/** What CMS's assignment code means to a reader. Unknown (not published) says nothing: it is not read as "does not accept". */
export function assignmentLabel(value: string | null | undefined): string {
  if (value === 'Yes') return 'Accepts Medicare assignment'
  if (value === 'Maybe') return 'Accepts Medicare assignment case by case'
  return ''
}

const OTHER_NAME_LABELS: Record<string, string> = {
  FormerName: 'Former name',
  ProfessionalName: 'Professional name',
  DoingBusinessAs: 'Doing business as',
  FormerLegalBusinessName: 'Former legal business name',
  Other: 'Other name',
}

/** Generational suffixes stay upper case ("III"), others are title cased ("Jr"). */
function suffix(value: string | null | undefined): string {
  const v = (value ?? '').trim()
  return /^[ivx]+$/i.test(v) ? v.toUpperCase() : formatName(v)
}

export function sexLabel(sex: string | null | undefined): string {
  if (!sex || sex === 'Unknown') return ''
  return sex === 'NotSpecified' ? 'Not specified' : sex
}

function row(label: string, value: string | null | undefined): Row | null {
  const v = (value ?? '').trim()
  return v ? { label, value: v } : null
}
const rows = (list: (Row | null)[]): Row[] => list.filter((r): r is Row => r !== null)

function address(
  parts: {
    line1?: string | null
    line2?: string | null
    city?: string | null
    state?: string | null
    postalCode?: string | null
  },
  country: string | null | undefined,
): string[] {
  const lines = formatAddress(parts)
  const c = (country ?? '').trim().toUpperCase()
  if (c && c !== 'US' && lines.length > 0) lines.push(c)
  return lines
}

export function providerView(p: Provider, now: Date = new Date()): ProviderView {
  const isOrg = p.entityType === 'Organization'
  const personName = joinParts(
    [
      formatName(p.firstName),
      formatName(p.middleName),
      formatName(p.lastName),
      suffix(p.nameSuffix),
    ],
    ' ',
  )
  const name = isOrg ? formatName(p.organizationName) : personName || formatName(p.displayName)

  const taxonomies: TaxonomyView[] = (p.taxonomies ?? []).map((t) => ({
    key: `${t.slot}-${t.taxonomyCode}`,
    slot: t.slot,
    code: t.taxonomyCode,
    name: t.displayName ?? t.classification ?? t.taxonomyCode,
    isPrimary: t.isPrimary,
    grouping: t.grouping ?? '',
    classification: t.classification ?? '',
    specialization: t.specialization ?? '',
    licenseState: t.licenseStateCode ?? '',
    licenseNumber: t.licenseNumber ?? '',
    board: boardView(p, t.licenseStateCode, t.licenseNumber),
  }))
  const licensedStates = [
    ...new Set(
      taxonomies.filter((t) => t.licenseNumber && t.licenseState).map((t) => t.licenseState),
    ),
  ].sort()
  const licenseCount = taxonomies.filter((t) => t.licenseNumber).length

  const otherPerson = joinParts([formatName(p.otherFirstName), formatName(p.otherLastName)], ' ')
  const otherType = p.otherNameType ? (OTHER_NAME_LABELS[p.otherNameType] ?? '') : ''
  const official = joinParts(
    [formatName(p.authorizedOfficialFirstName), formatName(p.authorizedOfficialLastName)],
    ' ',
  )

  const timeline: TimelineEvent[] = []
  const add = (label: string, iso: string | null | undefined, note: string) => {
    if (iso) timeline.push({ label, date: formatDate(iso), iso: iso.slice(0, 10), note })
  }
  add('NPI issued', p.enumerationDate, 'Enumerated in NPPES')
  add('Last certified', p.certificationDate, 'Provider certified the record as accurate')
  add('Deactivated', p.deactivationDate, 'NPI deactivated by CMS or the provider')
  add('Reactivated', p.reactivationDate, 'NPI reactivated')
  add('Record updated', p.lastUpdateDate, 'Most recent change in NPPES')
  timeline.sort((a, b) => a.iso.localeCompare(b.iso))

  const years = yearsSince(p.enumerationDate, now)
  const facts: Fact[] = []
  if (years !== null)
    facts.push({
      label: 'With an NPI for',
      value: String(years),
      unit: years === 1 ? 'year' : 'years',
    })
  if (p.lastUpdateDate)
    facts.push({ label: 'Record last updated', value: formatDate(p.lastUpdateDate) })
  facts.push({ label: 'Specialties on file', value: String(taxonomies.length) })
  facts.push({ label: 'Licenses on file', value: String(licenseCount) })

  const t = p.training
  const training: Row[] = t
    ? rows([
        row('Medical school', formatName(t.medicalSchool)),
        row('Graduated', t.graduationYear ? String(t.graduationYear) : ''),
        row(
          'Years since graduation',
          t.yearsSinceGraduation !== null && t.yearsSinceGraduation !== undefined
            ? String(t.yearsSinceGraduation)
            : '',
        ),
        row('Medicare specialty', formatName(t.cmsPrimarySpecialty)),
        row('Other Medicare specialties', formatName(t.cmsSecondarySpecialties)),
      ])
    : []

  const groups: GroupView[] = (p.groups ?? []).map((g, i) => ({
    key: `${g.groupPacId ?? 'g'}-${i}`,
    name: formatName(g.groupName) || (g.groupPacId ? `Group ${g.groupPacId}` : 'Group practice'),
    members: g.groupMemberCount ? `${g.groupMemberCount.toLocaleString('en-US')} clinicians` : '',
    lines: formatAddress({
      line1: g.addressLine1,
      line2: g.addressLine2,
      city: g.city,
      state: g.state,
      postalCode: g.postalCode,
    }),
    phone: formatPhone(g.phone),
    assignment: assignmentLabel(g.acceptsMedicareAssignment),
    to: g.groupPacId ? searchLink({ groupPacId: g.groupPacId }) : '',
  }))

  const facilities: FacilityView[] = (p.facilities ?? []).map((f) => ({
    key: `${f.facilityCcn}-${f.facilityType}`,
    ccn: f.facilityCcn,
    name: formatName(f.facilityName) || `Facility CCN ${f.facilityCcn}`,
    typeLabel: FACILITY_TYPE_LABELS[f.facilityType] ?? '',
    place: joinParts([formatName(f.city), f.state]),
    to: `/facility/${encodeURIComponent(f.facilityCcn)}`,
  }))

  const clinicianBadges = [
    p.offersTelehealth ? 'Offers telehealth' : '',
    assignmentLabel(p.acceptsMedicareAssignment),
  ].filter(Boolean)

  const currentExclusions: ExclusionView[] = (p.exclusions ?? [])
    .filter((x) => x.isCurrent)
    .map((x) => {
      const colon = x.exclusionTypeText.indexOf(':')
      return {
        since: formatDate(x.exclusionDate),
        authority: colon > 0 ? x.exclusionTypeText.slice(0, colon) : x.exclusionTypeCode,
        description: colon > 0 ? x.exclusionTypeText.slice(colon + 1).trim() : '',
        listedAs: [x.listedGeneral, x.listedSpecialty].filter(Boolean).join(', '),
      }
    })

  const currentSamExclusions: SamExclusionView[] = (p.samExclusions ?? [])
    .filter((x) => x.isCurrent)
    .map((x) => ({
      since: x.activeDate ? formatDate(x.activeDate) : '',
      agency: x.excludingAgency ?? '',
      classification: x.classification,
      type: x.exclusionType ?? '',
      program: x.exclusionProgram ?? '',
      until: x.isIndefinite || !x.terminationDate ? 'Indefinite' : `until ${formatDate(x.terminationDate)}`,
    }))

  const currentStateMedicaidExclusions: StateMedicaidExclusionView[] = (p.stateMedicaidExclusions ?? [])
    .filter((x) => x.isCurrent)
    .map((x) => ({
      stateCode: x.stateCode,
      listName: x.listName,
      action: x.actionText ?? '',
      since: x.effectiveDate ? formatDate(x.effectiveDate) : '',
      until: x.endDate ? `until ${formatDate(x.endDate)}` : 'Permanent or open-ended',
      url: STATE_MEDICAID_LISTS[x.stateCode]?.url ?? '',
    }))

  const medicare = medicareView(p)
  const signals = signalLines(p.signals)
  const activity = activityView(p)
  const shortage = shortageView(p)
  const payments = paymentsView(p)

  const statusNote = p.isActive
    ? ''
    : p.deactivationDate
      ? `Deactivated ${formatDate(p.deactivationDate)}`
      : 'Deactivated'

  return {
    npi: p.npi,
    isOrg,
    name,
    credential: isOrg ? '' : (p.credential ?? '').trim(),
    initials: initials(isOrg ? p.organizationName : p.displayName),
    specialty: p.primaryTaxonomy ?? '',
    specialtyCode: p.primaryTaxonomyCode ?? '',
    isActive: p.isActive,
    statusNote,
    practice: {
      lines: address(
        {
          line1: p.practiceAddressLine1,
          line2: p.practiceAddressLine2,
          city: p.practiceCity,
          state: p.practiceState,
          postalCode: p.practicePostalCode,
        },
        p.practiceCountryCode,
      ),
      phone: formatPhone(p.practicePhone),
      withheld: p.addressSuppressed === true && !p.practiceAddressLine1,
    },
    mailing: {
      lines: address(
        {
          line1: p.mailingAddressLine1,
          line2: p.mailingAddressLine2,
          city: p.mailingCity,
          state: p.mailingState,
          postalCode: p.mailingPostalCode,
        },
        null,
      ),
      phone: formatPhone(p.mailingPhone),
      withheld: p.addressSuppressed === true && !p.mailingAddressLine1 && Boolean(p.mailingCity),
    },
    identity: rows([
      row('Entity type', isOrg ? 'Organization' : 'Individual'),
      row(isOrg ? 'Legal business name' : 'Legal name', name),
      isOrg ? null : row('First name', formatName(p.firstName)),
      isOrg ? null : row('Middle name', formatName(p.middleName)),
      isOrg ? null : row('Last name', formatName(p.lastName)),
      isOrg ? null : row('Name suffix', suffix(p.nameSuffix)),
      isOrg ? null : row('Credential', p.credential),
      isOrg ? null : row('Sex', sexLabel(p.sex)),
      row('NPI', p.npi),
      row('Primary specialty', p.primaryTaxonomy),
      row('Primary taxonomy code', p.primaryTaxonomyCode),
      row('Practice country', (p.practiceCountryCode ?? '').toUpperCase()),
    ]),
    otherNames: rows([
      row(otherType || 'Other name', otherPerson),
      ...(p.otherOrganizationNames ?? []).map((n) =>
        row(OTHER_NAME_LABELS[n.nameType] ?? 'Other name', n.name),
      ),
    ]),
    secondaryLocations: (p.secondaryLocations ?? []).map((l, i) => ({
      key: `${i}`,
      lines: address(
        {
          line1: l.addressLine1,
          line2: l.addressLine2,
          city: l.city,
          state: l.state,
          postalCode: l.postalCode,
        },
        l.countryCode,
      ),
      phone: formatPhone(l.phone) + (l.phoneExtension ? ` ext. ${l.phoneExtension}` : ''),
      withheld: p.addressSuppressed === true && !l.addressLine1,
    })),
    endpoints: (p.endpoints ?? []).map((e, i) => ({
      key: `${i}`,
      typeLabel: e.endpointTypeDescription || e.endpointType,
      value: e.endpoint,
      details: [
        e.description,
        e.useDescription,
        e.isAffiliated ? `Affiliated with ${e.affiliationName ?? 'another organization'}` : null,
      ].filter((x): x is string => !!x && x.trim() !== ''),
    })),
    official: rows([
      row('Name', official),
      row('Title or position', formatName(p.authorizedOfficialTitle)),
      row('Phone', formatPhone(p.authorizedOfficialPhone)),
    ]),
    taxonomies,
    licensedStates,
    timeline,
    facts,
    trainingFound: !!t,
    training,
    groups,
    facilities,
    clinicianBadges,
    currentExclusions,
    currentSamExclusions,
    currentStateMedicaidExclusions,
    medicare,
    signals,
    activity,
    shortage,
    area: areaView(p),
    payments,
    mips: mipsView(p),
  }
}

function joinList(items: string[]): string {
  return items.length <= 1
    ? (items[0] ?? '')
    : `${items.slice(0, -1).join(', ')} and ${items[items.length - 1]}`
}

const NO_BILLING: MedicareBillingView = { billsThrough: [], specialties: [], locations: [], sources: [], rows: [] }

function medicareBillingView(m: NonNullable<Provider['medicare']>): MedicareBillingView {
  const billsThrough = (m.billsThrough ?? []).map((b) => ({
    npi: b.organizationNpi,
    name: b.organizationName || `NPI ${b.organizationNpi}`,
    state: b.enrollmentState ?? '',
    to: `/organization/${b.organizationNpi}`,
  }))
  const specialties = (m.medicareSpecialties ?? []).map((s) => ({
    code: s.providerTypeCode,
    label: s.providerTypeDescription || s.providerTypeCode,
    primary: s.isPrimary,
    nucc: s.nuccNames.join('; '),
  }))
  const locations = (m.enrollmentLocations ?? [])
    .map((l) => {
      const place = [l.city, l.state].filter(Boolean).join(', ')
      return [place, l.zip5].filter(Boolean).join(' ')
    })
    .filter(Boolean)
  const sources: string[] = []
  if (billsThrough.length > 0) sources.push('CmsPpefReassignment')
  if (specialties.some((s) => !s.primary)) sources.push('CmsPpefSecondarySpecialty')
  if (locations.length > 0) sources.push('CmsPpefPracticeLocation')
  const rows: Row[] = []
  if (billsThrough.length > 0)
    rows.push({
      label: 'Bills Medicare through',
      value: billsThrough.map((b) => `${b.name} (NPI ${b.npi}${b.state ? `, ${b.state}` : ''})`).join('; '),
    })
  if (specialties.length > 0)
    rows.push({
      label: 'Medicare specialties',
      value: specialties.map((s) => `${s.label}${s.primary ? ' (primary)' : ''}`).join('; '),
    })
  if (locations.length > 0) rows.push({ label: 'Enrollment locations', value: locations.join('; ') })
  return { billsThrough, specialties, locations, sources, rows }
}

/**
 * The facts under "Licenses and billing". The API sends them only while the recruiter signal switch is on. Billing is where Medicare payments go, not
 * who employs the clinician; a missing fact is left out, never shown as zero.
 */
export function signalLines(s: Provider['signals']): string[] {
  if (!s) return []
  const lines: string[] = []
  if (s.licenseStateCount > 0) lines.push(`Licensed in ${s.licenseStateCount} ${s.licenseStateCount === 1 ? 'state' : 'states'}`)
  if (s.latestOutOfStateLicenseState && s.latestOutOfStateLicenseIssueDate)
    lines.push(`Most recent license outside the practice state: ${s.latestOutOfStateLicenseState}, issued ${formatDate(s.latestOutOfStateLicenseIssueDate)}`)
  if (s.billingOrganizationCount > 0)
    lines.push(`Bills Medicare through ${s.billingOrganizationCount} ${s.billingOrganizationCount === 1 ? 'organization' : 'organizations'} (where payments go, not who employs)`)
  return lines
}

function medicareView(p: Provider): MedicareView {
  const m = p.medicare
  if (!m) return { found: false, lines: [], revocations: [], sources: [], billing: NO_BILLING }
  const lines: string[] = []
  const sources: string[] = []
  if (m.enrolled) {
    sources.push('CmsPublicEnrollment')
    lines.push(
      m.enrollmentStates.length > 0
        ? `Enrolled in Medicare in ${joinList(m.enrollmentStates)}`
        : 'Enrolled in Medicare',
    )
  }
  if (m.orderReferring) {
    sources.push('CmsOrderReferring')
    if (m.canOrderAndRefer) {
      const o = m.orderReferring
      const cats = [
        o.partB ? 'Part B' : '',
        o.dme ? 'equipment (DME)' : '',
        o.homeHealth ? 'home health' : '',
        o.powerMobility ? 'power mobility devices' : '',
        o.hospice ? 'hospice' : '',
      ].filter(Boolean)
      lines.push(`Can order and refer Medicare services: ${joinList(cats)}`)
    }
  }
  if (m.optOuts.length > 0) {
    sources.push('CmsOptOut')
    for (const o of m.optOuts) {
      if (o.isCurrent) {
        lines.push(
          o.endDate
            ? `Opted out of Medicare until ${formatDate(o.endDate)}: sees patients privately`
            : 'Opted out of Medicare: sees patients privately',
        )
      } else if (o.endDate) {
        lines.push(`A Medicare opt-out period ended ${formatDate(o.endDate)}`)
      }
    }
  }
  if (m.opioidTreatmentProgramSince) {
    sources.push('CmsOtpProviders')
    lines.push(`Medicare-enrolled Opioid Treatment Program since ${formatDate(m.opioidTreatmentProgramSince)}`)
  }
  if (m.enrollmentPending) {
    for (const c of m.enrollmentPendingCategories) {
      sources.push(c === 'NonPhysician' ? 'CmsPendingNonPhysician' : 'CmsPendingPhysician')
    }
    lines.push('Listed by CMS as having an initial Medicare enrollment application pending')
  }
  if (m.revalidationDueDate) {
    sources.push('CmsRevalidationDue')
    lines.push(`Medicare revalidation due ${formatDate(m.revalidationDueDate)}`)
  }
  const revocations = m.revocations.map((r) => {
    const parts = [
      r.revocationDate ? `Medicare revocation effective ${formatDate(r.revocationDate)}` : 'Listed as revoked from Medicare',
      r.reasonDescription ? `reason: ${r.reasonDescription}` : r.reasonCode ? `reason code ${r.reasonCode}` : '',
      r.reenrollmentBarEndDate ? `re-enrollment barred until ${formatDate(r.reenrollmentBarEndDate)}` : '',
    ].filter(Boolean)
    return `${parts.join('; ')}.`
  })
  if (revocations.length > 0) sources.push('CmsRevoked')
  return { found: true, lines, revocations, sources, billing: medicareBillingView(m) }
}

function count(value: number | null | undefined): string {
  return value === null || value === undefined ? SUPPRESSED : value.toLocaleString('en-US')
}

const HPSA_LABELS: Record<string, string> = {
  PrimaryCare: 'primary care',
  MentalHealth: 'mental health',
  Dental: 'dental health',
}

const HPSA_TYPE_LABELS: Record<string, string> = {
  Geographic: 'geographic designation',
  Population: 'population group designation',
  Facility: 'facility designation',
}

function boardView(
  p: Provider,
  state: string | null | undefined,
  number: string | null | undefined,
): BoardView | null {
  if (!state || !number) return null
  const entry = (p.stateLicenses ?? []).find(
    (l) => l.licenseStateCode === state.toUpperCase() && l.licenseNumber === number,
  )
  const board = BOARDS[state.toUpperCase()]
  if (!entry || !board) return null
  if (!entry.found) {
    return {
      kind: board.kind,
      label: board.label,
      found: false,
      summary: `Not found in ${state.toUpperCase()} board data. NPPES numbers are self-reported and boards format numbers differently, so this does not mean the license is invalid.`,
      hasDiscipline: false,
      disciplineText: '',
      boardUrl: board.url,
    }
  }
  const parts = [entry.licenseType, entry.status]
  if (entry.expirationDate) parts.push(`expires ${formatDate(entry.expirationDate)}`)
  return {
    kind: board.kind,
    label: board.label,
    found: true,
    summary: `${entry.board ?? board.label}: ${parts.filter(Boolean).join(', ')}`,
    hasDiscipline: entry.hasPublicDiscipline === true,
    disciplineText: entry.disciplineSummary ?? '',
    boardUrl: board.url,
  }
}

const PAYMENT_LABELS: Record<string, string> = {
  General: 'General payments',
  Research: 'Research payments',
  Ownership: 'Ownership and investment interests',
}

function dollars(value: number): string {
  return `${value < 0 ? '-' : ''}$${Math.abs(value).toLocaleString('en-US')}`
}

const MIPS_SOURCE_LABELS: Record<string, string> = {
  individual: 'Individual score',
  group: 'Group score',
  apm: 'APM entity score',
  subgroup: 'Subgroup score',
  'virtual group': 'Virtual group score',
}

function score(label: string, value: number | null | undefined): string {
  return value === null || value === undefined ? '' : `${label} ${value}`
}

function mipsView(p: Provider): MipsView {
  const items = p.mipsScores ?? []
  if (items.length === 0) return { found: false, year: '', rows: [] }
  const years = new Set(items.map((i) => i.performanceYear))
  const rows = items.map((i) => {
    const parts = [
      score('quality', i.qualityScore),
      score('promoting interoperability', i.promotingInteroperabilityScore),
      score('improvement activities', i.improvementActivitiesScore),
      score('cost', i.costScore),
    ].filter(Boolean)
    const final =
      i.finalScore === null || i.finalScore === undefined ? 'no final score' : `final score ${i.finalScore}`
    const org = i.orgPacId ? ` (PAC ID ${i.orgPacId})` : ''
    return {
      label: `${MIPS_SOURCE_LABELS[i.reportingSource] ?? i.reportingSource}${org}`,
      value: parts.length > 0 ? `${final}; ${parts.join(', ')}` : final,
    }
  })
  return { found: true, year: years.size === 1 ? String(items[0].performanceYear) : '', rows }
}

function paymentsView(p: Provider): PaymentsView {
  const items = p.industryPayments ?? []
  if (items.length === 0) return { found: false, year: '', rows: [] }
  const single = new Set(items.map((i) => i.programYear)).size === 1
  const rows = items.map((i) => {
    const noun = i.paymentCount === 1 ? 'payment' : 'payments'
    const largest = i.topNatureOfPayment ? `; largest: ${i.topNatureOfPayment}` : ''
    const year = single ? '' : ` (${i.programYear})`
    return {
      label: `${PAYMENT_LABELS[i.category] ?? i.category}${year}`,
      value: `${dollars(i.totalDollars)} in ${i.paymentCount.toLocaleString('en-US')} ${noun}${largest}`,
    }
  })
  return { found: true, year: single ? String(items[0].programYear) : '', rows }
}

function areaView(p: Provider): AreaView {
  const a = p.areaContext
  if (!a) return { found: false, countyFips: '', countyName: '', population: '', supply: '', wage: '', va: '', underservedHeadline: '', underserved: [], healthCenters: '', mapPath: '' }
  const rate = supplyText(a.supplyPer100k, a.stateSupplyPer100k)
  const year = a.populationYear ? `, ${a.populationYear} estimate` : ''
  return {
    found: true,
    countyFips: a.countyFips,
    countyName: a.countyName ?? `County ${a.countyFips}`,
    population:
      a.population === null || a.population === undefined
        ? ''
        : `${a.population.toLocaleString('en-US')} people${year}`,
    supply: rate && a.supplyGroup ? `${a.supplyGroup} providers: ${rate}` : '',
    wage: wageText(a.wage) ?? '',
    va:
      a.vaFacilitiesWithin25Miles === null || a.vaFacilitiesWithin25Miles === undefined
        ? ''
        : `VA medical facilities within 25 miles: ${a.vaFacilitiesWithin25Miles.toLocaleString('en-US')}`,
    underservedHeadline: a.underservedAreas?.length
      ? 'Practices in a county with a medically underserved area designation'
      : '',
    underserved: (a.underservedAreas ?? []).map((u) => {
      const parts = [MUA_TYPE_LABELS[u.designationType] ?? u.designationType]
      if (u.score != null) parts.push(`index of medical underservice ${u.score}`)
      if (u.isRural) parts.push('rural')
      return `${u.name} (${parts.join(', ')})`
    }),
    healthCenters:
      a.healthCenterSitesWithin10Miles === null || a.healthCenterSitesWithin10Miles === undefined
        ? ''
        : `Health center sites within 10 miles: ${a.healthCenterSitesWithin10Miles.toLocaleString('en-US')}`,
    mapPath: `/shortage-areas/${a.countyFips}`,
  }
}

const MUA_TYPE_LABELS: Record<string, string> = {
  Mua: 'medically underserved area',
  Mup: 'medically underserved population',
  ExceptionalMup: 'exceptional medically underserved population',
  GovernorsMup: 'governor’s designated population',
}

function shortageView(p: Provider): ShortageView {
  const areas = p.shortageAreas ?? []
  if (areas.length === 0) return { found: false, items: [] }
  const items: ShortageItemView[] = []
  for (const area of areas) {
    const label = HPSA_LABELS[area.discipline] ?? area.discipline
    let item = items.find((i) => i.key === area.discipline)
    if (!item) {
      item = {
        key: area.discipline,
        headline: `Practices in a county with a ${label} shortage designation`,
        details: [],
      }
      items.push(item)
    }
    const parts = [HPSA_TYPE_LABELS[area.designationType] ?? area.designationType]
    if (area.score != null) parts.push(`HRSA score ${area.score}`)
    if (area.status === 'ProposedForWithdrawal') parts.push('proposed for withdrawal')
    item.details.push(`${area.name} (${parts.join(', ')})`)
  }
  return { found: true, items }
}

function activityView(p: Provider): ActivityView {
  const a = p.practiceActivity
  if (!a) return { found: false, year: '', rows: [], topServices: [], topServicesYear: '', sources: [] }
  const years = [a.medicare?.dataYear, a.topServicesDataYear, a.partD?.dataYear].filter(
    (y): y is number => typeof y === 'number',
  )
  const single = new Set(years).size === 1
  const tag = (y: number) => (single ? '' : ` (${y})`)
  const rows: Row[] = []
  const sources: string[] = []
  if (a.medicare) {
    const m = a.medicare
    sources.push('CmsUtilizationByProvider')
    rows.push(
      { label: `Medicare patients${tag(m.dataYear)}`, value: count(m.beneficiaries) },
      { label: `Medicare services${tag(m.dataYear)}`, value: count(m.services) },
      {
        label: `Medicare payments${tag(m.dataYear)}`,
        value: m.paymentDollars === null || m.paymentDollars === undefined ? SUPPRESSED : `$${m.paymentDollars.toLocaleString('en-US')}`,
      },
    )
  }
  if (a.partD) {
    sources.push('CmsPartDByProvider')
    rows.push(
      { label: `Part D prescription claims${tag(a.partD.dataYear)}`, value: count(a.partD.claims) },
      { label: `Part D patients${tag(a.partD.dataYear)}`, value: count(a.partD.beneficiaries) },
    )
  }
  const topServices = a.topServices.map((s) => ({
    key: `${s.rank}-${s.hcpcsCode}`,
    rank: s.rank,
    code: s.hcpcsCode,
    description: s.description,
    services: count(s.services),
    // Not additive across places of service: absent here means "not shown", not "suppressed" - but CMS suppression looks the same, so say neither.
    patients: s.beneficiaries === null || s.beneficiaries === undefined ? '' : count(s.beneficiaries),
    to: `/search?performsHcpcsFilter=${encodeURIComponent(s.hcpcsCode)}`,
    priceTo: pricePath(s.hcpcsCode),
    rate: s.medicareRate
      ? {
          office: formatDollars(s.medicareRate.nonFacilityAmount),
          facility: formatDollars(s.medicareRate.facilityAmount),
          locality: s.medicareRate.localityName ?? '',
          year: String(s.medicareRate.year ?? ''),
        }
      : null,
  }))
  if (topServices.length > 0) sources.push('CmsUtilizationByService')
  if (topServices.some((s) => s.rate)) sources.push('CmsPhysicianFeeSchedule')
  return {
    found: true,
    year: single ? String(years[0]) : '',
    rows,
    topServices,
    topServicesYear: a.topServicesDataYear ? String(a.topServicesDataYear) : '',
    sources,
  }
}
