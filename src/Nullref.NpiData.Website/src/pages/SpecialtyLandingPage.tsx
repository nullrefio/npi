import { lazy, Suspense } from 'react'
import { Link, useParams } from 'react-router-dom'
import { LandingNotFound } from '../components/LandingNotFound'
import { LandingResults } from '../components/LandingResults'
import { SkeletonRows } from '../components/Skeleton'
import { SourceNote } from '../components/SourceNote'
import { ApiError } from '../lib/api'
import type {
  LandingSpecialtyCityPage,
  LandingSpecialtyPage,
  LandingSpecialtyStatePage,
} from '../lib/api'
import { formatName } from '../lib/format'
import { itemListScript, locationPath, placeName, specialtyPath } from '../lib/landing'
import {
  useLandingSpecialties,
  useLandingSpecialty,
  useLandingSpecialtyCity,
  useLandingSpecialtyState,
} from '../lib/queries'
import { marketPath } from '../lib/market'
import { useDocumentMeta } from '../lib/useDocumentMeta'

const SpecialtyInsightsSections = lazy(() =>
  import('../components/InsightSections').then((m) => ({ default: m.SpecialtyInsightsSections })),
)

const ASOF = 'Counts are active individual providers whose primary taxonomy is this specialty, as of the last registry load.'

/** `/specialty` lists specialties; `/specialty/:slug/:state?/:city?` is one specialty nationwide, in a state, or in a city. */
export default function SpecialtyLandingPage() {
  const { slug, state, city } = useParams()
  if (!slug) return <Hub />
  if (!state) return <National slug={slug} />
  if (!city) return <InState slug={slug} state={state} />
  return <InCity slug={slug} state={state} city={city} />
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
  const notFound = error instanceof ApiError && error.status === 404
  return notFound ? (
    <LandingNotFound what={what} hub="/specialty" hubLabel="Browse all specialties" />
  ) : (
    <p role="alert">Could not load this page. Please try again.</p>
  )
}

function Hub() {
  useDocumentMeta(
    'Healthcare providers by specialty | NPI Data',
    'Browse U.S. healthcare providers by specialty, state and city, from the CMS NPPES registry.',
    { canonical: true },
  )
  const query = useLandingSpecialties()
  const items = query.data?.items ?? []
  return (
    <section>
      <h1>Healthcare providers by specialty</h1>
      <p className="section-lead">
        Every specialty in the NUCC taxonomy that has providers in the registry. Pick one to see how many
        there are, where they practice and who they are.
      </p>
      {query.isPending ? (
        <SkeletonRows rows={6} />
      ) : query.error ? (
        <p role="alert">Could not load the specialties. Please try again.</p>
      ) : (
        <>
          <Json name="Specialties" items={items.map((x) => ({ name: x.name, path: specialtyPath(x.slug) }))} />
          <ul className="plain-list state-columns cols-2" aria-label="Specialties">
            {items.map((x) => (
              <li key={x.slug}>
                <Link to={specialtyPath(x.slug)}>{x.name}</Link>{' '}
                <span className="muted">{x.providerCount.toLocaleString()}</span>
              </li>
            ))}
          </ul>
        </>
      )}
    </section>
  )
}

function Crumbs({ parts }: { parts: { to?: string; label: string }[] }) {
  return (
    <p className="crumbs">
      {parts.map((p, i) => (
        <span key={p.label}>
          {i > 0 ? ' › ' : ''}
          {p.to ? <Link to={p.to}>{p.label}</Link> : p.label}
        </span>
      ))}
    </p>
  )
}

function National({ slug }: { slug: string }) {
  const query = useLandingSpecialty(slug)
  const page: LandingSpecialtyPage | undefined = query.data
  const name = page?.specialty.name ?? 'Specialty'
  useDocumentMeta(
    page ? `${name} providers in the United States | NPI Data` : 'Specialty | NPI Data',
    page
      ? `${page.providerCount.toLocaleString()} active ${name} providers in the NPPES registry, by state.`
      : undefined,
    { canonical: true, noindex: !!page && !page.isIndexable },
  )
  if (query.isPending) return <SkeletonRows rows={5} />
  if (query.error || !page) return <Failed error={query.error} what="that specialty" />
  return (
    <article>
      <Crumbs parts={[{ to: '/specialty', label: 'Specialties' }, { label: name }]} />
      <h1>{name} providers in the United States</h1>
      <p className="section-lead">
        {page.providerCount.toLocaleString()} active individual providers list {name} as their primary
        specialty. {ASOF}
      </p>
      <Json
        name={`${name} by state`}
        items={page.topStates.map((s) => ({ name: s.stateName, path: specialtyPath(slug, s.state) }))}
      />
      <h2>States with the most</h2>
      <ul className="plain-list state-columns" aria-label="States">
        {page.topStates.map((s) => (
          <li key={s.state}>
            <Link to={specialtyPath(slug, s.state)}>{s.stateName}</Link>{' '}
            <span className="muted">{s.providerCount.toLocaleString()}</span>
          </li>
        ))}
      </ul>
      <p>
        <Link to={marketPath(slug)}>Market brief for {name}: supply, age and pay</Link>
      </p>
      <Suspense fallback={null}>
        <SpecialtyInsightsSections slug={slug} name={name} />
      </Suspense>
      <LandingResults search={{ taxonomyCode: page.specialty.taxonomyCode }} label={name} />
      <SourceNote kind="NppesFull" label="CMS NPPES registry" />
    </article>
  )
}

function InState({ slug, state }: { slug: string; state: string }) {
  const query = useLandingSpecialtyState(slug, state)
  const page: LandingSpecialtyStatePage | undefined = query.data
  const name = page?.specialty.name ?? 'Specialty'
  useDocumentMeta(
    page ? `${name} providers in ${page.stateName} | NPI Data` : 'Specialty | NPI Data',
    page
      ? `${page.providerCount.toLocaleString()} active ${name} providers in ${page.stateName}, by city, from the NPPES registry.`
      : undefined,
    { canonical: true, noindex: !!page && !page.isIndexable },
  )
  if (query.isPending) return <SkeletonRows rows={5} />
  if (query.error || !page) return <Failed error={query.error} what="that specialty and state" />
  const supply = page.supply
  return (
    <article>
      <Crumbs
        parts={[
          { to: '/specialty', label: 'Specialties' },
          { to: specialtyPath(slug), label: name },
          { label: page.stateName },
        ]}
      />
      <h1>
        {name} providers in {page.stateName}
      </h1>
      <p className="section-lead">
        {page.providerCount.toLocaleString()} active individual providers list {name} as their primary
        specialty and practice in {page.stateName}. {ASOF}
      </p>
      {supply && supply.statePer100k != null ? (
        <p>
          For the {supply.taxonomyGroup.toLowerCase()} field as a whole, {page.stateName} has{' '}
          {supply.statePer100k.toLocaleString()} providers per 100,000 residents
          {supply.nationalPer100k != null
            ? `, against ${supply.nationalPer100k.toLocaleString()} nationally`
            : ''}
          . <Link to="/shortage-areas">See the supply map</Link>.
        </p>
      ) : null}
      <Json
        name={`${name} in ${page.stateName} by city`}
        items={page.topCities.map((c) => ({
          name: formatName(c.cityName),
          path: specialtyPath(slug, state, c.citySlug),
        }))}
      />
      {page.topCities.length > 0 ? (
        <>
          <h2>Cities with the most</h2>
          <ul className="plain-list" aria-label="Cities">
            {page.topCities.map((c) => (
              <li key={c.citySlug}>
                <Link to={specialtyPath(slug, state, c.citySlug)}>{formatName(c.cityName)}</Link>{' '}
                <span className="muted">{c.providerCount.toLocaleString()}</span>
              </li>
            ))}
          </ul>
        </>
      ) : null}
      <p>
        <Link to={locationPath(state)}>All specialties in {page.stateName}</Link>
      </p>
      <p>
        <Link to={marketPath(slug, { state: page.state })}>Market brief for {name} in {page.stateName}</Link>
      </p>
      <Suspense fallback={null}>
        <SpecialtyInsightsSections slug={slug} name={name} state={page.state} stateName={page.stateName} />
      </Suspense>
      <LandingResults
        search={{ taxonomyCode: page.specialty.taxonomyCode, state: page.state }}
        label={`${name} in ${page.stateName}`}
      />
      <SourceNote kind="NppesFull" label="CMS NPPES registry" />
    </article>
  )
}

function InCity({ slug, state, city }: { slug: string; state: string; city: string }) {
  const query = useLandingSpecialtyCity(slug, state, city)
  const page: LandingSpecialtyCityPage | undefined = query.data
  const name = page?.specialty.name ?? 'Specialty'
  const place = page ? placeName(page.city) : ''
  useDocumentMeta(
    page ? `${name} providers in ${place} | NPI Data` : 'Specialty | NPI Data',
    page
      ? `${page.providerCount != null ? `${page.providerCount.toLocaleString()} active ` : 'Active '}${name} providers in ${place}, from the NPPES registry.`
      : undefined,
    { canonical: true, noindex: !!page && !page.isIndexable },
  )
  if (query.isPending) return <SkeletonRows rows={5} />
  if (query.error || !page) return <Failed error={query.error} what="that specialty and city" />
  const count = page.providerCount
  return (
    <article>
      <Crumbs
        parts={[
          { to: '/specialty', label: 'Specialties' },
          { to: specialtyPath(slug), label: name },
          { to: specialtyPath(slug, state), label: page.city.stateName },
          { label: formatName(page.city.cityName) },
        ]}
      />
      <h1>
        {name} providers in {place}
      </h1>
      <p className="section-lead">
        {count != null
          ? `${count.toLocaleString()} active individual providers list ${name} as their primary specialty and practice in ${place}. ${ASOF}`
          : `The registry lists fewer than five ${name} providers in ${place}.`}
      </p>
      <p>
        <Link to={locationPath(state, city)}>All specialties in {place}</Link>
        {page.city.countyFips ? (
          <>
            {' · '}
            <Link to={`/shortage-areas/${page.city.countyFips}`}>
              Shortage designations in {page.city.countyName ? formatName(page.city.countyName) : 'the county'}
            </Link>
          </>
        ) : null}
      </p>
      <LandingResults
        search={{
          taxonomyCode: page.specialty.taxonomyCode,
          state: page.city.state,
          cityName: page.city.cityName,
          countyFips: page.city.splitByCounty ? page.city.countyFips : null,
        }}
        label={`${name} in ${place}`}
      />
      <SourceNote kind="NppesFull" label="CMS NPPES registry" />
    </article>
  )
}
