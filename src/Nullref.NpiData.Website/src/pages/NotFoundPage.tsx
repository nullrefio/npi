import { Link } from 'react-router-dom'
import { useDocumentMeta } from '../lib/useDocumentMeta'

export default function NotFoundPage() {
  useDocumentMeta('Page not found | NPI Data')
  return (
    <section className="card not-found">
      <h1>Page not found</h1>
      <p className="muted">That address does not match a page on this site.</p>
      <Link className="btn" to="/search">
        Search providers
      </Link>
    </section>
  )
}
