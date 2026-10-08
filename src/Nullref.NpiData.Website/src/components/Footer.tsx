import { Link } from 'react-router-dom'
import { ExternalLink } from './ExternalLink'
import { formatDate } from '../lib/format'
import { useLatestImport } from '../lib/queries'

export function Footer() {
  const latest = useLatestImport()
  const finished = latest.data?.finishedTimestamp ?? latest.data?.startedTimestamp
  return (
    <footer className="site-footer">
      <div className="container">
        <div className="footer-columns">
          <div>
            <h2>NPI Registry Lookup</h2>
            <p>
              A fast, free way to find any U.S. healthcare provider by name, specialty, location or
              license. Built on the CMS NPPES registry and joined with public Medicare, exclusion,
              shortage-area and state license data.
            </p>
          </div>
          <div>
            <h2>Explore</h2>
            <ul>
              <li>
                <Link to="/search">Browse all providers</Link>
              </li>
              <li>
                <Link to="/shortage-areas">Shortage areas map</Link>
              </li>
              <li>
                <Link to="/about">What is an NPI?</Link>
              </li>
              <li>
                <Link to="/documentation">Documentation</Link>
              </li>
              <li>
                <ExternalLink href="/api/swagger">Open API</ExternalLink>
              </li>
            </ul>
          </div>
          <div>
            <h2>The data</h2>
            <ul>
              <li>Registry: CMS NPPES, updated weekly</li>
              <li>
                <Link to="/about#sources">All sources and update dates</Link>
              </li>
              <li>{finished ? `Registry current as of ${formatDate(finished)}` : 'Updated from CMS releases'}</li>
            </ul>
          </div>
        </div>
        <div className="footer-fine">
          Not affiliated with or endorsed by the Centers for Medicare &amp; Medicaid Services. This is
          a lookup tool, not a credential verification service. Built by{' '}
          <ExternalLink href="https://nullref.io">Nullref.io</ExternalLink>
        </div>
      </div>
    </footer>
  )
}
