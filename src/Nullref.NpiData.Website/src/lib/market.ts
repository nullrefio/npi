import type { MarketAreaRequest, MarketBrief } from './api'
import type { LabeledValue } from './chartScale'
import { formatFull } from './chartScale'
import type { ChartTable } from '../components/charts/ChartFrame'
import { formatName } from './format'
import { landingSearchLink, specialtyPath } from './landing'

/** The sentence that says what a market brief is and is not, on the page and in the PDF. */
export const MARKET_LIMIT_TEXT =
  "Area figures describe areas, never a clinician. Clinicians are counted by their primary specialty and the county of their NPPES practice ZIP code. Billing is not employment: the organizations listed are where clinicians bill Medicare, not who employs them."

export const MARKET_NO_FORECAST_TEXT =
  'Age bands are counts of clinicians by years since graduation, not a forecast that anyone will retire. New NPI registrations are new registrations, not proof of a new graduate.'

export type MarketLevel = 'National' | 'State' | 'Metro' | 'County'

/**
 * The URL of a market page: `/market`, `/market/:slug`, `/market/:slug/:state`, `/market/:slug/metro/:cbsa`, `/market/:slug/county/:fips`. One helper builds
 * and the page parses, so a pasted URL opens the same brief. A later "compare" view would carry its second area in a `vs` query parameter, which
 * these paths leave free.
 */
export function marketPath(slug?: string, area: MarketAreaRequest = {}): string {
  if (!slug) return '/market'
  if (area.state) return `/market/${slug}/${area.state.toLowerCase()}`
  if (area.cbsa) return `/market/${slug}/metro/${area.cbsa}`
  if (area.county) return `/market/${slug}/county/${area.county}`
  return `/market/${slug}`
}

export interface MarketRouteParams {
  slug?: string
  state?: string
  cbsa?: string
  fips?: string
}

export interface MarketRoute {
  slug: string
  area: MarketAreaRequest
  /** False when a segment is malformed: the page then answers "not found" without asking the API. */
  valid: boolean
}

/** Reads the route params; a state is upper-cased, a metro or county code must be five digits, a slug lowercase words. */
export function parseMarketRoute(p: MarketRouteParams): MarketRoute {
  const slug = (p.slug ?? '').toLowerCase()
  const area: MarketAreaRequest = {}
  let valid = slug === '' || /^[a-z0-9-]{1,80}$/.test(slug)
  if (p.state !== undefined) {
    if (/^[a-z]{2}$/i.test(p.state)) area.state = p.state.toUpperCase()
    else valid = false
  }
  if (p.cbsa !== undefined) {
    if (/^\d{5}$/.test(p.cbsa)) area.cbsa = p.cbsa
    else valid = false
  }
  if (p.fips !== undefined) {
    if (/^\d{5}$/.test(p.fips)) area.county = p.fips
    else valid = false
  }
  return { slug, area, valid }
}

const pct = (share: number, digits = 0) => `${(share * 100).toFixed(digits)}%`
const pctPoints = (value: number) => `${value.toFixed(1)}%`
const money = (value: number) => `$${Math.round(value).toLocaleString('en-US')}`
const rate = (value: number) => value.toLocaleString('en-US', { minimumFractionDigits: 1, maximumFractionDigits: 1 })

export interface Row {
  label: string
  value: string
}

export interface MarketTile {
  value: string
  label: string
  delta?: string
  source?: string
}

export interface MarketView {
  level: MarketLevel
  specialtyName: string
  /** "Georgia", "the Atlanta-Sandy Springs-Roswell, GA metro area", "Fulton County, Georgia", "the United States". */
  areaPhrase: string
  title: string
  description: string
  heading: string
  tiles: MarketTile[]
  hasSupply: boolean
  supplyBars: LabeledValue[]
  supplyTable: ChartTable
  supplySummary: string
  ageItems: LabeledValue[]
  ageTable: ChartTable
  ageSummary: string
  ageNote: string
  pipelineRows: Row[]
  demandRows: Row[]
  demandNote: string
  payBars: LabeledValue[]
  payTable: ChartTable
  paySummary: string
  payNote: string
  medicareRows: Row[]
  medicareNote: string
  orgBars: LabeledValue[]
  orgTable: ChartTable
  orgSummary: string
  /** Where "Find these clinicians" goes; null for a metro area, which the search cannot filter. */
  searchHref: string | null
  /** The county's shortage-area page, for a county brief. */
  countyHref: string | null
  /** The pages one level up. */
  upLinks: { label: string; href: string }[]
}

const DISCIPLINES: Record<string, string> = { PrimaryCare: 'primary care', MentalHealth: 'mental health', Dental: 'dental' }

/** Short on purpose: six labels must fit under six columns at phone width. The chart title says "Years since graduation". */
const AGE_LABELS = ['0-9', '10-19', '20-29', '30-39', '40+']

function areaPhrase(level: MarketLevel, name: string): string {
  if (level === 'National') return 'the United States'
  if (level === 'Metro') return `the ${name} metro area`
  return name
}

/** Everything the market page and the PDF draw, from the one API record: the charts, their tables and the PDF cannot disagree. */
export function marketView(b: MarketBrief): MarketView {
  const level = b.area.level as MarketLevel
  const specialtyName = formatName(b.specialty.name)
  const phrase = areaPhrase(level, b.area.name)
  const supply = b.supply ?? null
  const age = b.age ?? null
  const pipeline = b.pipeline ?? null

  const tiles: MarketTile[] = []
  if (supply) {
    tiles.push({
      value: supply.per100k != null ? rate(supply.per100k) : '—',
      label: 'clinicians per 100,000 residents',
      delta: supply.per100k != null && supply.nationalPer100k != null ? `United States: ${rate(supply.nationalPer100k)}` : undefined,
      source: supply.population == null ? 'No Census population for this area' : undefined,
    })
    tiles.push({ value: formatFull(supply.providerCount), label: supply.providerCount === 1 ? 'clinician' : 'clinicians' })
  }
  if (age) {
    tiles.push({
      value: age.retirementExposure != null ? pct(age.retirementExposure) : '—',
      label: 'graduated 30 or more years ago',
      delta: `${formatFull(age.knownGraduationYearCount)} of ${formatFull(age.providerCount)} have a known year`,
    })
  }
  if (pipeline) {
    tiles.push({ value: formatFull(pipeline.newNpiLast12Months), label: 'new NPI registrations in the last 12 months', delta: `${formatFull(pipeline.newNpiLast90Days)} in the last 90 days` })
  }

  const supplyBars: LabeledValue[] = []
  if (supply?.per100k != null) {
    supplyBars.push({ label: level === 'National' ? 'United States' : b.area.name, value: supply.per100k })
    if (supply.statePer100k != null && level !== 'State') {
      supplyBars.push({ label: b.area.state ? `${b.area.state} (state)` : 'State', value: supply.statePer100k })
    }
    if (supply.nationalPer100k != null && level !== 'National') supplyBars.push({ label: 'United States', value: supply.nationalPer100k })
  }

  const ageItems: LabeledValue[] = []
  if (age) {
    const counts = [age.years0To9, age.years10To19, age.years20To29, age.years30To39, age.years40Plus]
    counts.forEach((value, i) => ageItems.push({ label: AGE_LABELS[i], value }))
    if (age.unknown > 0) ageItems.push({ label: 'Unknown', value: age.unknown })
  }
  const largest = ageItems.reduce<LabeledValue | null>((a, c) => (a == null || c.value > a.value ? c : a), null)

  const demandRows: Row[] = []
  const demand = b.demand ?? null
  if (demand) {
    if (demand.population != null) demandRows.push({ label: 'Population', value: formatFull(demand.population) })
    if (demand.percent65Plus != null) demandRows.push({ label: 'Age 65 and over', value: pctPoints(demand.percent65Plus) })
    if (demand.percentUninsured != null) demandRows.push({ label: 'Without health insurance', value: pctPoints(demand.percentUninsured) })
    if (demand.medianHouseholdIncome != null) {
      demandRows.push({ label: demand.medianHouseholdIncomeIsAverage ? 'Median household income (average of counties)' : 'Median household income', value: money(demand.medianHouseholdIncome) })
    }
    if (demand.hpsaCounties != null) {
      demandRows.push({ label: `Counties with a ${DISCIPLINES[demand.designationDiscipline ?? ''] ?? ''} shortage area`.replace('  ', ' '), value: formatFull(demand.hpsaCounties) })
    }
    demandRows.push({ label: 'Counties with a medically underserved area', value: formatFull(demand.muaCounties) })
    demandRows.push({ label: 'Health center sites', value: formatFull(demand.healthCenterSites) })
  }

  const pay = b.pay ?? null
  const payBars: LabeledValue[] = []
  if (pay) {
    const points: [string, number | null | undefined][] = [
      ['10th percentile', pay.annualP10],
      ['25th percentile', pay.annualP25],
      ['Median', pay.annualMedian],
      ['75th percentile', pay.annualP75],
      ['90th percentile', pay.annualP90],
    ]
    points.forEach(([label, value]) => {
      if (value != null) payBars.push({ label, value })
    })
  }

  const medicare = b.medicare ?? null
  const medicareRows: Row[] = []
  if (medicare) {
    medicareRows.push({ label: 'Clinicians with Medicare activity', value: formatFull(medicare.providerCount) })
    if (medicare.services != null) medicareRows.push({ label: 'Services', value: formatFull(medicare.services) })
    if (medicare.beneficiaries != null) medicareRows.push({ label: 'Beneficiaries (summed across clinicians)', value: formatFull(medicare.beneficiaries) })
  }

  const orgs = b.billing?.organizations ?? []
  const orgBars: LabeledValue[] = orgs.map((o) => ({ label: formatName(o.name), value: o.clinicianCount, href: `/organization/${o.npi}` }))

  const slug = b.specialty.slug
  const searchHref =
    level === 'Metro'
      ? null
      : landingSearchLink({ taxonomyCode: b.specialty.taxonomyCode, state: level === 'State' ? b.area.code ?? undefined : level === 'County' ? b.area.state ?? undefined : undefined, countyFips: level === 'County' ? b.area.code : undefined })
  const upLinks: { label: string; href: string }[] = []
  if (level !== 'National') upLinks.push({ label: `${specialtyName} in the United States`, href: marketPath(slug) })
  if (level === 'County' && b.area.state) upLinks.push({ label: `${specialtyName} in ${b.area.state}`, href: marketPath(slug, { state: b.area.state }) })
  upLinks.push({ label: `${specialtyName} landing page`, href: specialtyPath(slug, level === 'State' ? b.area.code ?? undefined : undefined) })

  const count = supply ? `${formatFull(supply.providerCount)} ${supply.providerCount === 1 ? 'clinician' : 'clinicians'}` : 'No computed counts yet'
  const description = supply
    ? `${specialtyName}: ${count} in ${phrase}${supply.per100k != null ? `, ${rate(supply.per100k)} per 100,000 residents` : ''}, with the age of the workforce, new registrations, local demand, pay and the organizations clinicians bill Medicare through.`
    : `${specialtyName} in ${phrase}: market brief from public CMS, Census, HRSA and BLS data.`

  return {
    level,
    specialtyName,
    areaPhrase: phrase,
    title: `${specialtyName} clinicians in ${phrase}: supply, age and pay | NPI Data`,
    description,
    heading: `${specialtyName} in ${phrase}`,
    tiles,
    hasSupply: supply != null,
    supplyBars,
    supplyTable: { columns: ['Area', 'Clinicians per 100,000 residents'], rows: supplyBars.map((i) => [i.label, rate(i.value)]) },
    supplySummary: supplyBars.length
      ? `Clinicians per 100,000 residents. ${supplyBars.map((i) => `${i.label}: ${rate(i.value)}`).join('; ')}.`
      : 'No rate to show: there is no Census population for this area.',
    ageItems,
    ageTable: { columns: ['Years since graduation', 'Clinicians'], rows: ageItems.map((i) => [i.label, i.value]) },
    ageSummary: largest ? `Clinicians by years since graduation. ${largest.label} is the largest group with ${formatFull(largest.value)} of ${formatFull(age?.providerCount ?? 0)}.` : 'No graduation years to show.',
    ageNote: age ? `Graduation year covers Medicare billers only: ${formatFull(age.knownGraduationYearCount)} of ${formatFull(age.providerCount)} clinicians have one. ${MARKET_NO_FORECAST_TEXT}` : '',
    pipelineRows: pipeline
      ? [
          { label: 'New NPI registrations, last 12 months', value: formatFull(pipeline.newNpiLast12Months) },
          { label: 'New NPI registrations, last 90 days', value: formatFull(pipeline.newNpiLast90Days) },
          ...(pipeline.newShare != null ? [{ label: 'Registered in the last 12 months, as a share of current clinicians', value: pct(pipeline.newShare, 1) }] : []),
        ]
      : [],
    demandRows,
    demandNote: demand ? 'Area figures describe the area, not any clinician. Percentages and income of a metro area or state average its counties, weighted by population.' : '',
    payBars,
    payTable: { columns: ['Annual pay', 'Dollars'], rows: payBars.map((i) => [i.label, money(i.value)]) },
    paySummary: payBars.length ? `Annual pay, ${pay?.occupationTitle ?? 'this occupation'}, ${pay?.areaName ?? 'this area'}: median ${money(pay?.annualMedian ?? 0)}.` : 'No pay figures to show.',
    payNote: pay ? `${pay.occupationTitle ?? pay.socCode} (${pay.socCode}), ${pay.areaName ?? 'metro area'}, ${pay.year}. BLS publishes pay for metro areas only and withholds small cells.` : '',
    medicareRows,
    medicareNote: medicare ? `${medicare.dataYear} data. CMS withholds small counts; a beneficiary seen by two clinicians counts twice.` : '',
    orgBars,
    orgTable: { columns: ['Organization', 'Clinicians'], rows: orgBars.map((i) => [i.label, i.value]) },
    orgSummary: orgBars.length ? `${orgBars[0].label} has the most clinicians who bill Medicare through it, ${formatFull(orgBars[0].value)}.` : 'No organizations to show.',
    searchHref,
    countyHref: level === 'County' && b.area.code ? `/shortage-areas/${b.area.code}` : null,
    upLinks,
  }
}
