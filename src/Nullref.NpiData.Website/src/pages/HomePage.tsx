import { useState } from 'react'
import type { FormEvent, ReactNode } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { ExternalLink } from '../components/ExternalLink'
import { DATA_GROUPS } from '../lib/sources'
import { POPULAR_SEARCHES, routeForQuery, searchLink } from '../lib/home'
import { formatDate } from '../lib/format'
import { useLatestImport } from '../lib/queries'
import { useCountUp } from '../lib/useCountUp'
import { useDocumentMeta } from '../lib/useDocumentMeta'

function Stat({ label, value }: { label: string; value: number }) {
  const shown = useCountUp(value)
  return (
    <div className="stat">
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

const FEATURES = [
  {
    title: 'Verify an NPI',
    text: 'Confirm a number is real, active and belongs to the name you were given.',
    icon: <path d="M12 3l8 3v6c0 5-3.5 8-8 9-4.5-1-8-4-8-9V6l8-3zM8.5 12l2.5 2.5 4.5-5" />,
  },
  {
    title: 'Search by specialty',
    text: 'Hundreds of NUCC specialty codes, shown in plain English instead of codes.',
    icon: <path d="M3 12h4l2-5 4 10 2-5h6" />,
  },
  {
    title: 'Search by place',
    text: 'Narrow by state, city or ZIP, using the practice address or the mailing one.',
    icon: (
      <path d="M12 21s7-6.2 7-11a7 7 0 10-14 0c0 4.8 7 11 7 11zM12 12a2.5 2.5 0 100-5 2.5 2.5 0 000 5z" />
    ),
  },
  {
    title: 'Check a license',
    text: 'Find a provider from a state license number, or filter by license state.',
    icon: <path d="M4 5h16v14H4zM8 10h8M8 14h5" />,
  },
]

export default function HomePage() {
  const [text, setText] = useState('')
  const navigate = useNavigate()
  const latest = useLatestImport()
  useDocumentMeta(
    'NPI Registry Lookup | Find any U.S. healthcare provider',
    'Search every U.S. provider by NPI, name, specialty, location or license, with training, hospital affiliations, Medicare status, exclusions and state license data joined from public sources. Free, open and no sign-up.',
  )
  const submit = (e: FormEvent) => {
    e.preventDefault()
    navigate(routeForQuery(text))
  }
  const run = latest.data
  const finished = run?.finishedTimestamp ?? run?.startedTimestamp
  // The importer stores the counts on the run; a run from before that (or no run) simply hides the strip.
  const counts = run && run.totalProviders > 0 ? run : null
  const origin = typeof window !== 'undefined' ? window.location.origin : ''
  return (
    <div className="home">
      <section className="hero" aria-labelledby="home-title">
        <svg
          className="hero-pulse"
          viewBox="0 0 1000 120"
          preserveAspectRatio="none"
          aria-hidden="true"
        >
          <path
            className="pulse-base"
            d="M0 60H180L205 60 225 20 250 100 275 10 295 60H520L545 60 565 30 590 85 610 60H820L840 60 860 25 885 95 905 60H1000"
          />
          <path
            className="pulse-trace"
            pathLength="1600"
            d="M0 60H180L205 60 225 20 250 100 275 10 295 60H520L545 60 565 30 590 85 610 60H820L840 60 860 25 885 95 905 60H1000"
          />
        </svg>
        <span className="eyebrow">
          <b>FREE</b> The U.S. NPI registry, searchable
        </span>
        <h1 id="home-title">
          Find any U.S. healthcare provider <span className="mint">in seconds.</span>
        </h1>
        <p className="hero-sub">
          Search the full National Provider Identifier registry, enriched with training, hospital
          affiliations, Medicare status, exclusions and state licenses from other public datasets.
          Free, open and no sign-up.
        </p>
        <form onSubmit={submit} role="search">
          <label htmlFor="home-q" className="sr-only">
            NPI number or name
          </label>
          <input
            id="home-q"
            type="search"
            placeholder="NPI number or name"
            value={text}
            onChange={(e) => setText(e.target.value)}
          />
          <button type="submit" className="btn">
            Search
          </button>
        </form>
        <p className="hero-links">
          <Link to="/search">Browse all providers</Link>
        </p>
      </section>

      {counts || finished ? (
        <section aria-label="The registry in numbers">
          {counts ? (
            <div className="stats">
              <Stat label="Providers in the registry" value={counts.totalProviders} />
              <Stat label="Individual clinicians" value={counts.individualCount} />
              <Stat label="Organizations" value={counts.organizationCount} />
            </div>
          ) : null}
          {finished ? <p className="muted">Data current as of {formatDate(finished)}.</p> : null}
        </section>
      ) : null}

      <section aria-labelledby="home-features">
        <h2 id="home-features" className="section-title">
          What you can do
        </h2>
        <ul className="features">
          {FEATURES.map((f) => (
            <li key={f.title} className="feature">
              <Icon>{f.icon}</Icon>
              <h3>{f.title}</h3>
              <p>{f.text}</p>
            </li>
          ))}
        </ul>
      </section>

      <section aria-labelledby="home-data">
        <h2 id="home-data" className="section-title">
          More than a registry lookup
        </h2>
        <p className="section-lead">
          The NPI registry says who a provider is. We join it, by NPI, with public files from CMS,
          HHS-OIG, HRSA, the Census Bureau and state medical boards, so one page answers the
          questions people actually ask: where they trained, who they practice with, whether they
          are excluded, and whether they take Medicare.
        </p>
        <ul className="features data-groups">
          {DATA_GROUPS.map((g) => (
            <li key={g.title} className="feature">
              <h3>{g.title}</h3>
              <p>{g.value}</p>
              <dl className="data-meta">
                <dt>From</dt>
                <dd>{g.from}</dd>
                <dt>Updated</dt>
                <dd>{g.updated}</dd>
              </dl>
            </li>
          ))}
        </ul>
        <p>
          <Link to="/shortage-areas">Explore the shortage map</Link>: HRSA primary care, mental health and dental health shortage
          areas and medically underserved areas, county by county.
        </p>
        <p className="muted">
          Every section of a provider page names its source and the date it is current as of. A
          section only appears when its source has data for that provider, and no data never means
          &ldquo;no&rdquo;. <Link to="/about#sources">See every source and when it was last loaded.</Link>
        </p>
      </section>

      <section aria-labelledby="home-popular">
        <h2 id="home-popular" className="section-title">
          Popular searches
        </h2>
        <ul className="chips" style={{ listStyle: 'none', padding: 0 }}>
          {POPULAR_SEARCHES.map((q) => (
            <li key={q.label}>
              <Link className="chip" to={searchLink(q.filters)}>
                {q.label}
              </Link>
            </li>
          ))}
        </ul>
      </section>

      <section className="callout" aria-labelledby="home-npi">
        <div>
          <h2 id="home-npi">What is an NPI?</h2>
          <p>
            A National Provider Identifier is the unique 10-digit number every U.S. healthcare
            provider uses on claims, referrals and prescriptions. It is issued free by CMS, and it
            stays with the provider for life.
          </p>
        </div>
        <Link className="btn btn-quiet" to="/about">
          Learn more
        </Link>
      </section>

      <section className="api-band" aria-labelledby="home-api">
        <div>
          <h2 id="home-api">Building something? It is all an open API.</h2>
          <p>
            Every search on this site is a free REST API. No key and no sign-up, so you can look up
            a provider from your own app in one request.
          </p>
          <ExternalLink className="btn btn-mint" href="/api/swagger">
            Explore the API
          </ExternalLink>
        </div>
        <pre className="code" aria-label="Example requests">
          <code>{`curl "${origin}/api/v1/provider/1234567893"\ncurl "${origin}/api/v1/provider?lastName=smith&stateFilter=GA"`}</code>
        </pre>
      </section>
    </div>
  )
}
