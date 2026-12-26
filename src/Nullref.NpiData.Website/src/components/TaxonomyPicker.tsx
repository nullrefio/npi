import { useState } from 'react'
import { useTaxonomySearch } from '../lib/queries'

interface Props {
  selected: string[]
  onChange: (codes: string[]) => void
}

/** Type-ahead over GET taxonomy; selected codes are shown as removable chips. */
export function TaxonomyPicker({ selected, onChange }: Props) {
  const [text, setText] = useState('')
  const query = useTaxonomySearch(text.trim())
  const items = query.data?.items ?? []
  return (
    <div className="field">
      <label htmlFor="specialty">Specialty</label>
      <input
        id="specialty"
        type="search"
        autoComplete="off"
        placeholder="e.g. cardiology"
        value={text}
        onChange={(e) => setText(e.target.value)}
      />
      {text.trim().length >= 2 && items.length > 0 ? (
        <ul className="suggestions" aria-label="Specialty suggestions">
          {items.map((t) => (
            <li key={t.code}>
              <button
                type="button"
                onClick={() => {
                  if (!selected.includes(t.code)) onChange([...selected, t.code])
                  setText('')
                }}
              >
                {t.displayName ?? t.code} <span className="muted">{t.code}</span>
              </button>
            </li>
          ))}
        </ul>
      ) : null}
      {selected.length > 0 ? (
        <div className="chips">
          {selected.map((code) => (
            <button
              key={code}
              type="button"
              className="chip"
              aria-label={`Remove taxonomy ${code}`}
              onClick={() => onChange(selected.filter((c) => c !== code))}
            >
              {code} ×
            </button>
          ))}
        </div>
      ) : null}
    </div>
  )
}
