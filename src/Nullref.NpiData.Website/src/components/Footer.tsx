import { Link } from 'react-router-dom'
import { ExternalLink } from './ExternalLink'
import { formatDate } from '../lib/format'
import { useFeatures, useLatestImport } from '../lib/queries'

export function Footer() {
  const latest = useLatestImport()
  const features = useFeatures()
  const finished = latest.data?.finishedTimestamp ?? latest.data?.startedTimestamp
  return (
    <footer className="site-footer">
      <div className="container">
        <div className="footer-columns">
          <div>
            <h2>NPI Data</h2>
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
                <Link to="/specialty">Providers by specialty</Link>
              </li>
              <li>
                <Link to="/location">Providers by state</Link>
              </li>
              <li>
                <Link to="/shortage-areas">Shortage areas map</Link>
              </li>
              <li>
                <Link to="/price">Medicare prices by area</Link>
              </li>
              <li>
                <Link to="/organizations">Organizations by Medicare billing</Link>
              </li>
              <li>
                <Link to="/ownership">Who owns Medicare-enrolled facilities</Link>
              </li>
              <li>
                <Link to="/staffing-demand">Contract labor in hospitals and nursing homes</Link>
              </li>
              <li>
                <Link to="/equipment-suppliers">Medicare equipment suppliers</Link>
              </li>
              <li>
                <Link to="/changes">Recent changes</Link>
              </li>
              <li>
                <Link to="/sources">Data sources</Link>
              </li>
              {features.data?.bulkVerify ? (
                <li>
                  <Link to="/verify">Check a list of NPIs</Link>
                </li>
              ) : null}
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
          <nav aria-label="Legal">
            <h2>Legal</h2>
            <ul>
              <li>
                <Link to="/terms">Terms of use</Link>
              </li>
              <li>
                <Link to="/privacy">Privacy</Link>
              </li>
              <li>
                <Link to="/data-disclaimer">Data disclaimer</Link>
              </li>
              <li>
                <Link to="/removal">Corrections and removal</Link>
              </li>
            </ul>
          </nav>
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
