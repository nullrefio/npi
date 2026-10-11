import { useState } from 'react'
import { Link } from 'react-router-dom'
import { ApiError, verifyBatch } from '../lib/api'
import type { CsvFile } from '../lib/api'
import { AS_OF_LABELS, PREVIEW_ROWS, saveCsv, summarizeVerify } from '../lib/bulk'
import type { VerifySummary } from '../lib/bulk'
import { useFeatures } from '../lib/queries'
import { useDocumentMeta } from '../lib/useDocumentMeta'
import NotFoundPage from './NotFoundPage'

const MAX_ROWS = 5000

const PREVIEW_COLUMNS: { key: string; label: string }[] = [
  { key: 'row', label: 'Row' },
  { key: 'npi', label: 'NPI' },
  { key: 'status', label: 'Status' },
  { key: 'last_name_match', label: 'Last name' },
  { key: 'name', label: 'Name' },
  { key: 'excluded', label: 'Excluded' },
  { key: 'medicare_status', label: 'Medicare' },
  { key: 'license_found', label: 'License' },
]

interface Result {
  file: CsvFile
  summary: VerifySummary
}

/** Bulk verify: a list of NPIs in, a CSV out. Behind the `bulkVerify` release switch: until it is on, this address is a 404 page. */
export default function VerifyPage() {
  const features = useFeatures()
  const [pasted, setPasted] = useState('')
  const [file, setFile] = useState<File | null>(null)
  const [busy, setBusy] = useState(false)
  const [problem, setProblem] = useState<string | null>(null)
  const [result, setResult] = useState<Result | null>(null)
  useDocumentMeta('Check a list of NPIs | NPI Data', 'Check up to 5,000 NPIs against the public NPPES registry, the OIG exclusions list and Medicare lists, and download the answer as a CSV.')

  if (features.isPending) {
    return (
      <p className="muted" role="status">
        Loading…
      </p>
    )
  }
  if (!features.data?.bulkVerify) return <NotFoundPage />

  const run = async (e: React.FormEvent) => {
    e.preventDefault()
    if (busy) return
    const list = file ?? (pasted.trim() ? new Blob([pasted], { type: 'text/csv' }) : null)
    if (!list) {
      setProblem('Choose a CSV file or paste your list first.')
      return
    }
    setProblem(null)
    setResult(null)
    setBusy(true)
    try {
      const answer = await verifyBatch(list)
      setResult({ file: answer, summary: summarizeVerify(answer.csv) })
    } catch (err) {
      if (err instanceof ApiError) {
        const detail = Object.values(err.fieldErrors).flat()[0]
        setProblem(err.status === 429 ? 'Too many uploads. The limit is 10 an hour; try again later.' : (detail ?? err.message))
      } else setProblem('Something went wrong. Try again.')
    } finally {
      setBusy(false)
    }
  }

  const s = result?.summary
  return (
    <article className="prose verify-page">
      <h1>Check a list of NPIs</h1>
      <p className="card" role="note">
        This checks your list against public registries as of the dates shown with the answer. It is{' '}
        <strong>not primary-source verification</strong> and not a credentialing decision. Read the{' '}
        <Link to="/terms">terms of use</Link> and the <Link to="/data-disclaimer">data disclaimer</Link> before relying on it.
      </p>

      <form onSubmit={run} className="verify-form">
        <p>
          Up to {MAX_ROWS.toLocaleString()} rows. Columns: <code>npi</code> (required), and optionally <code>last_name</code>,{' '}
          <code>license_state</code> and <code>license_number</code>. A plain list of NPIs, one per line, works too. Your list is
          checked while you wait and is not saved; we keep only the number of rows.
        </p>
        <label>
          CSV file{' '}
          <input type="file" accept=".csv,.txt,text/csv,text/plain" onChange={(e) => setFile(e.target.files?.[0] ?? null)} />
        </label>
        <label>
          Or paste your list
          <textarea rows={6} value={pasted} onChange={(e) => setPasted(e.target.value)} placeholder={'npi,last_name\n1234567893,Smith'} />
        </label>
        <p>
          <button type="submit" className="btn" aria-busy={busy}>
            {busy ? 'Checking…' : 'Check list'}
          </button>
        </p>
        {problem ? (
          <p role="alert" className="field-error">
            {problem}
          </p>
        ) : null}
      </form>

      {result && s ? (
        <section aria-label="Result">
          <h2>Result</h2>
          <ul className="verify-summary">
            <li>{s.rows.toLocaleString()} rows checked</li>
            <li>{s.found.toLocaleString()} found</li>
            <li>{s.deactivated.toLocaleString()} deactivated</li>
            <li>{s.excluded.toLocaleString()} on the OIG exclusions list</li>
            <li>{s.nameMismatch.toLocaleString()} last names that do not match</li>
            <li>
              {s.notFound.toLocaleString()} not found
              {s.invalidNpi > 0 ? ` (${s.invalidNpi.toLocaleString()} not a valid NPI)` : ''}
            </li>
          </ul>
          {s.asOf.length > 0 ? (
            <p className="muted">
              Data as of: {s.asOf.map((x) => `${AS_OF_LABELS[x.column] ?? x.column} ${x.date}`).join(' · ')}
            </p>
          ) : null}
          <p>
            <button type="button" className="btn" onClick={() => saveCsv(result.file.csv, result.file.filename)}>
              Download full CSV
            </button>
          </p>
          <div className="table-scroll">
            <table>
              <caption>
                {s.rows > PREVIEW_ROWS ? `The first ${PREVIEW_ROWS} of ${s.rows.toLocaleString()} rows` : 'All rows'}; the CSV has every column.
              </caption>
              <thead>
                <tr>
                  {PREVIEW_COLUMNS.map((c) => (
                    <th key={c.key} scope="col">
                      {c.label}
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {s.preview.map((r) => (
                  <tr key={r.row}>
                    {PREVIEW_COLUMNS.map((c) => (
                      <td key={c.key}>{r[c.key]}</td>
                    ))}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </section>
      ) : null}
    </article>
  )
}
