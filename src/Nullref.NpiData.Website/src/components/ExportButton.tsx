import { useState } from 'react'
import { ApiError, exportProviders } from '../lib/api'
import { EXPORT_MAX_ROWS, saveCsv } from '../lib/bulk'
import type { SearchState } from '../lib/searchParams'

/**
 * "Export CSV" for the current search. Never disabled: over the 10,000 row cap it explains the cap and suggests narrowing instead of
 * downloading; a failed download says why. `total` is the result count the page already has.
 */
export function ExportButton({ state, total }: { state: SearchState; total: number }) {
  const [busy, setBusy] = useState(false)
  const [message, setMessage] = useState<{ kind: 'cap' | 'error'; text: string } | null>(null)

  const run = async () => {
    if (busy) return
    if (total > EXPORT_MAX_ROWS) {
      setMessage({
        kind: 'cap',
        text: `Exports hold at most ${EXPORT_MAX_ROWS.toLocaleString()} providers and this search has more than ${EXPORT_MAX_ROWS.toLocaleString()}. Add filters such as a state, specialty or ZIP code to narrow it, then export again.`,
      })
      return
    }
    setMessage(null)
    setBusy(true)
    try {
      const file = await exportProviders(state)
      saveCsv(file.csv, file.filename)
    } catch (e) {
      setMessage({ kind: 'error', text: e instanceof ApiError ? e.message : 'The export failed. Try again.' })
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="export-csv">
      <button type="button" className="btn btn-quiet" aria-busy={busy} onClick={run}>
        {busy ? 'Preparing CSV…' : 'Export CSV'}
      </button>
      {message ? (
        <p role={message.kind === 'error' ? 'alert' : 'status'} className={message.kind === 'error' ? 'field-error' : 'muted'}>
          {message.text}
        </p>
      ) : null}
    </div>
  )
}
