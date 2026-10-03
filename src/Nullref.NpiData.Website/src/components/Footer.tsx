import { Link } from 'react-router-dom'
import { formatDate } from '../lib/format'
import { useLatestImport } from '../lib/queries'

export function Footer() {
  const latest = useLatestImport()
  const finished = latest.data?.finishedTimestamp ?? latest.data?.startedTimestamp
  return (
    <footer className="site-footer">
      <div className="container footer-row">
        <span>
          Public data from the CMS NPPES registry.
          {finished ? ` Data current as of ${formatDate(finished)}.` : ''}
        </span>
        <Link to="/about">About this data</Link>
      </div>
    </footer>
  )
}
