import { lazy, Suspense } from 'react'
import { Link, useParams } from 'react-router-dom'
import { LandingNotFound } from '../components/LandingNotFound'
import { LandingResults } from '../components/LandingResults'
import { SkeletonRows } from '../components/Skeleton'
import { SourceNote } from '../components/SourceNote'
import { ApiError } from '../lib/api'
import { formatName } from '../lib/format'
import { itemListScript, locationPath, placeName, specialtyPath } from '../lib/landing'
import { useLandingLocationCity, useLandingLocationState, useLandingStates } from '../lib/queries'
import { useDocumentMeta } from '../lib/useDocumentMeta'

const LocationInsightsSections = lazy(() =>
  import('../components/InsightSections').then((m) => ({ default: m.LocationInsightsSections })),
)

/** `/location` lists states and territories; `/location/:state/:city?` is one state or city and what practices there. */
export default function LocationLandingPage() {
  const { state, city } = useParams()
  if (!state) return <Hub />
  if (!city) return <InState state={state} />
  return <InCity state={state} city={city} />
}

function Json({ name, items }: { name: string; items: { name: string; path: string }[] }) {
  if (items.length === 0) return null
  return (
    <script
      type="application/ld+json"
      dangerouslySetInnerHTML={{ __html: itemListScript(name, items, window.location.origin) }}
    />
  )
}

function Failed({ error, what }: { error: unknown; what: string }) {
  return error instanceof ApiError && error.status === 404 ? (
    <LandingNotFound what={what} hub="/location" hubLabel="Browse all states" />
  ) : (
    <p role="alert">Could not load this page. Please try again.</p>
  )
}

function Hub() {
  useDocumentMeta(
    'Healthcare providers by state | NPI Data',
    'Browse U.S. healthcare providers by state, territory and city, from the CMS NPPES registry.',
    { canonical: true },
  )
  const query = useLandingStates()
  const items = query.data?.items ?? []
  return (
    <section>
      <h1>Healthcare providers by state</h1>
      <p className="section-lead">States and territories with providers in the registry. Pick one to see its cities and specialties.</p>
      {query.isPending ? (
        <SkeletonRows rows={6} />
      ) : query.error ? (
        <p role="alert">Could not load the states. Please try again.</p>
      ) : (
        <>
          <Json name="States" items={items.map((x) => ({ name: x.stateName, path: locationPath(x.state) }))} />
          <ul className="plain-list state-columns" aria-label="States">
            {items.map((x) => (
              <li key={x.state}>
                <Link to={locationPath(x.state)}>{x.stateName}</Link>{' '}
                <span className="muted">{x.providerCount.toLocaleString()}</span>
              </li>
            ))}
          </ul>
        </>
      )}
    </section>
  )
}

function InState({ state }: { state: string }) {
  const query = useLandingLocationState(state)
  const page = query.data
  useDocumentMeta(
    page ? `Healthcare providers in ${page.stateName} | NPI Data` : 'State | NPI Data',
    page
      ? `${page.providerCount.toLocaleString()} active providers in ${page.stateName}: top cities and specialties, from the NPPES registry.`
      : undefined,
    { canonical: true, noindex: !!page && !page.isIndexable },
  )
  if (query.isPending) return <SkeletonRows rows={5} />
  if (query.error || !page) return <Failed error={query.error} what="that state" />
  return (
    <article>
      <p className="crumbs">
        <Link to="/location">States</Link> › {page.stateName}
      </p>
      <h1>Healthcare providers in {page.stateName}</h1>
      <p className="section-lead">
        {page.providerCount.toLocaleString()} active individual providers list a practice address in {page.stateName}. Counts are as of the
        last registry load.
      </p>
      <Json
        name={`Cities in ${page.stateName}`}
        items={page.topCities.map((c) => ({ name: formatName(c.cityName), path: locationPath(state, c.citySlug) }))}
      />
      {page.topCities.length > 0 ? (
        <>
          <h2>Cities with the most providers</h2>
          <ul className="plain-list state-columns" aria-label="Cities">
            {page.topCities.map((c) => (
              <li key={c.citySlug}>
                <Link to={locationPath(state, c.citySlug)}>{formatName(c.cityName)}</Link>{' '}
                <span className="muted">{c.providerCount.toLocaleString()}</span>
              </li>
            ))}
          </ul>
        </>
      ) : null}
      {page.topSpecialties.length > 0 ? (
        <>
          <h2>Most common specialties</h2>
          <ul className="plain-list state-columns" aria-label="Specialties">
            {page.topSpecialties.map((s) => (
              <li key={s.slug}>
                <Link to={specialtyPath(s.slug, state)}>{s.name}</Link>{' '}
                <span className="muted">{s.providerCount.toLocaleString()}</span>
              </li>
            ))}
          </ul>
        </>
      ) : null}
      <Suspense fallback={null}>
        <LocationInsightsSections state={state} stateName={page.stateName} placeName={page.stateName} />
      </Suspense>
      <LandingResults search={{ state: page.state }} label={page.stateName} />
      <SourceNote kind="NppesFull" label="CMS NPPES registry" />
    </article>
  )
}

function InCity({ state, city }: { state: string; city: string }) {
  const query = useLandingLocationCity(state, city)
  const page = query.data
  const place = page ? placeName(page.city) : ''
  useDocumentMeta(
    page ? `Healthcare providers in ${place} | NPI Data` : 'City | NPI Data',
    page
      ? `${page.city.providerCount.toLocaleString()} active providers in ${place}, with the specialties that have five or more, from the NPPES registry.`
      : undefined,
    { canonical: true, noindex: !!page && !page.isIndexable },
  )
  if (query.isPending) return <SkeletonRows rows={5} />
  if (query.error || !page) return <Failed error={query.error} what="that city" />
  return (
    <article>
      <p className="crumbs">
        <Link to="/location">States</Link> › <Link to={locationPath(state)}>{page.city.stateName}</Link> ›{' '}
        {formatName(page.city.cityName)}
      </p>
      <h1>Healthcare providers in {place}</h1>
      <p className="section-lead">
        {page.city.providerCount.toLocaleString()} active individual providers list a practice address in {place}. Counts are as of the last
        registry load.
        {page.city.countyFips ? (
          <>
            {' '}
            <Link to={`/shortage-areas/${page.city.countyFips}`}>
              Shortage designations in {page.city.countyName ? formatName(page.city.countyName) : 'the county'}
            </Link>
            .
          </>
        ) : null}
      </p>
      <Json
        name={`Specialties in ${place}`}
        items={page.specialties.map((s) => ({ name: s.name, path: specialtyPath(s.slug, state, city) }))}
      />
      {page.specialties.length > 0 ? (
        <>
          <h2>Specialties</h2>
          <ul className="plain-list" aria-label="Specialties">
            {page.specialties.map((s) => (
              <li key={s.slug}>
                <Link to={specialtyPath(s.slug, state, city)}>{s.name}</Link>{' '}
                <span className="muted">{s.providerCount.toLocaleString()}</span>
              </li>
            ))}
          </ul>
        </>
      ) : null}
      <Suspense fallback={null}>
        <LocationInsightsSections state={state} city={city} stateName={page.city.stateName} placeName={place} />
      </Suspense>
      <LandingResults
        search={{
          state: page.city.state,
          cityName: page.city.cityName,
          countyFips: page.city.splitByCounty ? page.city.countyFips : null,
        }}
        label={place}
      />
      <SourceNote kind="NppesFull" label="CMS NPPES registry" />
    </article>
  )
}
