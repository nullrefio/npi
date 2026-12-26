import { Link } from 'react-router-dom'
import { formatDate } from '../lib/format'
import { useHealth, useImportSources, useLatestImport, useStateExclusionCoverage } from '../lib/queries'
import { sourceRows } from '../lib/sources'
import { useDocumentMeta } from '../lib/useDocumentMeta'

export default function AboutPage() {
  const latest = useLatestImport()
  const finished = latest.data?.finishedTimestamp ?? latest.data?.startedTimestamp
  const sources = useImportSources()
  const health = useHealth()
  const rows = sourceRows(sources.data?.items, health.data?.sources)
  useDocumentMeta(
    'What is an NPI? About this data | NPI Data',
    'What a National Provider Identifier is, what is in a record, where the data comes from and how fresh it is.',
  )
  return (
    <article className="prose">
      <h1>What is an NPI?</h1>
      <p>
        A National Provider Identifier (NPI) is a unique 10-digit number that identifies a U.S.
        healthcare provider. It is issued free by the Centers for Medicare &amp; Medicaid Services
        (CMS) through the National Plan and Provider Enumeration System (NPPES). It was created under
        HIPAA so that doctors, hospitals, insurers and software all refer to a provider by the same
        number on claims, referrals and prescriptions.
      </p>

      <p>
        What this data is, and is not: <Link to="/data-disclaimer">data disclaimer</Link>,{' '}
        <Link to="/terms">terms of use</Link>, <Link to="/privacy">privacy</Link> and{' '}
        <Link to="/removal">corrections and removal</Link>.
      </p>

      <h2>Who has one?</h2>
      <p>
        Individuals (physicians, nurses, therapists, dentists, pharmacists and other clinicians) are{' '}
        <strong>Type 1</strong>. Organizations (hospitals, clinics, group practices, labs and
        pharmacies) are <strong>Type 2</strong>. An NPI is permanent: it stays with the provider for
        life, even if they move, change jobs or change their name. A provider can be deactivated and
        later reactivated.
      </p>

      <h2>What the number does and does not tell you</h2>
      <p>
        The number has no meaning of its own. It does not show a provider&rsquo;s location,
        specialty or license; those come from the details the provider reports. The last digit is a
        check digit, which is how a mistyped number is caught before it is looked up.
      </p>

      <h2>What is in each record</h2>
      <ul>
        <li>Name and credential, and any former or professional name.</li>
        <li>
          <strong>Practice location</strong>, where the provider works, and the{' '}
          <strong>mailing address</strong>, where the registry sends mail, each with a phone number.
        </li>
        <li>
          One or more specialties (NUCC taxonomy codes), with license numbers by state; the primary
          specialty is marked.
        </li>
        <li>The authorized official, for organizations.</li>
        <li>
          Key dates: when the NPI was issued, when the record was last updated, when it was last
          certified, and any deactivation or reactivation. <strong>Active</strong> means the NPI has
          not been deactivated, or was reactivated after its deactivation.
        </li>
      </ul>

      <h2 id="pdf">PDF profile</h2>
      <p>
        Every provider page has a Download PDF button. The PDF is built in your browser from the same
        record the page shows, so the two cannot disagree. Nothing is uploaded.
      </p>

      <h2>Where the data comes from, and how fresh it is</h2>
      <p>
        The spine is the public NPPES registry published by CMS: every provider page starts from
        it, together with its side files: other practice locations, organizations&rsquo; additional
        names and electronic endpoints. Other public datasets are joined to it by NPI (state licenses by license number), and
        each one adds something the registry does not carry: training and hospital affiliations,
        Medicare status and activity, federal exclusions, state board license status, practice
        location by distance, shortage areas and industry payments. Nothing here is private, and no
        login is needed.
        {finished ? ` The registry was last loaded on ${formatDate(finished)}.` : ''} Providers
        update their own records, so some details can be out of date. This is a lookup tool, not a
        credential verification service.
      </p>

      <h2>How the data is kept current</h2>
      <p>
        The registry is updated every week from CMS&rsquo;s weekly files, and reloaded in full when
        CMS publishes its monthly file. Each of the other sources is a complete snapshot that
        replaces the previous one when a new file is loaded, on the publisher&rsquo;s own rhythm:
        monthly for exclusions, Medicare enrollment, clinicians and state boards; weekly for shortage
        areas; yearly for Medicare activity and Open Payments. ZIP code locations are filled in for
        new ZIP codes after each registry load. Because each source is replaced as a whole, a bad
        file cannot leave a provider with half of an old record and half of a new one. The{' '}
        <em>As of</em> column below shows what each source is currently current as of.
      </p>

      <h2 id="sources">Every source</h2>
      <p>
        Each section of a provider page names its source and the date it is current as of. This is
        the full list: who publishes each one, how often it is refreshed, and what it can and cannot
        tell you. A source that has not been loaded yet shows no date, and its section does not
        appear. A <strong>Stale</strong> marker means we have not refreshed the source as often as
        its publisher releases it, so its date may be older than the publisher&rsquo;s latest file.
        A searchable version, with match rates, is on the <Link to="/sources">data sources</Link> page.
      </p>
      <div className="table-scroll bordered">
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
                <td>{r.name}</td>
                <td>{r.publisher}</td>
                <td>{r.cadence}</td>
                <td>
                  {r.loaded ? formatDate(r.asOf) : 'Not loaded'}
                  {r.stale && (
                    <>
                      {' '}
                      <span className="badge badge-amber" title="Older than expected for how often this source is refreshed">
                        Stale
                      </span>
                    </>
                  )}
                </td>
                <td>{r.coverage}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <p>
        How records are matched: the exclusion list by exact NPI only; shortage designations by the
        county of the practice ZIP code (approximate); state licenses by state and license number
        after upper-casing and dropping punctuation and leading zeros; everything else by NPI.
      </p>

      <h2>The HHS-OIG exclusion list</h2>
      <p>
        The HHS Office of Inspector General publishes a list of individuals and entities excluded
        from federal health care programs. When a provider&rsquo;s NPI appears on that list with no
        reinstatement date, the provider page shows a notice with the date and the exclusion type,
        and the search results show an <strong>Excluded</strong> badge. Entries are matched by{' '}
        <strong>exact NPI only</strong>. The list carries an NPI for only some entries, so an entry
        without one is never linked to anyone by name, and a provider who is not flagged here has
        not been shown to be absent from the list. To check a person or organization, use{' '}
        <a href="https://exclusions.oig.hhs.gov/" target="_blank" rel="noreferrer">
          OIG&rsquo;s own search
        </a>
        . The notice states what the list says and nothing more.
      </p>

      <h2>The SAM.gov exclusions list</h2>
      <p>
        SAM.gov, run by the General Services Administration, publishes the exclusions that federal
        agencies enter, including HHS and OPM exclusions that also appear on the OIG list. When a
        provider&rsquo;s NPI is named on a current SAM entry, the provider page shows a second notice
        with SAM&rsquo;s own wording, next to the OIG notice and never merged with it. Only about one
        entry in nine carries an NPI, so an entry without one is never linked to anyone by name. The
        list also carries NPIs that were entered for a different person or for an employer, so check
        on{' '}
        <a href="https://sam.gov/search/?index=ex" target="_blank" rel="noreferrer">
          SAM.gov
        </a>{' '}
        that an entry is about the provider before relying on it. The <strong>Excluded</strong> badge
        and the exclusion filter count either list.
      </p>

      <h2>State Medicaid exclusion lists</h2>
      <p>
        Some state Medicaid agencies publish their own lists of providers excluded, suspended or
        terminated from the state program. The provider page shows an entry from a state list, in the
        state&rsquo;s own words and with a link to the state&rsquo;s page, when the list names the
        provider&rsquo;s NPI. Only the states named on the sources table are loaded, so this is not a
        complete check of every state, and most lists give an NPI for only some entries. The{' '}
        <strong>Excluded</strong> badge and the exclusion filter count these lists as well.
      </p>
      <StateExclusionCoverage />

      <h2>Medicare enrollment</h2>
      <p>
        The provider page can show what CMS&rsquo;s Medicare enrollment files say: where the
        provider is enrolled, whether they can order and refer Medicare services, a Medicare opt-out
        period, and a revocation. Each line names its file and date. These files list only some
        providers, so a provider they do not carry shows &ldquo;No Medicare enrollment data&rdquo;,
        which is not the same as &ldquo;not enrolled&rdquo;.
      </p>

      <h2>Medicare practice activity</h2>
      <p>
        For providers who bill Medicare, the provider page can show totals and the ten services they
        billed most often, and Part D prescribing totals, from CMS&rsquo;s public utilization
        files for the latest year CMS has published. These cover Medicare fee-for-service only: they
        say nothing about a provider&rsquo;s other patients, CMS hides counts under 11 (shown as
        &ldquo;fewer than 11&rdquo;), and they are not a measure of quality.
      </p>

      <h2>Searching by distance</h2>
      <p>
        &ldquo;Near ZIP code&rdquo; lists providers whose <em>practice</em> ZIP code is within the
        chosen number of miles of the ZIP you enter. Distances are measured from the center of one
        ZIP code to the center of the other, so they are approximate: a ZIP code is an area, not a
        point. Only providers whose practice ZIP code our location service could place appear, so
        the list can be shorter than the real number of providers nearby; providers with a
        foreign or incomplete practice address never appear. Distance is not a measure of how easy
        a provider is to reach.
      </p>

      <h2>Shortage designations</h2>
      <p>
        When HRSA data is loaded, a provider page can show that the provider practices in a county
        with a primary care, mental health or dental health shortage designation. The county is
        taken from the practice ZIP code, and many designations cover only part of a county, so
        this does not mean the practice is inside a shortage area. Only geographic and population
        group designations are used; designations for a single facility are not linked to
        providers. A provider page that shows nothing here says nothing about the area.
      </p>
      <p>
        The <Link to="/shortage-areas">shortage map</Link> shows the same HRSA designations for every
        county, as a map and as a table. A county is colored by its most severe designation: for the
        three shortage disciplines the highest HPSA score (a higher score means a greater shortage),
        and for medically underserved areas the lowest Index of Medical Underservice (a lower index
        means more underserved). Counties are drawn from US Census Bureau boundary files
        (Connecticut from 2020, because HRSA still uses its former counties). Provider counts in
        the county panel use each provider&rsquo;s practice ZIP code and are approximate.
      </p>

      <h2>State license boards</h2>
      <p>
        For licenses in Texas, California, Washington and Delaware, a provider page can show what the state board&rsquo;s
        own public file says about the license number NPPES lists: the license type, the status as
        the board writes it, the expiry date and, when the board publishes one, whether it records
        a public disciplinary action, in the board&rsquo;s own words. Boards do not collect NPIs,
        so the match is by state and license number only. NPPES numbers are self-reported and
        boards format numbers differently, so a number the board file does not contain is shown as
        &ldquo;not found&rdquo;, which does not mean the license is invalid. This is not a
        credential verification; the board&rsquo;s own site is the authority. Washington changed its number format in 2026 and NPPES holds both the old and new forms, so a Washington license is matched by its two-character profession code and 8 digits; a number listed without the code is not matched. The Washington file&rsquo;s names and birth years are never loaded, and neither are the names and addresses in the Delaware file.
      </p>

      <h2>Industry payments</h2>
      <p>
        When CMS Open Payments data is loaded, a provider page can show, in a section that starts
        collapsed, the total a provider was reported to have received from drug and device
        companies in the latest program year, by category. Reporting is required by law and a
        payment is not evidence of wrongdoing. Only totals are kept: not the individual payments,
        payers or products. These totals cannot be searched or sorted on, and a provider page
        that shows nothing here says nothing about payments.
      </p>

      <h2 id="organizations">Organizations and the clinicians who bill through them</h2>
      <p>
        An <Link to="/organizations">organization page</Link> counts the clinicians who bill Medicare through the
        organization, from the CMS Medicare enrollment reassignments. It is built from Medicare reassignments: where
        clinicians bill Medicare, not who employs them. Clinicians who don&rsquo;t bill Medicare aren&rsquo;t counted,
        and a clinician can bill through more than one organization.
      </p>

      <h2 id="ownership">Who owns Medicare-enrolled facilities</h2>
      <p>
        The <Link to="/ownership">ownership explorer</Link> counts what CMS publishes in its facility enrollment and All
        Owners files: for each facility type, how many enrolled facilities have an organization owner CMS marks as private
        equity, a holding company, a real estate investment trust, for profit or non-profit. It takes no side. A flag CMS
        leaves empty is shown as &ldquo;not published&rdquo;, never as &ldquo;no&rdquo;, and ownership says nothing about
        the quality of care. Only organization owners have a page; people who own facilities are listed on the facility
        page only. A role is not always an ownership stake, and each row says which it is.
      </p>

      <h2 id="staffing">Staffing and finances</h2>
      <p>
        Hospital pages show a few lines from the hospital&rsquo;s Medicare cost report: beds, payroll and
        resident full-time equivalents, and contract labor for direct patient care. Nursing home pages show the nurse
        hours reported each quarter to CMS through the Payroll Based Journal, split into employee and contract hours,
        with turnover and the staffing star rating from Care Compare. All of it is self-reported to CMS and is shown as
        facts for one facility. Contract labor in a cost report can include contracted physician groups.
      </p>
      <p>
        The <Link to="/staffing-demand">contract labor page</Link> lists hospitals by the share of salaries plus contract
        labor that is contract labor, and nursing homes by the share of nurse hours that are contract hours in the latest
        quarter, using CMS&rsquo;s own terms. A share is a fact about a file, not a judgment of the facility and not a
        statement about the quality of care; hospitals file for different fiscal years, so shares are not for the same
        months. A cost report with a share above 25% is listed apart, unranked, because that is unusual for the file and
        often reflects how the hospital states salaries and contracted groups. Each facility links to its page, and the
        organization owners CMS marks as private equity, holding company or REIT link to their owner page; a flag CMS
        leaves empty is shown as &ldquo;not published&rdquo;.
      </p>

      <h2 id="market">Market briefs and the opportunity map</h2>
      <p>
        A <Link to="/market">market brief</Link> describes one specialty in one place (the country, a state, a metro area
        or a county): how many clinicians have their primary specialty there, per 100,000 people; how long ago they
        graduated; how many new NPIs were issued in the last year; the population, age and income of the area; what
        Medicare activity those clinicians report; the organizations they bill Medicare through; and, for metro areas,
        what the Bureau of Labor Statistics reports as pay for the matching occupation. Every section names its source and
        date, and the brief downloads as a two-page PDF.
      </p>
      <p>
        The brief and the opportunity metrics on the <Link to="/shortage-areas">shortage map</Link> describe areas, never
        a clinician. Graduation year comes from the CMS Doctors and Clinicians file, so it covers clinicians who bill
        Medicare, and the brief says how many that is. &ldquo;New NPI registrations&rdquo; counts numbers issued, which is
        not the same as new graduates or new clinicians in the market. The supply gap compares a county&rsquo;s rate with
        the national rate for the same specialty and leaves counties with fewer than 5,000 residents uncolored; the age
        and share metrics are left blank where a county has fewer than five clinicians in the specialty.
      </p>

      <h2 id="charts">Charts and maps</h2>
      <p>
        Charts count what the registry and the CMS files contain: clinicians per county, years since graduation,
        registrations per month, the organizations clinicians bill Medicare through. They describe areas and groups,
        never one clinician. Every chart has a table with the same numbers and says where its data comes from and
        when it was loaded. Registrations count every NPI by the month it was issued, including numbers deactivated since.
      </p>

      <h2>Corrections</h2>
      <p>
        This site only displays the registry. To correct a record, the provider updates it in NPPES
        at{' '}
        <a href="https://nppes.cms.hhs.gov" rel="noreferrer">
          nppes.cms.hhs.gov
        </a>
        .
      </p>
    </article>
  )
}

/** Which state Medicaid lists are loaded and what each holds. A state not in the table is not loaded: that says nothing about whether it has a list. */
function StateExclusionCoverage() {
  const coverage = useStateExclusionCoverage()
  const items = coverage.data?.items ?? []
  if (items.length === 0) return <p>No state Medicaid list is loaded yet.</p>
  return (
    <div className="table-scroll">
      <table>
        <caption>State Medicaid lists loaded</caption>
        <thead>
          <tr>
            <th>State</th>
            <th>List</th>
            <th>Listings matched to a provider</th>
            <th>Providers</th>
            <th>Last loaded</th>
          </tr>
        </thead>
        <tbody>
          {items.map((r) => (
            <tr key={`${r.stateCode}:${r.listName}`}>
              <td>{r.stateCode}</td>
              <td>{r.listName}</td>
              <td>{r.listings.toLocaleString('en-US')}</td>
              <td>{r.providers.toLocaleString('en-US')}</td>
              <td>{formatDate(r.loadedTimestamp)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
