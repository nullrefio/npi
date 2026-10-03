import { Link } from 'react-router-dom'
import { useDocumentMeta } from '../lib/useDocumentMeta'

export default function NotFoundPage() {
  useDocumentMeta('Page not found | NPI Registry Lookup')
  return (
    <section>
      <h1>Page not found</h1>
      <p>
        <Link to="/">Back to search</Link>
      </p>
    </section>
  )
}
