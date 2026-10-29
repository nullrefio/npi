import { lazy, Suspense, useState } from 'react'
import type { FormEvent, ReactNode } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { TaxonomyPicker } from '../components/TaxonomyPicker'
import { DATA_GROUPS, sourceRows } from '../lib/sources'
import { POPULAR_SEARCHES, routeForQuery, searchLink } from '../lib/home'
import { formatDate } from '../lib/format'
import { useImportSources, useLatestImport } from '../lib/queries'
import { useCountUp } from '../lib/useCountUp'
import { useDocumentMeta } from '../lib/useDocumentMeta'

const RegistryAtAGlance = lazy(() => import('../components/InsightSections').then((m) => ({ default: m.RegistryAtAGlance })))

const DEMO_VIDEO_URL = 'https://npidata.cc/demo/demo.mp4'

function Stat({ label, value }: { label: string; value: number }) {
  const shown = useCountUp(value)
  return (
    <div className="hero-stat">
      <span className="stat-value">{shown.toLocaleString('en-US')}</span>
      <span className="stat-label">{label}</span>
    </div>
  )
}

function Icon({ children }: { children: ReactNode }) {
  return (
    <span className="feature-icon" aria-hidden="true">
      <svg
        width="22"
        height="22"
        viewBox="0 0 24 24"
        fill="none"
        stroke="currentColor"
        strokeWidth="1.8"
        strokeLinecap="round"
        strokeLinejoin="round"
      >
        {children}
      </svg>
    </span>
  )
}

/** Solutions by team. Wording stays on the lookup side of the line: no card promises verification (PLAN-restyle-clinical R-D2). */
const TEAMS: { title: string; text: string; to: string; cta: string; icon: ReactNode }[] = [
  {
    title: 'Credentialing',
    text: 'Start a file from the public record: registry, training, Medicare status, exclusions and state license data, each section with its source and date.',
    to: '/documentation',
    cta: 'See how teams use it',
    icon: <path d="M12 3l8 3v6c0 5-3.5 8-8 9-4.5-1-8-4-8-9V6l8-3zM8.5 12l2.5 2.5 4.5-5" />,
  },
  {
    title: 'Network adequacy',
    text: 'Map HRSA primary care, mental health and dental shortage areas and medically underserved areas, county by county, with provider counts.',
    to: '/shortage-areas',
    cta: 'Open the shortage map',
    icon: (
      <path d="M12 21s7-6.2 7-11a7 7 0 10-14 0c0 4.8 7 11 7 11zM12 12a2.5 2.5 0 100-5 2.5 2.5 0 000 5z" />
    ),
  },
  {
    title: 'Health-tech platforms',
    text: 'Every search on this site is a free, open REST API. No key and no sign-up, so you can look up a provider from your own app in one request.',
    to: '/documentation',
    cta: 'Explore the open API',
    icon: <path d="M8 8l-4 4 4 4M16 8l4 4-4 4M14 5l-4 14" />,
  },
]

const STEPS = [
  {
    title: 'Search',
    text: 'Type a name or a ten-digit NPI, or narrow by specialty, place and license. Every filter is in the address, so a search can be shared.',
  },
  {
    title: 'Open the record',
    text: 'One page joins the registry with public training, Medicare, exclusion and state license data. Each section names its source and its date.',
  },
  {
    title: 'Keep a copy',
    text: 'Download a PDF profile of any record, with the same sources and dates.',
  },
]

/** A static picture of a record's sections. It is labelled as an illustration and shows no provider (R-D10). */
const RECORD_SECTIONS: { name: string; source: string }[] = [
  { name: 'Registry', source: 'CMS NPPES registry' },
  { name: 'Medicare', source: 'CMS Medicare enrollment files' },
  { name: 'License board', source: 'State medical board' },
  { name: 'Exclusions', source: 'HHS-OIG, SAM.gov and state Medicaid exclusion lists' },
  { name: 'Training', source: 'CMS Doctors and Clinicians' },
]

function RecordDiagram() {
  return (
    <figure className="record-diagram">
      <figcaption>The sections of a provider record</figcaption>
      <ul>
        {RECORD_SECTIONS.map((s) => (
          <li key={s.name}>
            <strong>{s.name}</strong>
            <span className="muted">Source: {s.source}, as of its load date</span>
          </li>
        ))}
      </ul>
      <p className="muted">An illustration of the layout, not a real provider.</p>
    </figure>
  )
}

/** The latest as-of date among a group's sources that have loaded; empty when none has (never a guess). */
function groupAsOf(kinds: string[], rows: ReturnType<typeof sourceRows>): string {
  const dates = rows
    .filter((r) => kinds.includes(r.kind) && r.loaded && r.asOf)
    .map((r) => r.asOf)
    .sort()
  return dates.length ? formatDate(dates[dates.length - 1]) : ''
}

/** The four executive and recruiter entry points (executive release, section 6). The sources and cadences match `lib/sources.ts`. */
const EXECUTIVE_ENTRY_POINTS = [
  {
    title: 'Market brief',
    text: 'Clinicians per 100,000 people, years since graduation, new NPI registrations, demand and pay context for one specialty in a state, metro area or county, with a PDF to download.',
    sources: 'NPPES (weekly), CMS Doctors and Clinicians (monthly), Census ACS (yearly), BLS wages (yearly).',
    to: '/market',
    cta: 'Open a market brief',
  },
  {
    title: 'Opportunity map',
    text: 'County layers for supply per 100,000 people, the supply gap against the national rate, years since graduation and new registrations, beside the HRSA shortage designations.',
    sources: 'NPPES (weekly), CMS Doctors and Clinicians (monthly), Census ACS (yearly), HRSA designations.',
    to: '/shortage-areas?discipline=Market',
    cta: 'Open the map',
  },
  {
    title: 'Ownership',
    text: 'Which Medicare-enrolled facilities have private equity, holding company or REIT owners, as CMS publishes it. Organization owners only.',
    sources: 'CMS facility enrollment and All Owners files (quarterly or more often).',
    to: '/ownership',
    cta: 'Explore ownership',
  },
  {
    title: 'Staffing demand',
    text: 'Hospitals by the share of salaries that is contract labor, and nursing homes by contract nurse hours, in CMS’s own terms.',
    sources: 'CMS hospital cost reports (yearly), Payroll Based Journal (quarterly), Care Compare (monthly).',
    to: '/staffing-demand',
    cta: 'See staffing demand',
  },
] as const

export default function HomePage() {
  const [text, setText] = useState('')
  const [codes, setCodes] = useState<string[]>([])
  const [zip, setZip] = useState('')
  const navigate = useNavigate()
  const latest = useLatestImport()
  const sources = useImportSources()
  useDocumentMeta(
    'NPI Data | Every U.S. healthcare provider, with the public record beside it',
    'Search every U.S. provider by NPI, name, specialty, location or license, with training, hospital affiliations, Medicare status, exclusions and state license data joined from public sources. Free, open and no sign-up.',
  )
  const submit = (e: FormEvent) => {
    e.preventDefault()
    const q = text.trim()
    const near = zip.trim()
    // A ten-digit NPI goes straight to the record; blank-and-bare goes where the plain box always went.
    if (/^\d{10}$/.test(q) || (codes.length === 0 && !near)) {
      navigate(routeForQuery(text))
      return
    }
    navigate(searchLink({ search: q, taxonomyFilter: codes, nearPostalCode: near }))
  }
  const run = latest.data
  const finished = run?.finishedTimestamp ?? run?.startedTimestamp
  // The importer stores the counts on the run; a run from before that (or no run) simply hides them.
  const counts = run && run.totalProviders > 0 ? run : null
  const rows = sourceRows(sources.data?.items)
  const origin = typeof window !== 'undefined' ? window.location.origin : ''
  return (
    <div className="home">
      <section className="home-hero" aria-labelledby="home-title">
        <div className="container home-hero-grid">
          <div>
            <h1 id="home-title">Every U.S. provider, with the public record beside it.</h1>
            <p className="home-lead">
              Search the full National Provider Identifier registry, joined by NPI with training,
              hospital affiliations, Medicare status, exclusions and state licenses from other
              public datasets. Free, open and no sign-up.
            </p>
          </div>
          {counts || finished ? (
            <div className="hero-stats" role="group" aria-label="The registry in numbers">
              {counts ? (
                <>
                  <Stat label="Providers in the registry" value={counts.totalProviders} />
                  <Stat label="Individual clinicians" value={counts.individualCount} />
                  <Stat label="Organizations" value={counts.organizationCount} />
                </>
              ) : null}
              {finished ? (
                <div className="hero-stat">
                  <span className="stat-value stat-date">{formatDate(finished)}</span>
                  <span className="stat-label">Data current as of</span>
                </div>
              ) : null}
            </div>
          ) : null}
        </div>
      </section>

      <div className="container">
        <form className="search-card" onSubmit={submit} role="search" aria-label="Find a provider">
          <div className="search-card-fields">
            <div className="field">
              <label htmlFor="home-q">Provider name or NPI</label>
              <input
                id="home-q"
                type="search"
                placeholder="NPI number or name"
                autoComplete="off"
                value={text}
                onChange={(e) => setText(e.target.value)}
              />
            </div>
            <TaxonomyPicker selected={codes} onChange={setCodes} />
            <div className="field">
              <label htmlFor="home-zip">Near ZIP code</label>
              <input
                id="home-zip"
                type="text"
                inputMode="numeric"
                autoComplete="postal-code"
                maxLength={5}
                pattern="[0-9]{5}"
                title="Five digit ZIP code"
                placeholder="e.g. 30303"
                value={zip}
                onChange={(e) => setZip(e.target.value.replace(/\D/g, ''))}
              />
            </div>
            <button type="submit" className="btn search-card-submit">
              Search providers
            </button>
          </div>
        </form>

        <Suspense fallback={null}>
          <RegistryAtAGlance />
        </Suspense>

        <section className="popular" aria-labelledby="home-popular">
          <h2 id="home-popular" className="popular-title">
            Popular searches
          </h2>
          <ul className="chips">
            {POPULAR_SEARCHES.map((q) => (
              <li key={q.label}>
                <Link className="chip" to={searchLink(q.filters)}>
                  {q.label}
                </Link>
              </li>
            ))}
            <li>
              <Link className="chip" to="/search">
                Browse all providers
              </Link>
            </li>
          </ul>
        </section>

        <section className="home-section" aria-labelledby="home-teams">
          <h2 id="home-teams" className="section-title">
            Solutions by team
          </h2>
          <ul className="features">
            {TEAMS.map((t) => (
              <li key={t.title} className="feature">
                <Icon>{t.icon}</Icon>
                <h3>{t.title}</h3>
                <p>{t.text}</p>
                <Link className="feature-link" to={t.to}>
                  {t.cta}
                </Link>
              </li>
            ))}
          </ul>
        </section>

        <section className="home-section" aria-labelledby="home-executives">
          <h2 id="home-executives" className="section-title">
            For executives and recruiters
          </h2>
          <p className="section-lead">
            Market, ownership and staffing context from public files, free and with the source and date beside each figure.
            These pages describe areas, groups and facilities, never one clinician.
          </p>
          <ul className="features">
            {EXECUTIVE_ENTRY_POINTS.map((e) => (
              <li key={e.title} className="feature">
                <h3>{e.title}</h3>
                <p>{e.text}</p>
                <p className="muted">{e.sources}</p>
                <Link className="feature-link" to={e.to}>
                  {e.cta}
                </Link>
              </li>
            ))}
          </ul>
        </section>

        <section className="home-section" aria-labelledby="home-how">
          <h2 id="home-how" className="section-title">
            How it works
          </h2>
          <div className="how">
            <ol className="how-steps">
              {STEPS.map((s, i) => (
                <li key={s.title}>
                  <span className="how-number" aria-hidden="true">
                    {i + 1}
                  </span>
                  <div>
                    <h3>{s.title}</h3>
                    <p>{s.text}</p>
                    {i === STEPS.length - 1 ? (
                      <Link className="btn btn-quiet btn-small" to="/about#pdf">
                        About the PDF profile
                      </Link>
                    ) : null}
                  </div>
                </li>
              ))}
            </ol>
            <RecordDiagram />
          </div>
        </section>

        <section className="home-section" aria-labelledby="home-demo">
          <h2 id="home-demo" className="section-title">
            See it in action
          </h2>
          <p className="section-lead">A one-minute tour of searching a provider and reading the record.</p>
          <div className="demo-video">
            {/* Hard-coded production URL so the video also plays from a local dev server. */}
            <video controls preload="none" playsInline poster="/demo-poster.jpg" src={DEMO_VIDEO_URL}>
              Your browser can&apos;t play this video.{' '}
              <a href={DEMO_VIDEO_URL}>Download the demo video</a>.
            </video>
          </div>
        </section>

        <section className="home-section" aria-labelledby="home-data">
          <h2 id="home-data" className="section-title">
            The data
          </h2>
          <p className="section-lead">
            The NPI registry says who a provider is. We join it, by NPI, with public files so one
            page answers the questions people actually ask. A section only appears when its source
            has data for that provider, and no data never means &ldquo;no&rdquo;.
          </p>
          <div className="data-table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th scope="col">Data</th>
                  <th scope="col">Publisher</th>
                  <th scope="col">Refreshed</th>
                  <th scope="col">As of</th>
                </tr>
              </thead>
              <tbody>
                {DATA_GROUPS.map((g) => (
                  <tr key={g.title}>
                    <th scope="row">{g.title}</th>
                    <td>{g.from}</td>
                    <td>{g.updated}</td>
                    <td>{groupAsOf(g.kinds, rows) || 'Not loaded'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className="muted">
            <Link to="/about#sources">See every source and when it was last loaded.</Link>
          </p>
        </section>

        <section className="home-section" aria-labelledby="home-faq">
          <h2 id="home-faq" className="section-title">
            Common questions
          </h2>
          <div className="faq">
            <details>
              <summary>Where does the data come from?</summary>
              <p>
                The registry is the CMS NPPES file. Training, Medicare, exclusion, shortage-area and
                state license data come from CMS, HHS-OIG, HRSA, the Census Bureau and state
                medical boards.{' '}
                <Link to="/about#sources">Every source is listed with its date.</Link>
              </p>
            </details>
            <details>
              <summary>Do you rate providers?</summary>
              <p>
                No. This site shows public records only. There are no ratings, reviews or scores,
                and no data never means &ldquo;no&rdquo;.
              </p>
            </details>
            <details>
              <summary>How current is it?</summary>
              <p>
                {finished
                  ? `The registry was last loaded on ${formatDate(finished)}. `
                  : 'The registry is refreshed from CMS releases. '}
                Each section of a provider page shows the date its own source is current as of.
              </p>
            </details>
            <details>
              <summary>What is an NPI?</summary>
              <p>
                A National Provider Identifier is the unique 10-digit number every U.S. healthcare
                provider uses on claims, referrals and prescriptions. It is issued free by CMS, and
                it stays with the provider for life. <Link to="/about">Learn more.</Link>
              </p>
            </details>
          </div>
        </section>

        <section className="closing-band" aria-labelledby="home-api">
          <div>
            <h2 id="home-api">Find a provider, or build on the open API.</h2>
            <p>
              No key and no sign-up. Look up a provider from your own app in one request.
            </p>
            <div className="closing-actions">
              <Link className="btn btn-light" to="/search">
                Search providers
              </Link>
              <Link className="btn btn-outline-light" to="/documentation">
                Read the API docs
              </Link>
            </div>
          </div>
          <pre className="code" aria-label="Example requests">
            <code>{`curl "${origin}/api/v1/provider/1234567893"\ncurl "${origin}/api/v1/provider?lastName=smith&stateFilter=GA"`}</code>
          </pre>
        </section>
      </div>
    </div>
  )
}
