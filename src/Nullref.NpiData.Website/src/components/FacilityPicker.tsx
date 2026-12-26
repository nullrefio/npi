import { useState } from 'react'
import { useFacilitySearch } from '../lib/queries'

interface Props {
  /** Selected CCNs. */
  selected: string[]
  onChange: (ccns: string[]) => void
}

/** Type-ahead over GET facility; selected CCNs are shown as removable chips. */
export function FacilityPicker({ selected, onChange }: Props) {
  const [text, setText] = useState('')
  const [only340B, setOnly340B] = useState(false)
  const query = useFacilitySearch(text.trim(), only340B)
  const items = query.data?.items ?? []
  return (
    <div className="field">
      <label htmlFor="facility-search">Hospital or facility</label>
      <input
        id="facility-search"
        type="search"
        autoComplete="off"
        placeholder="e.g. general hospital, or a city"
        value={text}
        onChange={(e) => setText(e.target.value)}
      />
      <label className="check">
        <input type="checkbox" checked={only340B} onChange={(e) => setOnly340B(e.target.checked)} />
        340B covered entities only
      </label>
      {text.trim().length >= 2 && items.length > 0 ? (
        <ul className="suggestions" aria-label="Facility suggestions">
          {items.map((f) => (
            <li key={f.ccn}>
              <button
                type="button"
                onClick={() => {
                  if (!selected.includes(f.ccn)) onChange([...selected, f.ccn])
                  setText('')
                }}
              >
                {f.name}{' '}
                <span className="muted">{[f.city, f.state].filter(Boolean).join(', ')}</span>
              </button>
            </li>
          ))}
        </ul>
      ) : null}
      {selected.length > 0 ? (
        <div className="chips">
          {selected.map((ccn) => (
            <button
              key={ccn}
              type="button"
              className="chip"
              aria-label={`Remove facility ${ccn}`}
              onClick={() => onChange(selected.filter((c) => c !== ccn))}
            >
              CCN {ccn} ×
            </button>
          ))}
        </div>
      ) : null}
    </div>
  )
}
