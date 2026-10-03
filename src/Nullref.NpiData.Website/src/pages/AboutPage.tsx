import { formatDate } from '../lib/format'
import { useLatestImport } from '../lib/queries'
import { useDocumentMeta } from '../lib/useDocumentMeta'

export default function AboutPage() {
  const latest = useLatestImport()
  const finished = latest.data?.finishedTimestamp ?? latest.data?.startedTimestamp
  useDocumentMeta(
    'About this data | NPI Registry Lookup',
    'Where the NPI data comes from and what the fields mean.',
  )
  return (
    <section className="card">
      <h1>About this data</h1>
      <p>
        Every record comes from the National Plan and Provider Enumeration System (NPPES), the
        public registry of National Provider Identifiers published by the Centers for Medicare &amp;
        Medicaid Services. Nothing here is private, and no login is needed.
        {finished ? ` The data was last loaded on ${formatDate(finished)}.` : ''}
      </p>
      <h2>What the fields mean</h2>
      <ul>
        <li>
          <strong>Practice location</strong> is where the provider works; the mailing address is
          where the registry sends mail.
        </li>
        <li>
          <strong>Active</strong> means the NPI has not been deactivated, or was reactivated after
          its deactivation.
        </li>
        <li>
          <strong>Taxonomy</strong> is the NUCC specialty code; the primary one is marked.
        </li>
      </ul>
      <h2>Corrections</h2>
      <p>
        This site only displays the registry. To correct a record, the provider updates it in NPPES
        at{' '}
        <a href="https://nppes.cms.hhs.gov" rel="noreferrer">
          nppes.cms.hhs.gov
        </a>
        .
      </p>
    </section>
  )
}
