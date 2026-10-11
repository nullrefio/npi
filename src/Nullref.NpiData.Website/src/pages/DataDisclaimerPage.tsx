import { Link } from 'react-router-dom'
import { ExternalLink } from '../components/ExternalLink'
import { disclaimerRows, LEGAL_UPDATED } from '../lib/legal'
import { useDocumentMeta } from '../lib/useDocumentMeta'

export default function DataDisclaimerPage() {
  useDocumentMeta(
    'Data disclaimer | NPI Data',
    'For each data source: what it is, how it is matched to a provider and where to get a record corrected.',
  )
  const rows = disclaimerRows()
  return (
    <article className="prose">
      <h1>Data disclaimer</h1>
      <p className="muted">Last updated {LEGAL_UPDATED}</p>
      <p>
        Everything on this site comes from a public source and is shown as that source published it.
        It is not verified here. Self-reported data can be out of date, and a file can be wrong or
        incomplete. Verify at the primary source before relying on anything. See the{' '}
        <Link to="/terms">terms of use</Link>.
      </p>
      <h2>How records are matched</h2>
      <p>
        A record is tied to a provider only by an <strong>exact NPI</strong>, by an{' '}
        <strong>exact license number and state</strong> (state boards), or by{' '}
        <strong>county-level area links</strong> through the practice ZIP code (shortage areas). A
        record is <strong>never matched by name</strong>. A provider with no row in a source has no data
        from that source, which is not the same as the provider not being enrolled, licensed or listed.
      </p>
      <h2>Record history</h2>
      <p>
        <Link to="/changes">Recent changes</Link> and each provider&rsquo;s record history list what this
        site detected when it loaded new data, and when. The date is the day we saw the change, which
        can be later than the day the source made it, and a change that happened and reverted between
        two loads is not seen. Only the last 24 months are kept. An entry repeats what a public source
        published; it is not a finding about the provider.
      </p>
      <h2>Sources</h2>
      <div className="table-scroll">
        <table>
          <thead>
            <tr>
              <th>Source</th>
              <th>What it is</th>
              <th>How it is matched</th>
              <th>To correct a record</th>
            </tr>
          </thead>
          <tbody>
            {rows.map(({ source, note }) => (
              <tr key={source.kind}>
                <td>
                  <strong>{source.name}</strong>
                  <div className="muted">{source.publisher}</div>
                </td>
                <td>{source.coverage}</td>
                <td>{note.match}</td>
                <td>
                  {note.correctUrl ? (
                    <ExternalLink href={note.correctUrl}>{note.correct}</ExternalLink>
                  ) : (
                    note.correct
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <p>
        When each source was last loaded is on the <Link to="/about#sources">About page</Link>. To hide
        a street address for safety, see <Link to="/removal">corrections and address removal</Link>.
      </p>
    </article>
  )
}
