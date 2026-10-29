import { lazy, Suspense, useEffect, useRef } from 'react'
import { Link } from 'react-router-dom'
import { ExternalLink } from './ExternalLink'
import { SkeletonRows } from './Skeleton'
import { SourceNote } from './SourceNote'
import { searchLink } from '../lib/home'
import { formatMoney, formatPercent, supplyText, wageText } from '../lib/area'
import { useAreaCounty, useCountyDetail } from '../lib/queries'
import { LAYERS } from '../lib/shortageMap'
import { marketPath } from '../lib/market'
import type { CountyDesignation } from '../lib/api'

const CountyTopSpecialties = lazy(() => import('./InsightSections').then((m) => ({ default: m.CountyTopSpecialties })))

/** HRSA's own shortage area finder. The address is unverified. */
export const HRSA_FINDER_URL = 'https://data.hrsa.gov/tools/shortage-area'

interface Props {
  fips: string
  /** The name and state from the boundary file, used until (or unless) the API gives the county its own name. */
  fallbackLabel: string
  onClose: () => void
  /** Move focus to the panel heading when the county changes (a county chosen from the table or the address, not by a map click). */
  focusOnOpen: boolean
  /** The opportunity map's reading of this county, shown above the designations. */
  market?: CountyMarket
}

export interface CountyMarket {
  metricLabel: string
  /** The formatted value, or null when the metric is not shown for this county. */
  valueText: string | null
  /** The specialty or field the metric is drawn for. */
  subject: string
  clinicians: number
  /** A specialty slug: its market brief for this county is linked. A field has no brief. */
  slug?: string
}

function designationLine(d: CountyDesignation): string {
  const parts = [d.designationType ?? '', d.status ?? '']
  if (d.score !== null && d.score !== undefined)
    parts.push(d.layer === 'MedicallyUnderserved' ? `index ${d.score}` : `score ${d.score}`)
  if (d.isRural === true) parts.push('rural')
  return parts.filter(Boolean).join(', ')
}

/** One county: its designations, how many providers the registry has there and a link into the provider search. */
export function CountyPanel({ fips, fallbackLabel, onClose, focusOnOpen, market }: Props) {
  const detail = useCountyDetail(fips)
  // The place data is an extra: when it is missing the designations and providers still show.
  const area = useAreaCounty(fips).data
  const heading = useRef<HTMLHeadingElement>(null)
  useEffect(() => {
    if (focusOnOpen) heading.current?.focus()
  }, [fips, focusOnOpen])
  // Escape closes the panel from anywhere on the page.
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose()
    }
    document.addEventListener('keydown', onKey)
    return () => document.removeEventListener('keydown', onKey)
  }, [onClose])

  const data = detail.data
  const title = data?.countyName
    ? `${data.countyName}${fallbackLabel.includes(', ') ? `, ${fallbackLabel.split(', ').pop()}` : ''}`
    : fallbackLabel
  const designations = data?.designations ?? []

  return (
    <aside className="panel shortage-panel" aria-labelledby="county-title">
      <div className="shortage-panel-head">
        <h2 id="county-title" tabIndex={-1} ref={heading}>
          {title}
        </h2>
        <button type="button" className="btn btn-quiet btn-small" onClick={onClose}>
          Close<span className="sr-only"> county details</span>
        </button>
      </div>

      {market && (
        <section aria-label="Opportunity metric">
          <h3>{market.metricLabel}</h3>
          <p>
            <strong>{market.valueText ?? 'Not shown'}</strong>{' '}
            <span className="muted">
              {market.subject}: {market.clinicians.toLocaleString('en-US')} clinician
              {market.clinicians === 1 ? '' : 's'} in the county
              {market.valueText === null ? '. Too few people or clinicians to say anything.' : '.'}
            </span>
          </p>
          {market.slug && (
            <p>
              <Link to={marketPath(market.slug, { county: fips })}>Open the market brief</Link>
            </p>
          )}
        </section>
      )}

      {detail.isPending && <SkeletonRows rows={3} />}
      {detail.error && (
        <p role="alert">
          {detail.error.message || 'Could not load this county.'}{' '}
          <button type="button" className="link-button" onClick={() => void detail.refetch()}>
            Try again
          </button>
        </p>
      )}

      {data && (
        <>
          {designations.length === 0 ? (
            <p>
              No HRSA shortage or medically underserved designation covering this county is on file.
              Designations for a single facility are not counted.
            </p>
          ) : (
            LAYERS.map((layer) => {
              const list = designations.filter((d) => d.layer === layer.value)
              if (list.length === 0) return null
              return (
                <section key={layer.value} aria-label={layer.label}>
                  <h3>{layer.label}</h3>
                  <ul className="plain-list">
                    {list.map((d) => (
                      <li key={`${d.layer}-${d.designationId}`}>
                        <strong>{d.name}</strong>
                        <br />
                        <span className="muted">
                          {d.designationId}: {designationLine(d)}
                        </span>
                      </li>
                    ))}
                  </ul>
                </section>
              )
            })
          )}

          {area && (area.demographics || area.supply.length > 0 || area.wages.length > 0) && (
            <section aria-label="About the county">
              <h3>The county</h3>
              <ul className="plain-list">
                {area.demographics?.population != null && (
                  <li>
                    Population: {area.demographics.population.toLocaleString('en-US')}{' '}
                    <span className="muted">({area.demographics.surveyYear} estimate)</span>
                  </li>
                )}
                {area.demographics?.medianHouseholdIncome != null && (
                  <li>
                    Median household income: {formatMoney(area.demographics.medianHouseholdIncome)}
                  </li>
                )}
                {area.demographics?.percentUninsured != null && (
                  <li>Without health insurance: {formatPercent(area.demographics.percentUninsured)}</li>
                )}
                {area.demographics?.percent65Plus != null && (
                  <li>Aged 65 or older: {formatPercent(area.demographics.percent65Plus)}</li>
                )}
                {area.cbsa && (
                  <li>
                    {area.cbsa.metroType === 'Metro' ? 'Metro' : 'Micro'} area: {area.cbsa.cbsaTitle}
                  </li>
                )}
              </ul>
              {area.supply.some((s) => s.per100k != null) && (
                <>
                  <p className="muted">Providers per 100,000 people, by field</p>
                  <ul className="plain-list">
                    {area.supply.map((s) => {
                      const text = supplyText(s.per100k, s.statePer100k)
                      return text ? (
                        <li key={s.taxonomyGroup}>
                          {s.taxonomyGroup}: {text}{' '}
                          <span className="muted">({s.providerCount.toLocaleString('en-US')})</span>
                        </li>
                      ) : null
                    })}
                  </ul>
                  <p className="muted fine">
                    Counted from practice addresses in the NPI registry; not a shortage designation.
                  </p>
                </>
              )}
              {area.wages.some((w) => w.annualMedian != null) && (
                <ul className="plain-list">
                  {area.wages.map((w) => {
                    const text = wageText(w, 'any provider')
                    return text ? <li key={w.socCode}>{text}</li> : null
                  })}
                </ul>
              )}
              <SourceNote kind="CensusAcs" label="Census Bureau American Community Survey" />
              {area.wages.length > 0 && (
                <SourceNote kind="BlsOews" label="BLS Occupational Employment and Wage Statistics" />
              )}
            </section>
          )}

          <h3>Providers here</h3>
          <p>
            {(data.activeProviderCount ?? 0).toLocaleString()} active provider
            {data.activeProviderCount === 1 ? '' : 's'} in the registry have a practice ZIP code
            that mostly lies in this county. This is approximate: a ZIP code can cross a county
            line.
          </p>
          {(data.topSpecialties?.length ?? 0) > 0 && (
            <>
              <p className="muted">Most common primary specialties</p>
              <ul className="plain-list">
                {data.topSpecialties?.map((s) => (
                  <li key={s.taxonomyCode}>
                    <Link
                      to={searchLink({
                        countyFipsFilter: [fips],
                        taxonomyFilter: [s.taxonomyCode ?? ''],
                      })}
                    >
                      {s.displayName}
                    </Link>{' '}
                    <span className="muted">({(s.providerCount ?? 0).toLocaleString()})</span>
                  </li>
                ))}
              </ul>
            </>
          )}
          <p className="shortage-actions">
            <Link className="btn btn-small" to={searchLink({ countyFipsFilter: [fips] })}>
              Find providers in this county
            </Link>
            <ExternalLink href={HRSA_FINDER_URL}>HRSA shortage area finder</ExternalLink>
          </p>
          <Suspense fallback={null}>
            <CountyTopSpecialties fips={fips} />
          </Suspense>
          <SourceNote kind="HrsaHpsa" label="HRSA Health Professional Shortage Areas" />
          <SourceNote kind="HrsaMuaP" label="HRSA Medically Underserved Areas and Populations" />
        </>
      )}
    </aside>
  )
}
