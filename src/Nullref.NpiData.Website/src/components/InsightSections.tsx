import { BarList } from './charts/BarList'
import { ChartFrame } from './charts/ChartFrame'
import { ColumnChart } from './charts/ColumnChart'
import { LineChart } from './charts/LineChart'
import { StackedColumns } from './charts/StackedColumns'
import { CountyRateMap } from './CountyRateMap'
import {
  areaBars,
  barSummary,
  barTable,
  CLINICIANS_SOURCE,
  graduationView,
  organizationBars,
  NPPES_SOURCE,
  PPEF_SOURCE,
  registrationView,
  specialtyBars,
  weeklyView,
} from '../lib/insights'
import type { InsightMonth } from '../lib/api'
import { formatName } from '../lib/format'
import {
  useCountyInsights,
  useFacilityClinicianSpecialties,
  useLocationInsights,
  useRegistryInsights,
  useSpecialtyInsights,
  useWeeklyChanges,
} from '../lib/queries'
import { ORGANIZATION_LIMIT_TEXT } from '../lib/organization'
import { useNarrow } from '../lib/useNarrow'

const REGISTRATION_NOTE =
  'Counts every NPI by the month it was issued, including numbers deactivated since. The current month is left out because it is not over.'

/** New NPI registrations per month: one line for individuals, two with organizations. */
export function RegistrationsChart({ months, both, title, scope }: { months: readonly InsightMonth[] | null | undefined; both: boolean; title?: string; scope: string }) {
  const view = registrationView(months, both)
  if (view.labels.length === 0) return null
  return (
    <ChartFrame
      title={title ?? 'New registrations per month'}
      subtitle={`New NPI registrations ${scope}, by month. ${REGISTRATION_NOTE}`}
      sourceKind={NPPES_SOURCE.kind}
      sourceLabel={NPPES_SOURCE.label}
      table={view.table}
      summary={view.summary}
    >
      <LineChart labels={view.labels} series={view.series} unit="registrations" maxLabels={7} />
    </ChartFrame>
  )
}

function Charts({ children }: { children: React.ReactNode }) {
  return (
    <section className="chart-section" aria-label="Charts">
      {children}
    </section>
  )
}

/** The charts of a specialty page, nationwide or for one state. A missing piece of data leaves its chart out; the page never shows made-up numbers. */
export function SpecialtyInsightsSections({ slug, name, state, stateName }: { slug: string; name: string; state?: string; stateName?: string }) {
  const query = useSpecialtyInsights(slug, state)
  const narrow = useNarrow()
  const data = query.data
  if (query.isPending) return <p className="muted" role="status">Loading charts…</p>
  if (query.error || !data) return null
  const grad = graduationView(data.graduationBands)
  const orgs = organizationBars(data.billingOrganizations)
  const areas = areaBars(slug, state, data.topAreas)
  const where = stateName ?? 'the United States'
  return (
    <Charts>
      <h2>{name} in charts</h2>
      <CountyRateMap
        title={`${name} clinicians per 100,000 people`}
        subtitle={`Active individual clinicians with ${name} as primary specialty, per 100,000 residents of each county${data.populationYear ? ` (${data.populationYear} population)` : ''}.`}
        counties={data.counties ?? []}
        state={state}
        what={`${name} clinicians`}
        sourceKind={NPPES_SOURCE.kind}
        sourceLabel={NPPES_SOURCE.label}
      />
      {grad.items.length > 0 ? (
        <ChartFrame
          title="Years since graduation"
          subtitle={`Clinicians who bill Medicare, by years since graduation. ${grad.known.toLocaleString('en-US')} of ${grad.total.toLocaleString('en-US')} list a graduation year.`}
          sourceKind={CLINICIANS_SOURCE.kind}
          sourceLabel={CLINICIANS_SOURCE.label}
          table={grad.table}
          summary={grad.summary}
        >
          {/* At phone width the band names do not fit under the columns, so the same bands, in the same order, are drawn as a bar list. */}
          {narrow ? <BarList items={grad.items} unit="clinicians" /> : <ColumnChart items={grad.items} unit="clinicians" />}
        </ChartFrame>
      ) : null}
      <RegistrationsChart months={data.registrations} both={false} scope={`of ${name} clinicians in ${where}`} title={`New ${name} registrations per month`} />
      {orgs.length > 0 ? (
        <ChartFrame
          title="Where they bill Medicare"
          subtitle={`The organizations ${name} clinicians in ${where} bill Medicare through. ${ORGANIZATION_LIMIT_TEXT}`}
          sourceKind={PPEF_SOURCE.kind}
          sourceLabel={PPEF_SOURCE.label}
          table={barTable('Organization', orgs)}
          summary={barSummary('organizations', orgs)}
        >
          <BarList items={orgs} unit="clinicians" />
        </ChartFrame>
      ) : null}
      {areas.length > 0 ? (
        <ChartFrame
          title={state ? 'Counties with the most' : 'States with the most'}
          subtitle={`${state ? 'Counties' : 'States'} with the most ${name} clinicians.`}
          sourceKind={NPPES_SOURCE.kind}
          sourceLabel={NPPES_SOURCE.label}
          table={barTable(state ? 'County' : 'State', areas)}
          summary={barSummary(state ? 'counties' : 'states', areas)}
        >
          <BarList items={areas} unit="clinicians" />
        </ChartFrame>
      ) : null}
    </Charts>
  )
}

/** The charts of a state or city location page. */
export function LocationInsightsSections({ state, city, stateName, placeName }: { state: string; city?: string; stateName: string; placeName: string }) {
  const query = useLocationInsights(state, city)
  const data = query.data
  if (query.isPending) return <p className="muted" role="status">Loading charts…</p>
  if (query.error || !data) return null
  const specialties = specialtyBars(data.topSpecialties)
  const counties = data.counties ?? []
  return (
    <Charts>
      <h2>{placeName} in charts</h2>
      {specialties.length > 0 ? (
        <ChartFrame
          title="Largest specialties"
          subtitle={`The ${specialties.length} specialties with the most active individual providers in ${placeName}.`}
          sourceKind={NPPES_SOURCE.kind}
          sourceLabel={NPPES_SOURCE.label}
          table={barTable('Specialty', specialties)}
          summary={barSummary('specialties', specialties)}
        >
          <BarList items={specialties} unit="providers" />
        </ChartFrame>
      ) : null}
      <RegistrationsChart months={data.registrations} both scope={`in ${stateName}`} title={`New registrations per month in ${stateName}`} />
      {!city && counties.length > 0 ? (
        <CountyRateMap
          title={`Clinicians per 100,000 people in ${stateName}`}
          subtitle={`All active individual clinicians per 100,000 residents of each county${data.populationYear ? ` (${data.populationYear} population)` : ''}.`}
          counties={counties}
          state={state}
          what="clinicians"
          sourceKind={NPPES_SOURCE.kind}
          sourceLabel={NPPES_SOURCE.label}
        />
      ) : null}
    </Charts>
  )
}

/** The band under the home page hero: registrations since the registry began, the national county map and the largest specialties. */
export function RegistryAtAGlance() {
  const query = useRegistryInsights()
  const data = query.data
  if (query.isPending || query.error || !data) return null
  const specialties = specialtyBars(data.topSpecialties)
  if (specialties.length === 0 && (data.registrations ?? []).length === 0 && (data.counties ?? []).length === 0) return null
  return (
    <section className="chart-section registry-glance" aria-labelledby="registry-glance">
      <h2 id="registry-glance">The registry at a glance</h2>
      <RegistrationsChart months={data.registrations} both scope="nationwide, last 10 years" title="New registrations per month" />
      <CountyRateMap
        title="Clinicians per 100,000 people"
        subtitle="All active individual clinicians per 100,000 residents of each county. Select a county to open it on the shortage map."
        counties={data.counties ?? []}
        what="clinicians"
        sourceKind={NPPES_SOURCE.kind}
        sourceLabel={NPPES_SOURCE.label}
      />
      {specialties.length > 0 ? (
        <ChartFrame
          title="Largest specialties"
          subtitle="The ten specialties with the most active individual providers."
          sourceKind={NPPES_SOURCE.kind}
          sourceLabel={NPPES_SOURCE.label}
          table={barTable('Specialty', specialties)}
          summary={barSummary('specialties', specialties)}
        >
          <BarList items={specialties} unit="providers" />
        </ChartFrame>
      ) : null}
    </section>
  )
}

/** A county's ten largest specialties, in the shortage map's county panel. Hidden when the county has none. */
export function CountyTopSpecialties({ fips }: { fips: string }) {
  const query = useCountyInsights(fips)
  const items = specialtyBars(query.data?.topSpecialties)
  if (query.isPending || query.error || items.length === 0) return null
  return (
    <ChartFrame
      title="Largest specialties"
      subtitle="Active individual clinicians in this county by primary specialty."
      sourceKind={NPPES_SOURCE.kind}
      sourceLabel={NPPES_SOURCE.label}
      table={barTable('Specialty', items)}
      summary={barSummary('specialties', items)}
    >
      <BarList items={items} unit="clinicians" />
    </ChartFrame>
  )
}

/** The primary specialties of the clinicians affiliated with a hospital (the CMS Doctors and Clinicians list). */
export function FacilityClinicianChart({ ccn }: { ccn: string }) {
  const query = useFacilityClinicianSpecialties(ccn)
  const data = query.data
  if (query.isPending || query.error || !data || (data.items ?? []).length === 0) return null
  const items = (data.items ?? []).map((x) => ({ label: formatName(x.name), value: x.count }))
  if (data.otherCount > 0) items.push({ label: 'Other', value: data.otherCount })
  return (
    <ChartFrame
      title="Affiliated clinicians by specialty"
      subtitle={`${data.total.toLocaleString('en-US')} clinicians list this hospital as an affiliation, by primary specialty. An affiliation is not employment.`}
      sourceKind={CLINICIANS_SOURCE.kind}
      sourceLabel={CLINICIANS_SOURCE.label}
      table={barTable('Specialty', items)}
      summary={barSummary('specialties', items)}
    >
      <BarList items={items} unit="clinicians" />
    </ChartFrame>
  )
}

/** Detected changes per week in three groups; before the weekly feed has produced a change it says so. */
export function WeeklyChangesChart() {
  const query = useWeeklyChanges()
  if (query.isPending || query.error || !query.data) return null
  const view = weeklyView(query.data)
  return (
    <ChartFrame
      title="Changes per week"
      subtitle="Detected changes to provider records for the last 26 complete weeks, by kind: the registry record, Medicare enrollment status, and exclusions and licenses."
      sourceKind={NPPES_SOURCE.kind}
      sourceLabel="NPI Data change detection over CMS NPPES, OIG, Medicare and state license files"
      table={view.table}
      summary={view.summary}
      empty={!query.data.hasRows}
      emptyText="The weekly feed hasn't started yet, so there are no changes to chart. They appear here after the first weekly update."
    >
      <StackedColumns series={view.series} columns={view.columns} unit="changes" maxLabels={7} />
    </ChartFrame>
  )
}
