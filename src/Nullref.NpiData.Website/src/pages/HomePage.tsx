import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { QUICK_SEARCHES, routeForQuery } from '../lib/home'
import { formatDate } from '../lib/format'
import { useLatestImport } from '../lib/queries'
import { useDocumentMeta } from '../lib/useDocumentMeta'

export default function HomePage() {
  const [text, setText] = useState('')
  const navigate = useNavigate()
  const latest = useLatestImport()
  useDocumentMeta(
    'NPI Registry Lookup',
    'Look up any US healthcare provider by NPI number, name, location or specialty.',
  )
  const submit = (e: FormEvent) => {
    e.preventDefault()
    const to = routeForQuery(text)
    if (to) navigate(to)
  }
  const finished = latest.data?.finishedTimestamp ?? latest.data?.startedTimestamp
  return (
    <section className="hero">
      <h1>Find a provider by NPI or name</h1>
      <form onSubmit={submit} role="search">
        <label htmlFor="home-q" className="sr-only" style={{ position: 'absolute', left: -999 }}>
          NPI number or name
        </label>
        <input
          id="home-q"
          type="search"
          placeholder="NPI number or name"
          value={text}
          onChange={(e) => setText(e.target.value)}
        />
        <button type="submit" className="btn" disabled={!text.trim()}>
          Search
        </button>
      </form>
      <p>
        <Link to="/search">Advanced search</Link>
      </p>
      <ul className="chips" style={{ justifyContent: 'center', listStyle: 'none', padding: 0 }}>
        {QUICK_SEARCHES.map((q) => (
          <li key={q.to}>
            <Link className="chip" to={q.to}>
              {q.label}
            </Link>
          </li>
        ))}
      </ul>
      {finished ? <p className="muted">Data current as of {formatDate(finished)}.</p> : null}
    </section>
  )
}
