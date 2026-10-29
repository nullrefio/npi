import { useState } from 'react'
import type { CSSProperties, ReactNode } from 'react'
import { Link, useParams } from 'react-router-dom'
import { ExclusionBanner } from '../components/ExclusionBanner'
import { RecordHistory } from '../components/RecordHistory'
import { SourceNote } from '../components/SourceNote'
import { StatusBadge } from '../components/StatusBadge'
import { ProviderSkeleton } from '../components/Skeleton'
import { ApiError } from '../lib/api'
import type { Provider } from '../lib/api'
import { toneStyle } from '../lib/display'
import { formatName, mapLink, nppesUrl } from '../lib/format'
import { useFeatures, useLatestImport, useProvider, useProviderHistory } from '../lib/queries'
import { searchLink } from '../lib/home'
import { structuredDataScript } from '../lib/structuredData'
import { providerView } from '../lib/providerView'
import type { AddressView, GroupView, MedicareBillingView, ProviderView, Row } from '../lib/providerView'
import { useDocumentMeta } from '../lib/useDocumentMeta'

function Panel({
  title,
  color,
  className,
  children,
}: {
  title: string
  color: string
  className?: string
  children: ReactNode
}) {
  return (
    <section
      className={className ? `panel ${className}` : 'panel'}
      style={{ '--sec': color } as CSSProperties}
    >
      <h2>
        <span className="dot" aria-hidden="true" />
        {title}
      </h2>
      {children}
    </section>
  )
}

function Rows({ rows }: { rows: Row[] }) {
  return (
    <dl>
      {rows.map((r) => (
        <div key={r.label} className="kv">
          <dt>{r.label}</dt>
          <dd>{r.value}</dd>
        </div>
      ))}
    </dl>
  )
}

/** Shown where a street address is withheld at the provider's request (plan W-D9). */
export const WITHHELD_NOTE = 'Street address withheld at the provider’s request.'

function Location({ view, empty }: { view: AddressView; empty: string }) {
  if (view.lines.length === 0 && !view.phone && !view.withheld) return <p className="muted">{empty}</p>
  return (
    <>
      {view.lines.length > 0 ? (
        <address className="address">
          {view.lines.map((l) => (
            <div key={l}>{l}</div>
          ))}
        </address>
      ) : null}
      {view.phone ? (
        <dl style={{ marginTop: '0.6rem' }}>
          <div className="kv kv-inline">
            <dt>Phone</dt>
            <dd>
              <a href={`tel:${view.phone.replace(/\D/g, '')}`}>{view.phone}</a>
            </dd>
          </div>
        </dl>
      ) : null}
      {view.withheld ? (
        <p className="muted" style={{ margin: '0.6rem 0 0' }}>
          {WITHHELD_NOTE} <Link to="/removal">Why?</Link>
        </p>
      ) : null}
      {view.lines.length > 0 && !view.withheld ? (
        <p style={{ margin: '0.7rem 0 0', textAlign: 'right' }}>
          <a href={mapLink(view.lines)} target="_blank" rel="noreferrer">
            View on map
          </a>
        </p>
      ) : null}
    </>
  )
}

function Group({ g }: { g: GroupView }) {
  return (
    <li className="affil">
      <strong>{g.to ? <Link to={g.to}>{g.name}</Link> : g.name}</strong>
      {g.members ? <span className="muted"> · {g.members}</span> : null}
      {g.lines.length > 0 ? (
        <address className="address">
          {g.lines.map((l) => (
            <div key={l}>{l}</div>
          ))}
        </address>
      ) : null}
      {g.phone ? (
        <div>
          <a href={`tel:${g.phone.replace(/\D/g, '')}`}>{g.phone}</a>
        </div>
      ) : null}
      {g.assignment ? <span className="badge badge-sky">{g.assignment}</span> : null}
    </li>
  )
}

function Detail({ p }: { p: Provider }) {
  const view = providerView(p)
  const latest = useLatestImport()
  const features = useFeatures()
  const history = useProviderHistory(p.npi)
  const [busy, setBusy] = useState(false)
  const [pdfError, setPdfError] = useState('')
  const dataAsOf = latest.data?.finishedTimestamp ?? latest.data?.startedTimestamp ?? ''
  const description = `${view.name}${view.specialty ? `, ${view.specialty}` : ''}. NPI ${p.npi}.`
  useDocumentMeta(`${view.name || p.npi} (NPI ${p.npi}) | NPI Data`, description)

  const downloadPdf = async () => {
    setBusy(true)
    setPdfError('')
    try {
      // Loaded on demand: the PDF library is large and most visitors never ask for the PDF.
      const { downloadProviderPdf } = await import('../lib/providerPdf')
      await downloadProviderPdf(p, { dataAsOf })
    } catch {
      setPdfError('Could not build the PDF. Please try again.')
    } finally {
      setBusy(false)
    }
  }

  const city = p.practiceCity ? formatName(p.practiceCity) : ''
  const related = [
    p.practiceState && p.practiceCity
      ? {
          label: `More providers in ${city}, ${p.practiceState}`,
          to: searchLink({ stateFilter: [p.practiceState], city: p.practiceCity }),
        }
      : null,
    p.primaryTaxonomyCode && p.practiceState
      ? {
          label: `${view.specialty || 'Same specialty'} in ${p.practiceState}`,
          to: searchLink({
            stateFilter: [p.practiceState],
            taxonomyFilter: [p.primaryTaxonomyCode],
          }),
        }
      : null,
    p.practicePostalCode
      ? {
          label: `Providers near ${p.practicePostalCode.slice(0, 5)}`,
          to: searchLink({ postalCode: p.practicePostalCode.slice(0, 5) }),
        }
      : null,
  ].filter((r): r is { label: string; to: string } => r !== null)

  return (
    <article>
      <script
        type="application/ld+json"
        dangerouslySetInnerHTML={{ __html: structuredDataScript(p) }}
      />
      <p className="crumbs">
        <Link to="/search">← Back to search</Link>
      </p>

      {features.data?.exclusionBanner ? <ExclusionBanner exclusions={view.currentExclusions} samExclusions={view.currentSamExclusions} stateExclusions={view.currentStateMedicaidExclusions} /> : null}

      <header className="profile-hero" style={toneStyle(p.npi)}>
        <div className="profile-head">
          <span className="avatar avatar-lg" aria-hidden="true">
            {view.initials}
          </span>
          <div className="profile-id">
            <span className="kicker">
              {view.isOrg ? 'Healthcare organization' : 'Healthcare provider'}
            </span>
            <h1>
              {view.name || p.npi}
              {view.credential ? <span className="cred">, {view.credential}</span> : null}
            </h1>
            <div className="profile-tags">
              <StatusBadge
                isActive={p.isActive}
                isExcluded={view.currentExclusions.length > 0}
                date={view.statusNote.replace('Deactivated ', '')}
              />
              <span className="badge badge-violet">
                {view.isOrg ? 'Organization' : 'Individual'}
              </span>
              {view.clinicianBadges.map((b) => (
                <span key={b} className="badge badge-active">
                  {b}
                </span>
              ))}
              {view.licensedStates.map((s) => (
                <span key={s} className="badge badge-sky">
                  Licensed in {s}
                </span>
              ))}
            </div>
            {view.specialty ? <p className="profile-specialty">{view.specialty}</p> : null}
            <p className="npi-big" style={{ margin: '0.4rem 0 0' }}>
              NPI <strong>{p.npi}</strong>
            </p>
          </div>
        </div>

        <div className="profile-actions">
          <button
            type="button"
            className="btn btn-mint"
            onClick={() => void downloadPdf()}
            disabled={busy}
          >
            {busy ? 'Building PDF…' : 'Download PDF'}
          </button>
          <button
            type="button"
            className="btn btn-quiet"
            onClick={() => void navigator.clipboard?.writeText(p.npi)}
          >
            Copy NPI
          </button>
          <a className="btn btn-quiet" href={nppesUrl(p.npi)} target="_blank" rel="noreferrer">
            View in CMS NPPES
          </a>
          <a
            className="btn btn-quiet"
            href={`/api/v1/provider/${p.npi}`}
            target="_blank"
            rel="noreferrer"
          >
            JSON
          </a>
        </div>
        {pdfError ? (
          <p className="field-error" role="alert">
            {pdfError}
          </p>
        ) : null}

        <div className="facts">
          {view.facts.map((f, i) => (
            <div
              key={f.label}
              className="fact"
              style={
                {
                  '--tone': [
                    'var(--color-violet)',
                    'var(--color-accent)',
                    'var(--color-amber)',
                    'var(--color-pink)',
                  ][i % 4],
                } as CSSProperties
              }
            >
              <span className="fact-value">
                {f.value}
                {f.unit ? <small> {f.unit}</small> : null}
              </span>
              <span className="fact-label">{f.label}</span>
            </div>
          ))}
        </div>
      </header>

      <div className="detail-layout">
        <aside className="detail-aside">
          <Panel
            title={view.isOrg ? 'Organization details' : 'Identity'}
            color="var(--color-violet)"
          >
            <Rows rows={view.identity} />
          </Panel>
        </aside>

        <div className="detail-grid">
          <Panel title="Practice location" color="var(--color-accent)">
            <Location view={view.practice} empty="No practice location on file." />
          </Panel>
          <Panel title="Mailing address" color="var(--color-amber)">
            <Location view={view.mailing} empty="No mailing address on file." />
          </Panel>
          {view.otherNames.length > 0 ? (
            <Panel title="Other names" color="var(--color-pink)">
              <Rows rows={view.otherNames} />
            </Panel>
          ) : null}
          {view.secondaryLocations.length > 0 ? (
            <Panel title="Other practice locations" color="var(--color-accent)" className="span-2">
              <ul className="plain-list">
                {view.secondaryLocations.map((l) => (
                  <li key={l.key}>
                    <Location
                      view={{ lines: l.lines, phone: l.phone, withheld: l.withheld }}
                      empty="No address on file."
                    />
                  </li>
                ))}
              </ul>
              <SourceNote kind="NppesPracticeLocation" label="NPPES Practice Location Reference File" />
            </Panel>
          ) : null}
          {view.endpoints.length > 0 ? (
            <Panel title="Electronic contact" color="var(--color-sky)" className="span-2">
              <p className="muted">
                Endpoints the provider published in NPPES, shown as written. They are not checked or
                tested here.
              </p>
              <ul className="plain-list">
                {view.endpoints.map((e) => (
                  <li key={e.key}>
                    <strong>{e.typeLabel}:</strong> <span className="mono">{e.value}</span>
                    {e.details.length > 0 ? <small> ({e.details.join('; ')})</small> : null}
                  </li>
                ))}
              </ul>
              <SourceNote kind="NppesEndpoint" label="NPPES Endpoint Reference File" />
            </Panel>
          ) : null}
          {view.official.length > 0 ? (
            <Panel title="Authorized official" color="var(--color-pink)">
              <Rows rows={view.official} />
            </Panel>
          ) : null}
          <Panel title="Registry history" color="var(--color-sky)" className="span-2">
            {view.timeline.length > 0 ? (
              <ol className="timeline">
                {view.timeline.map((e) => (
                  <li
                    key={e.label}
                    style={
                      {
                        '--tone':
                          e.label === 'Deactivated'
                            ? 'var(--color-danger)'
                            : e.label === 'Reactivated'
                              ? 'var(--color-accent)'
                              : 'var(--color-sky)',
                      } as CSSProperties
                    }
                  >
                    <strong>
                      {e.label}: {e.date}
                    </strong>
                    <span>{e.note}</span>
                  </li>
                ))}
              </ol>
            ) : (
              <p className="muted">No dates on file.</p>
            )}
          </Panel>

          {!view.isOrg ? (
            <Panel title="Training and experience" color="var(--color-violet)" className="span-2">
              {view.training.length > 0 ? (
                <Rows rows={view.training} />
              ) : (
                <p className="muted">
                  {view.trainingFound
                    ? 'CMS lists no training details for this clinician.'
                    : 'CMS has no clinician record for this NPI, so no training details are shown.'}
                </p>
              )}
              <SourceNote kind="CmsClinicians" label="CMS Doctors and Clinicians" />
            </Panel>
          ) : null}

          {!view.isOrg ? (
            <Panel title="Where they practice" color="var(--color-accent)" className="span-2">
              {view.groups.length > 0 ? (
                <>
                  <h3 className="affil-head">Group practices</h3>
                  <ul className="affil-list">
                    {view.groups.map((g) => (
                      <Group key={g.key} g={g} />
                    ))}
                  </ul>
                  <SourceNote kind="CmsClinicians" label="CMS Doctors and Clinicians" />
                </>
              ) : null}
              {view.facilities.length > 0 ? (
                <>
                  <h3 className="affil-head">Hospitals and facilities</h3>
                  <ul className="affil-list">
                    {view.facilities.map((f) => (
                      <li key={f.key} className="affil">
                        <strong>
                          <Link to={f.to}>{f.name}</Link>
                        </strong>
                        {f.typeLabel ? <span className="muted"> · {f.typeLabel}</span> : null}
                        {f.place ? <div>{f.place}</div> : null}
                      </li>
                    ))}
                  </ul>
                  <SourceNote kind="CmsFacilityAffiliation" label="CMS Facility Affiliation" />
                </>
              ) : null}
              {view.groups.length === 0 && view.facilities.length === 0 ? (
                <p className="muted">
                  CMS lists no group practice or hospital affiliation for this NPI.
                </p>
              ) : null}
            </Panel>
          ) : null}

          <Panel
            title={`Specialties and licenses (${view.taxonomies.length})`}
            color="var(--color-primary)"
            className="span-2"
          >
            {view.taxonomies.length > 0 ? (
              <div className="taxonomy-grid">
                {view.taxonomies.map((t) => (
                  <section
                    key={t.key}
                    className={t.isPrimary ? 'taxon is-primary' : 'taxon'}
                    style={toneStyle(t.code)}
                    aria-label={t.name}
                  >
                    <span className="code">{t.code}</span>{' '}
                    {t.isPrimary ? (
                      <span className="badge badge-active">Primary</span>
                    ) : (
                      <span className="badge badge-violet">Slot {t.slot}</span>
                    )}
                    <h3>{t.name}</h3>
                    {t.grouping || t.classification || t.specialization ? (
                      <p className="taxon-path">
                        {[t.grouping, t.classification, t.specialization]
                          .filter(Boolean)
                          .join(' › ')}
                      </p>
                    ) : null}
                    <div className="taxon-license">
                      {t.licenseNumber ? (
                        <>
                          <span className="muted">License</span>
                          <span className="lic-state">{t.licenseState}</span>
                          <span>{t.licenseNumber}</span>
                        </>
                      ) : (
                        <span className="muted">No license number on file</span>
                      )}
                    </div>
                    {t.board ? (
                      <div className="taxon-board">
                        <p>{t.board.summary}</p>
                        {t.board.hasDiscipline ? (
                          <p>
                            The board&rsquo;s file lists a public disciplinary action
                            {t.board.disciplineText ? `: ${t.board.disciplineText}` : '.'}{' '}
                            <a href={t.board.boardUrl} target="_blank" rel="noreferrer">
                              See the board&rsquo;s own record
                            </a>
                          </p>
                        ) : null}
                        <SourceNote kind={t.board.kind} label={t.board.label} />
                      </div>
                    ) : null}
                  </section>
                ))}
              </div>
            ) : (
              <p className="muted">No specialties on file.</p>
            )}
          </Panel>

          {features.data?.recruiterSignals && view.signals.length > 0 ? (
            <Panel title="Licenses and billing" color="var(--color-sky)" className="span-2">
              <ul className="plain-list">
                {view.signals.map((l) => (
                  <li key={l}>{l}</li>
                ))}
              </ul>
              <p className="muted fine">
                Counted from state board files and CMS Medicare reassignments. A file that does not list this provider
                says nothing about them.
              </p>
            </Panel>
          ) : null}

          <Panel title="Medicare" color="var(--color-accent)" className="span-2">
            {view.medicare.found ? (
              <>
                {view.medicare.lines.length > 0 ? (
                  <ul className="plain-list">
                    {view.medicare.lines.map((l) => (
                      <li key={l}>{l}</li>
                    ))}
                  </ul>
                ) : null}
                {view.medicare.revocations.length > 0 ? (
                  <ul className="plain-list">
                    {view.medicare.revocations.map((l) => (
                      <li key={l}>{l}</li>
                    ))}
                  </ul>
                ) : null}
                {view.medicare.sources.map((kind) => (
                  <SourceNote key={kind} kind={kind} label={MEDICARE_SOURCE_LABELS[kind] ?? kind} />
                ))}
                <MedicareBilling billing={view.medicare.billing} />
              </>
            ) : (
              <p className="muted">
                No Medicare enrollment data. The CMS files do not list this NPI, which does not mean
                the provider is not enrolled.
              </p>
            )}
          </Panel>
          <Panel
            title={`Practice activity (Medicare${view.activity.year ? `, ${view.activity.year}` : ''})`}
            color="var(--color-pink)"
            className="span-2"
          >
            {view.activity.found ? (
              <>
                {view.activity.rows.length > 0 ? <Rows rows={view.activity.rows} /> : null}
                {view.activity.topServices.length > 0 ? (
                  <>
                    <h3 className="affil-head">
                      Most frequent services
                      {view.activity.year ? '' : ` (${view.activity.topServicesYear})`}
                    </h3>
                    <table className="top-services cards-sm">
                      <thead>
                        <tr>
                          <th scope="col">#</th>
                          <th scope="col">Code</th>
                          <th scope="col">Service</th>
                          <th scope="col">Services</th>
                          <th scope="col">Patients</th>
                          <th scope="col">Medicare allows</th>
                        </tr>
                      </thead>
                      <tbody>
                        {view.activity.topServices.map((s) => (
                          <tr key={s.key}>
                            <td data-label="Rank">{s.rank}</td>
                            <td data-label="Code">
                              <Link to={s.to} title="Providers with this among their top services">
                                {s.code}
                              </Link>
                            </td>
                            <td data-label="Service" className="svc-desc">
                              {s.description}
                            </td>
                            <td data-label="Services">{s.services}</td>
                            <td data-label="Patients">{s.patients}</td>
                            <td data-label="Medicare allows">
                              {s.rate ? (
                                <Link
                                  to={s.priceTo}
                                  title={`${s.rate.locality} locality, ${s.rate.year}: office ${s.rate.office}, facility ${s.rate.facility}`}
                                >
                                  {s.rate.office} office
                                  <br />
                                  {s.rate.facility} facility
                                </Link>
                              ) : (
                                <span className="muted">Not priced</span>
                              )}
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </>
                ) : null}
                <p className="muted fine">
                  Medicare fee-for-service only. CMS hides counts under 11. This is not a measure of
                  quality.
                  {view.activity.topServices.some((s) => s.rate)
                    ? ' “Medicare allows” is the fee schedule amount in the Medicare locality of the practice ZIP code, for an office or a facility; it is not what this provider charges or is paid.'
                    : ''}
                </p>
                {view.activity.sources.map((kind) => (
                  <SourceNote key={kind} kind={kind} label={PRACTICE_SOURCE_LABELS[kind] ?? kind} />
                ))}
              </>
            ) : (
              <p className="muted">
                No Medicare practice activity data. The CMS files do not list this NPI.
              </p>
            )}
          </Panel>
          {view.shortage.found ? (
            <Panel
              title="Health professional shortage areas"
              color="var(--color-sky)"
              className="span-2"
            >
              <ul className="plain-list">
                {view.shortage.items.map((item) => (
                  <li key={item.key}>
                    {item.headline}
                    <ul className="plain-list muted fine">
                      {item.details.map((d) => (
                        <li key={d}>{d}</li>
                      ))}
                    </ul>
                  </li>
                ))}
              </ul>
              <p className="muted fine">
                The county comes from the practice ZIP code. Many designations cover only part of a
                county, so this does not say the practice is inside a shortage area.
              </p>
              <SourceNote kind="HrsaHpsa" label="HRSA Health Professional Shortage Areas" />
            </Panel>
          ) : null}

          {view.area.found ? (
            <Panel title="Area context" color="var(--color-sky)" className="span-2">
              <p>
                The county around this practice: <strong>{view.area.countyName}</strong>.
              </p>
              <ul className="plain-list">
                {view.area.population ? <li>Population: {view.area.population}</li> : null}
                {view.area.supply ? <li>{view.area.supply}</li> : null}
                {view.area.wage ? <li>{view.area.wage}</li> : null}
                {view.area.va ? (
                  <li>
                    {view.area.va} (<Link to="/va-facility">VA facility lookup</Link>)
                  </li>
                ) : null}
                {view.area.healthCenters ? <li>{view.area.healthCenters}</li> : null}
                {view.area.underservedHeadline ? (
                  <li>
                    {view.area.underservedHeadline}
                    <ul className="plain-list muted fine">
                      {view.area.underserved.map((d) => (
                        <li key={d}>{d}</li>
                      ))}
                    </ul>
                  </li>
                ) : null}
              </ul>
              <p className="muted fine">
                This describes the place, not the provider. The county comes from the practice ZIP
                code, and the provider count is registry entries by practice address, not working
                clinicians.
              </p>
              <p>
                <Link to={view.area.mapPath}>See on the shortage map</Link>
              </p>
              <SourceNote kind="CensusAcs" label="Census Bureau American Community Survey" />
              {view.area.wage ? (
                <SourceNote kind="BlsOews" label="BLS Occupational Employment and Wage Statistics" />
              ) : null}
              {view.area.va ? <SourceNote kind="VaFacilities" label="VA Lighthouse Facilities API" /> : null}
              {view.area.underservedHeadline ? (
                <SourceNote kind="HrsaMuaP" label="HRSA Medically Underserved Areas and Populations" />
              ) : null}
              {view.area.healthCenters ? (
                <SourceNote kind="HrsaHealthCenterSites" label="HRSA Health Center Service Delivery and Look-Alike Sites" />
              ) : null}
            </Panel>
          ) : null}

          <RecordHistory items={history.data?.items ?? []} />

          {related.length > 0 ? (
            <Panel title="Explore related" color="var(--color-amber)" className="span-2">
              <div className="related">
                {related.map((r) => (
                  <Link key={r.to} className="chip" to={r.to}>
                    {r.label}
                  </Link>
                ))}
              </div>
            </Panel>
          ) : null}

          {view.payments.found ? (
            <details className="panel span-2 payments" style={{ '--sec': 'var(--color-amber)' } as CSSProperties}>
              <summary>
                Industry payments{view.payments.year ? ` (${view.payments.year})` : ''}
              </summary>
              <p className="muted fine">
                Open Payments is a CMS program that requires drug and device companies to report
                payments to clinicians. Reporting is required by law, and a payment is not evidence
                of wrongdoing. These are totals only: the program&rsquo;s own site lists each
                payment, its payer and its purpose.
              </p>
              <Rows rows={view.payments.rows} />
              <p className="muted fine">
                <a href="https://openpaymentsdata.cms.gov/" target="_blank" rel="noreferrer">
                  Search Open Payments for this provider
                </a>
              </p>
              <SourceNote kind="CmsOpenPayments" label="CMS Open Payments" />
            </details>
          ) : null}
          {view.mips.found ? (
            <details className="panel span-2 payments" style={{ '--sec': 'var(--color-sky)' } as CSSProperties}>
              <summary>Medicare quality program (MIPS{view.mips.year ? `, ${view.mips.year}` : ''})</summary>
              <p className="muted fine">
                MIPS is the Medicare program that scores clinicians on quality, cost, improvement
                activities and interoperability. Many clinicians are exempt or report as a group, and
                a score is not a full measure of the quality of care.
              </p>
              <Rows rows={view.mips.rows} />
              <p className="muted fine">
                <a href="https://www.medicare.gov/care-compare/" target="_blank" rel="noreferrer">
                  Look this clinician up on Care Compare
                </a>
              </p>
              <SourceNote kind="CmsMipsClinician" label="CMS Clinician Public Reporting: Overall MIPS Performance" />
            </details>
          ) : null}
        </div>
      </div>

      <footer className="page-sources">
        <h2>Sources for this page</h2>
        <SourceNote kind="NppesFull" label="CMS NPPES registry" />
        {pageSources(view).map((src) => (
          <SourceNote key={src.kind} kind={src.kind} label={src.label} />
        ))}
        <p className="muted fine">
          This is a lookup, not a credential verification service. A section that is missing means
          the source has no record for this provider, which says nothing either way.
        </p>
      </footer>
    </article>
  )
}

/** Every source that contributed a section to this page, once each, in the order the sections appear. */
function pageSources(view: ProviderView): { kind: string; label: string }[] {
  const out: { kind: string; label: string }[] = []
  const add = (kind: string, label: string) => {
    if (!out.some((x) => x.kind === kind)) out.push({ kind, label })
  }
  if (view.trainingFound || view.groups.length > 0 || view.facilities.length > 0)
    add('CmsClinicians', 'CMS Doctors and Clinicians')
  if (view.facilities.length > 0) add('CmsFacilityAffiliation', 'CMS Facility Affiliation')
  for (const t of view.taxonomies) if (t.board) add(t.board.kind, t.board.label)
  for (const kind of view.medicare.sources) add(kind, MEDICARE_SOURCE_LABELS[kind] ?? kind)
  for (const kind of view.medicare.billing.sources) add(kind, MEDICARE_SOURCE_LABELS[kind] ?? kind)
  for (const kind of view.activity.sources) add(kind, PRACTICE_SOURCE_LABELS[kind] ?? kind)
  if (view.currentExclusions.length > 0)
    add('OigLeie', 'HHS-OIG List of Excluded Individuals/Entities')
  if (view.currentSamExclusions.length > 0) add('GsaSamExclusions', 'SAM.gov Exclusions public extract')
  if (view.currentStateMedicaidExclusions.length > 0) add('StateMedicaidExclusion', 'State Medicaid exclusion lists')
  if (view.shortage.found) add('HrsaHpsa', 'HRSA Health Professional Shortage Areas')
  if (view.area.found) {
    add('CensusAcs', 'Census Bureau American Community Survey')
    if (view.area.wage) add('BlsOews', 'BLS Occupational Employment and Wage Statistics')
    if (view.area.va) add('VaFacilities', 'VA Lighthouse Facilities API')
    if (view.area.underservedHeadline) add('HrsaMuaP', 'HRSA Medically Underserved Areas and Populations')
    if (view.area.healthCenters)
      add('HrsaHealthCenterSites', 'HRSA Health Center Service Delivery and Look-Alike Sites')
  }
  if (view.payments.found) add('CmsOpenPayments', 'CMS Open Payments')
  if (view.mips.found) add('CmsMipsClinician', 'CMS Clinician Public Reporting: Overall MIPS Performance')
  return out
}

const PRACTICE_SOURCE_LABELS: Record<string, string> = {
  CmsUtilizationByProvider: 'CMS Medicare Physician & Other Practitioners: by Provider',
  CmsUtilizationByService: 'CMS Medicare Physician & Other Practitioners: by Provider and Service',
  CmsPartDByProvider: 'CMS Medicare Part D Prescribers: by Provider',
  CmsPhysicianFeeSchedule: 'CMS Medicare Physician Fee Schedule',
}

const MEDICARE_SOURCE_LABELS: Record<string, string> = {
  CmsPublicEnrollment: 'CMS Medicare Public Provider Enrollment',
  CmsOrderReferring: 'CMS Order and Referring',
  CmsOptOut: 'CMS Opt-Out Affidavits',
  CmsOtpProviders: 'CMS Opioid Treatment Program Providers',
  CmsRevoked: 'CMS revoked Medicare providers',
  CmsPendingPhysician: 'CMS Pending Initial Logging and Tracking: Physicians',
  CmsPendingNonPhysician: 'CMS Pending Initial Logging and Tracking: Non-Physicians',
  CmsRevalidationDue: 'CMS Revalidation Due Date List',
  CmsPpefReassignment: 'CMS Medicare PPEF: Reassignment',
  CmsPpefSecondarySpecialty: 'CMS Medicare PPEF: Secondary Specialty',
  CmsPpefPracticeLocation: 'CMS Medicare PPEF: Practice Location',
}

/** "Medicare billing": who the provider bills Medicare through, Medicare specialties and enrollment locations. */
function MedicareBilling({ billing }: { billing: MedicareBillingView }) {
  if (billing.rows.length === 0) return null
  return (
    <section aria-label="Medicare billing">
      <h3>Medicare billing</h3>
      <dl className="plain-list">
        {billing.billsThrough.length > 0 ? (
          <>
            <dt>Bills Medicare through</dt>
            <dd>
              {billing.billsThrough.map((b, i) => (
                <span key={`${b.npi}-${b.state}`}>
                  {i > 0 ? '; ' : ''}
                  <Link to={b.to}>{b.name}</Link>
                  {b.state ? ` (${b.state})` : ''}
                </span>
              ))}
              <span className="muted">
                {' '}
                Medicare billing is reassigned to the organization; this does not say the provider is employed by it.
              </span>
            </dd>
          </>
        ) : null}
        {billing.specialties.length > 0 ? (
          <>
            <dt>Medicare specialties</dt>
            <dd>
              {billing.specialties.map((s, i) => (
                <span key={s.code} title={s.nucc || undefined}>
                  {i > 0 ? '; ' : ''}
                  {s.label}
                  {s.primary ? ' (primary)' : ''}
                </span>
              ))}
            </dd>
          </>
        ) : null}
        {billing.locations.length > 0 ? (
          <>
            <dt>Enrollment locations</dt>
            <dd>{billing.locations.join('; ')}</dd>
          </>
        ) : null}
      </dl>
      {billing.sources.map((kind) => (
        <SourceNote key={kind} kind={kind} label={MEDICARE_SOURCE_LABELS[kind] ?? kind} />
      ))}
    </section>
  )
}

export default function ProviderPage() {
  const { npi = '' } = useParams()
  const valid = /^\d{10}$/.test(npi)
  const query = useProvider(valid ? npi : '')
  useDocumentMeta(valid ? `NPI ${npi} | NPI Data` : 'Invalid NPI | NPI Data')

  if (!valid) {
    return (
      <section className="card" role="alert">
        <h1>Invalid NPI</h1>
        <p>
          An NPI is exactly 10 digits. <Link to="/search">Search by name instead</Link>.
        </p>
      </section>
    )
  }
  if (query.isPending) return <ProviderSkeleton />
  if (query.error) {
    const e = query.error instanceof ApiError ? query.error : null
    return (
      <section className="card" role="alert">
        <h1>{e?.status === 404 ? 'No provider with that NPI' : 'Could not load this provider'}</h1>
        <p>
          {e?.status === 404
            ? `NPI ${npi} is not in the registry data.`
            : (e?.message ?? 'Please try again.')}
        </p>
        <p>
          <Link to="/search">Search providers</Link>
        </p>
      </section>
    )
  }
  return <Detail p={query.data} />
}
