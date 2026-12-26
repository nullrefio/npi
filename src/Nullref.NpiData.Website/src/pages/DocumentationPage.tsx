import { useState } from 'react'
import type { ReactNode } from 'react'
import { Link } from 'react-router-dom'
import { ExternalLink } from '../components/ExternalLink'
import { formatDate } from '../lib/format'
import { useImportSources, useLatestImport } from '../lib/queries'
import { SOURCES, sourceRows } from '../lib/sources'
import { useDocumentMeta } from '../lib/useDocumentMeta'

/**
 * /documentation: how the site helps a recruiting firm with its own credentialing department. Built from the same
 * components and styles as the home page, and the sources table reads the same `SOURCES` list as the About page.
 */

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

function StepNumber({ n }: { n: number }) {
  return (
    <span className="feature-icon doc-step" aria-hidden="true">
      {n}
    </span>
  )
}

const PROBLEMS = [
  {
    title: 'Coordinator hours',
    text: 'Each candidate is checked by hand on NPPES, the OIG exclusion search, Medicare lookups and every state board, one site at a time.',
    icon: <path d="M12 7v5l3 2M12 21a9 9 0 100-18 9 9 0 000 18z" />,
  },
  {
    title: 'Lost placements',
    text: 'An exclusion, a Medicare revocation or a license that is not current surfaces after the client has already said yes.',
    icon: (
      <path d="M12 9v4M12 17h.01M10.3 3.9L2 18a2 2 0 001.7 3h16.6a2 2 0 001.7-3L13.7 3.9a2 2 0 00-3.4 0z" />
    ),
  },
  {
    title: 'Slower starts',
    text: 'Every day spent re-keying details and chasing lookups is a day later to start, and for locum roles that decides the placement.',
    icon: <path d="M3 12h4l2-5 4 10 2-5h6" />,
  },
  {
    title: 'Sourcing blind spots',
    text: 'No easy way to find every psychiatrist within 50 miles of a client in a mental health shortage county, with their hospital ties.',
    icon: (
      <path d="M12 21s7-6.2 7-11a7 7 0 10-14 0c0 4.8 7 11 7 11zM12 12a2.5 2.5 0 100-5 2.5 2.5 0 000 5z" />
    ),
  },
]

const STEPS = [
  {
    title: 'Source',
    text: 'Find clinicians by specialty, state, license, distance from a client ZIP, hospital, training or the services they perform.',
  },
  {
    title: 'Pre-screen',
    text: 'Before a recruiter spends time on a candidate, confirm the NPI is active, the name matches, and nothing on the exclusion or revocation lists stands out.',
  },
  {
    title: 'Prepare the file',
    text: 'Pre-fill the credentialing file with registry details, license numbers, specialties, training and affiliations, and attach the provider PDF.',
  },
  {
    title: 'Match to clients',
    text: 'Show the right fit: Medicare enrollment, ordering and referring, telehealth, practice activity and shortage-area context.',
  },
  {
    title: 'Monitor',
    text: 'Re-check the active roster through the batch API after each monthly source refresh, and act on new exclusions, deactivations or revocations.',
  },
]

const QUESTIONS = [
  [
    'Is this a real, active NPI for this person?',
    'NPI status, deactivation and reactivation dates, and a verify call that checks an NPI against a last name.',
    'CMS NPPES',
  ],
  [
    'Are they excluded from federal health programs?',
    'A clear notice with the exclusion date and type, an Excluded badge in results, and a search filter. Federal debarments and state Medicaid exclusion lists are checked too.',
    'HHS-OIG LEIE, SAM.gov exclusions, state Medicaid exclusion lists',
  ],
  [
    'Is their license current?',
    'License numbers by state from the registry; for Texas, California, Washington and Delaware, the board’s own status, expiry and any public disciplinary flag.',
    'NPPES, Texas Medical Board, California DCA, Washington DOH, Delaware DPR',
  ],
  [
    'Can they bill Medicare?',
    'Enrollment by state, pending applications, ordering and referring eligibility, opt-out periods, revocations, revalidation due dates, opioid treatment program enrollment and MIPS quality scores.',
    'CMS enrollment, pending, order and referring, opt-out, revoked, revalidation, opioid treatment program and MIPS files',
  ],
  [
    'Where did they train, and where do they practice?',
    'Medical school and graduation year, group practices, hospital affiliations, telehealth and Medicare assignment.',
    'CMS Doctors and Clinicians, Facility Affiliation, Hospital General Information',
  ],
  [
    'What do they actually do?',
    'Medicare totals, the ten services billed most often, and Part D prescribing totals; search by service code.',
    'CMS Medicare utilization and Part D',
  ],
  [
    'Which facilities are they connected to?',
    'Hospital pages with their affiliated clinicians, Medicare-enrolled hospitals, nursing homes, home health agencies, hospices, rural health clinics and health centers with their owners and managers, what a hospital reports about its staffing and finances, what a nursing home reports about its nurse hours, ratings and turnover, 340B covered entities and VA facilities.',
    'CMS Facility Affiliation, facility enrollment and All Owners files, hospital cost reports, Payroll Based Journal and Care Compare, HRSA 340B and health centers, VA Lighthouse',
  ],
  [
    'What is the area like?',
    'Population, income and age by county, metropolitan area wages and providers per 100,000 people next to the shortage designations.',
    'US Census ACS and CBSA delineation, BLS wages, HRSA',
  ],
  [
    'Where is the need?',
    'A national shortage map by county, with a jump to the providers practicing there, and shortage context on each profile.',
    'HRSA HPSA and MUA/P, US Census',
  ],
  [
    'Any industry relationships to disclose?',
    'Totals reported by drug and device makers, by category, shown neutrally.',
    'CMS Open Payments',
  ],
] as const

const CAPABILITIES = [
  [
    'Multi-dimensional search',
    'Name, NPI, organization, credential, specialty, state, city, ZIP, phone, license, graduation year, school, group, hospital, status and dates. Every search is a shareable link.',
  ],
  [
    'Distance and shortage filters',
    'Providers within 5 to 100 miles of any ZIP, in a county with a shortage designation, or performing a given service. Turn on "Include other practice locations" and state, city, ZIP and distance also match the other practice locations a provider lists in NPPES, and a distance search measures to the nearest one. It is off by default because it makes broad searches slower.',
  ],
  [
    'One page per provider',
    'Every source on one profile, each section labeled with its publisher and as-of date.',
  ],
  [
    'Downloadable PDF',
    'A clean, professional PDF of a provider’s record, ready to attach to a candidate or credentialing file.',
  ],
  [
    'Risk signals up front',
    'Exclusions, Medicare revocations and opt-outs, deactivated NPIs and board license status, at the top of the profile and as filters.',
  ],
  [
    'Hospital pages',
    'Each hospital lists the clinicians affiliated with it: a ready sourcing list for a client facility.',
  ],
  [
    'Equipment suppliers',
    'Search Medicare equipment suppliers by name, state and the kinds of equipment they carry (a separate lookup: the CMS file has no NPI).',
  ],
  [
    'Shortage map',
    'HRSA shortage and underserved designations by county, plus providers per 100,000 people by field, linked to the providers who practice there.',
  ],
  [
    'Medicare prices',
    'What Medicare\u2019s Physician Fee Schedule allows for a code in every payment locality and county, in an office or a facility, next to the previous year and beside a provider\u2019s most frequent services.',
  ],
  [
    'Open REST API',
    'Search, single and batch lookup (100 NPIs per call), NPI and name verification, facilities, shortage areas by county, Medicare fee schedule amounts, the data source catalog and data freshness.',
  ],
] as const

const NOT_COVERED = [
  'DEA registrations, board certifications, malpractice history and the NPDB, which are not public datasets.',
  'Work history, references and education verification.',
  'Insurance network participation and negotiated rates (planned, see below).',
]

const LIMITS = [
  'NPPES details are self-reported by providers and can be out of date.',
  'Other practice locations, additional organization names and electronic endpoints come from NPPES side files and are shown as published. Many providers list none, and endpoints are never tested.',
  'Exclusions are matched by exact NPI only, so “not flagged” is not proof of absence.',
  'Board license status covers Texas, California, Washington and Delaware today; other states show the NPPES license number.',
  'State Medicaid exclusion lists cover only the states named on the sources page; a state not listed there is not checked.',
  'Facility owners are the owners, officers and managers CMS lists for an enrollment. A role is not always an ownership stake, and owner addresses are not shown.',
  'Medicare reassignment, enrollment practice location, secondary specialty and additional NPI files are loaded from CMS but not shown on profiles yet.',
  'Medicare files cover Medicare only. Not being listed does not mean not enrolled.',
  'Shortage designations are matched at county level and are approximate.',
]

const ROADMAP = [
  [
    'Shortage-area map',
    true,
    'Shows where clinicians are most needed and who already practices there.',
  ],
  [
    'Market briefs and opportunity map',
    true,
    'Per specialty and area: clinicians per 100,000 people, years since graduation, new NPI registrations, demand and pay context, and county layers on the shortage map. Areas, never individuals.',
  ],
  [
    'Organization pages',
    true,
    'Clinicians who bill Medicare through an organization, by specialty and place. Billing is not employment.',
  ],
  [
    'Ownership explorer',
    true,
    'Which Medicare-enrolled facilities have private equity, holding company or REIT owners, as CMS publishes it. Organization owners only.',
  ],
  [
    'Staffing and finances',
    true,
    'Hospital cost report lines and nursing home nurse hours, contract labor and turnover, shown per facility and as a contract labor list.',
  ],
  [
    'Insurance network participation',
    false,
    'Which Medicare Advantage, Medicaid and Marketplace networks a clinician is already in, from the public directories plans must publish.',
  ],
  [
    'Negotiated rates',
    false,
    'Commercial contracts per provider, and rate benchmarks by service and region.',
  ],
  [
    'NIH research funding',
    false,
    'Identifies research-active, academic clinicians: a distinct recruiting segment.',
  ],
  ['More state license boards', false, 'Board-level license status beyond Texas, California, Washington and Delaware.'],
  [
    'Billing relationships',
    true,
    'Which organization a clinician bills through, from the Medicare reassignment file (shown on provider and organization pages as where a clinician bills Medicare, not who employs them).',
  ],
] as const

function num(value: string): number {
  const n = parseFloat(value)
  return Number.isFinite(n) && n > 0 ? n : 0
}

function fmt(n: number, digits = 0): string {
  return n.toLocaleString('en-US', { minimumFractionDigits: digits, maximumFractionDigits: digits })
}

function ImpactCalculator() {
  const [placements, setPlacements] = useState('3000')
  const [ratio, setRatio] = useState('4')
  const [before, setBefore] = useState('25')
  const [after, setAfter] = useState('5')
  const [rate, setRate] = useState('45')
  const candidates = num(placements) * num(ratio)
  const hours = (candidates * Math.max(0, num(before) - num(after))) / 60
  const inputs: [string, string, (v: string) => void, string][] = [
    ['Placements per year', placements, setPlacements, '100'],
    ['Candidates screened per placement', ratio, setRatio, '0.5'],
    ['Minutes of manual lookups per candidate today', before, setBefore, '1'],
    ['Minutes with NPI Data', after, setAfter, '1'],
    ['Loaded hourly cost of a coordinator (USD)', rate, setRate, '1'],
  ]
  return (
    <div className="doc-calc card">
      <div>
        {inputs.map(([label, value, set, step]) => (
          <div className="field" key={label}>
            <label>
              {label}
              <input
                type="number"
                min="0"
                step={step}
                value={value}
                onChange={(e) => set(e.target.value)}
              />
            </label>
          </div>
        ))}
      </div>
      <dl className="doc-calc-out" aria-live="polite">
        <div>
          <dd className="stat-value">{fmt(candidates)}</dd>
          <dt>candidates screened a year</dt>
        </div>
        <div>
          <dd className="stat-value">{fmt(hours)}</dd>
          <dt>coordinator hours saved a year</dt>
        </div>
        <div>
          <dd className="stat-value">{fmt(hours / 1800, 1)}</dd>
          <dt>full-time coordinators freed for credentialing work (1,800 hours each)</dt>
        </div>
        <div>
          <dd className="stat-value">${fmt(hours * num(rate))}</dd>
          <dt>direct labor value a year, before faster starts or placements saved</dt>
        </div>
      </dl>
    </div>
  )
}

export default function DocumentationPage() {
  const latest = useLatestImport()
  const sources = useImportSources()
  const rows = sourceRows(sources.data?.items)
  const total = latest.data?.totalProviders ?? 0
  useDocumentMeta(
    'Documentation: NPI data for recruiting and credentialing | NPI Data',
    'How a recruiting firm with its own credentialing department uses NPI Data to source, pre-screen, prepare files and monitor clinicians, and what the data can and cannot tell you.',
  )
  return (
    <div className="home documentation">
      <section className="hero" aria-labelledby="doc-title">
        <span className="eyebrow">
          <b>DOCS</b> For recruiting and credentialing teams
        </span>
        <h1 id="doc-title">
          One page per clinician, <span className="mint">ready to credential.</span>
        </h1>
        <p className="hero-sub">
          We join the national provider registry with nearly twenty federal and state datasets, keep
          them current on each publisher’s schedule, and serve the result as this site and an open
          API. Here is how that shortens the path from “interesting candidate” to “ready to
          credential” at a firm that places medical professionals at scale.
        </p>
        <p className="hero-links">
          <Link className="btn" to="/search">
            Try a search
          </Link>
        </p>
      </section>

      <section aria-label="Key figures">
        <div className="stats">
          <div className="stat">
            <span className="stat-value">
              {total > 0 ? `${(total / 1_000_000).toFixed(1)}M` : '9M+'}
            </span>
            <span className="stat-label">NPI records: every NPI CMS has issued</span>
          </div>
          <div className="stat">
            <span className="stat-value">{SOURCES.length}</span>
            <span className="stat-label">
              public sources behind the profiles and the shortage map
            </span>
          </div>
          <div className="stat">
            <span className="stat-value">Weekly</span>
            <span className="stat-label">registry refresh, full reload monthly</span>
          </div>
        </div>
      </section>

      <section aria-labelledby="doc-customer">
        <h2 id="doc-customer" className="section-title">
          Built for high-volume medical recruiting
        </h2>
        <p className="section-lead">
          Picture a national firm placing physicians, advanced practice providers, nurses and allied
          professionals into permanent and locum roles, with an in-house credentialing department
          that assembles each provider’s file before a facility grants privileges. Today that work
          has four costs.
        </p>
        <ul className="features">
          {PROBLEMS.map((p) => (
            <li key={p.title} className="feature">
              <Icon>{p.icon}</Icon>
              <h3>{p.title}</h3>
              <p>{p.text}</p>
            </li>
          ))}
        </ul>
      </section>

      <section aria-labelledby="doc-lifecycle">
        <h2 id="doc-lifecycle" className="section-title">
          Where it fits in a placement
        </h2>
        <p className="section-lead">
          The same data helps at five points, from the first search to clinicians already placed.
        </p>
        <ol className="features doc-steps">
          {STEPS.map((s, i) => (
            <li key={s.title} className="feature">
              <StepNumber n={i + 1} />
              <h3>{s.title}</h3>
              <p>{s.text}</p>
            </li>
          ))}
        </ol>
        <div className="prose table-scroll">
          <table>
            <thead>
              <tr>
                <th>Credentialing question</th>
                <th>What the site shows</th>
                <th>Source</th>
              </tr>
            </thead>
            <tbody>
              {QUESTIONS.map(([q, a, s]) => (
                <tr key={q}>
                  <td>
                    <strong>{q}</strong>
                  </td>
                  <td>{a}</td>
                  <td className="muted">{s}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>

      <section aria-labelledby="doc-capabilities">
        <h2 id="doc-capabilities" className="section-title">
          What it does today
        </h2>
        <p className="section-lead">
          Everything below is live. The site and API are public and need no login.
        </p>
        <ul className="features data-groups">
          {CAPABILITIES.map(([title, text]) => (
            <li key={title} className="feature">
              <h3>{title}</h3>
              <p>{text}</p>
            </li>
          ))}
        </ul>
      </section>

      <section aria-labelledby="doc-impact">
        <h2 id="doc-impact" className="section-title">
          An illustrative impact model
        </h2>
        <p className="section-lead">
          These figures are assumptions for discussion, not measured results. Change them to match
          your firm.
        </p>
        <ImpactCalculator />
        <p className="muted">
          The larger value is usually not the hours. One placement that falls through because an
          exclusion or a revoked Medicare enrollment is found after submittal can cost more than a
          year of lookups, and a few days off time to start on a locum assignment is revenue kept.
        </p>
      </section>

      <section className="callout doc-warn" aria-labelledby="doc-not">
        <div>
          <h2 id="doc-not">This is not primary source verification</h2>
          <p>
            NPI Data is not a credentials verification organization. Accreditation
            standards such as NCQA and The Joint Commission require verification at the primary
            source. The site helps a credentialing team decide where to spend that effort and
            pre-fills the file; the board, school and other primary sources remain the authority.
          </p>
        </div>
      </section>

      <section aria-labelledby="doc-limits">
        <h2 id="doc-limits" className="section-title">
          Limits worth knowing
        </h2>
        <ul className="features">
          <li className="feature">
            <h3>Known limits of the data</h3>
            <ul className="doc-list">
              {LIMITS.map((l) => (
                <li key={l}>{l}</li>
              ))}
            </ul>
          </li>
          <li className="feature">
            <h3>Not covered today</h3>
            <ul className="doc-list">
              {NOT_COVERED.map((l) => (
                <li key={l}>{l}</li>
              ))}
            </ul>
          </li>
        </ul>
      </section>

      <section aria-labelledby="doc-sources">
        <h2 id="doc-sources" className="section-title">
          Sources and freshness
        </h2>
        <p className="section-lead">
          The registry is the spine; every other source joins to it by NPI, except state licenses,
          which join by state and license number. Each source is replaced as a whole snapshot, so a
          bad file can never leave a provider with half an old record and half a new one.
        </p>
        <div className="prose table-scroll bordered">
          <table>
            <thead>
              <tr>
                <th>Source</th>
                <th>Publisher</th>
                <th>Refreshed</th>
                <th>As of</th>
                <th>Coverage</th>
              </tr>
            </thead>
            <tbody>
              {rows.map((r) => (
                <tr key={r.kind}>
                  <td>
                    <strong>{r.name}</strong>
                  </td>
                  <td>{r.publisher}</td>
                  <td>{r.cadence}</td>
                  <td>{r.loaded ? formatDate(r.asOf) : 'Not loaded'}</td>
                  <td className="muted">{r.coverage}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <p className="muted">
          More on how each source is matched is on the <Link to="/about#sources">About page</Link>.
        </p>
      </section>

      <section aria-labelledby="doc-adopt">
        <h2 id="doc-adopt" className="section-title">
          How a firm would use it
        </h2>
        <ul className="features">
          <li className="feature">
            <span className="badge badge-active">Day one</span>
            <h3>The website</h3>
            <p>
              Recruiters and coordinators search, open a profile, download the PDF and attach it to
              the candidate record.
            </p>
          </li>
          <li className="feature">
            <span className="badge badge-violet">Weeks</span>
            <h3>ATS and credentialing system</h3>
            <p>
              Call the API when a candidate is added: verify the NPI against the last name, pull the
              profile, pre-fill the file and flag anything that needs a human look.
            </p>
          </li>
          <li className="feature">
            <span className="badge badge-amber">Ongoing</span>
            <h3>Roster monitoring</h3>
            <p>
              A scheduled job sends the roster to the change feed (up to 5,000 NPIs per call) and
              acts on what changed since its last cursor: deactivations, exclusions, revocations,
              name and address changes. The batch endpoint, 100 NPIs per call, re-reads full records.
            </p>
          </li>
        </ul>
      </section>

      <section aria-labelledby="doc-roadmap">
        <h2 id="doc-roadmap" className="section-title">
          Roadmap
        </h2>
        <div className="prose table-scroll">
          <table>
            <thead>
              <tr>
                <th>Item</th>
                <th>Status</th>
                <th>Why it matters to recruiting</th>
              </tr>
            </thead>
            <tbody>
              {ROADMAP.map(([item, live, why]) => (
                <tr key={item}>
                  <td>
                    <strong>{item}</strong>
                  </td>
                  <td>
                    {live ? (
                      <span className="badge badge-active">Live</span>
                    ) : (
                      <span className="badge badge-amber">Planned</span>
                    )}
                  </td>
                  <td>{why}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>

      <section className="api-band" aria-labelledby="doc-api">
        <div>
          <h2 id="doc-api">Plug it into your own systems.</h2>
          <p>
            Every search on this site is a free REST API, documented in Swagger. A 60-day pilot with
            one credentialing team, measuring minutes per candidate, issues caught before submittal
            and time to start, is the quickest way to see the effect.
          </p>
          <ExternalLink className="btn btn-mint" href="/api/swagger">
            Explore the API
          </ExternalLink>
        </div>
        <pre className="code" aria-label="Example requests">
          <code>{`GET  /api/v1/provider/{npi}\nGET  /api/v1/provider/batch?npiFilter=...&npiFilter=...\nPOST /api/v1/provider/verify\nPOST /api/v1/provider/changes/query\nGET  /api/v1/provider/changes?afterSequence=...\nGET  /api/v1/provider/{npi}/history\nGET  /api/v1/provider/export?lastName=...   (CSV, first 10,000 rows)\nGET  /api/v1/provider?licenseStateCode=TX&taxonomyFilter=...`}</code>
        </pre>
      </section>
    </div>
  )
}
