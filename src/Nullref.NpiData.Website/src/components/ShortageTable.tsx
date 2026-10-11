import { useState } from 'react'
import { bucketLabels, bucketToken } from '../lib/shortageMap'
import type { Layer, TableRow } from '../lib/shortageMap'

const PAGE = 100

interface Props {
  rows: readonly TableRow[]
  layer: Layer
  cuts?: readonly number[]
  selected: string | null
  onSelect: (fips: string) => void
}

/** The table view: the same counties the map colors, worst first. The keyboard and screen reader route to a county. */
export function ShortageTable({ rows, layer, cuts = [], selected, onSelect }: Props) {
  const supply = layer === 'Supply'
  const [shown, setShown] = useState(PAGE)
  const [lastRows, setLastRows] = useState(rows)
  // A different list (another layer or state) starts again from the top.
  if (lastRows !== rows) {
    setLastRows(rows)
    setShown(PAGE)
  }
  if (rows.length === 0)
    return (
      <p className="muted">
        {supply
          ? 'No county has a provider rate here: the supply or the Census population is not loaded.'
          : 'No counties have a designation in this layer here.'}
      </p>
    )
  const labels = bucketLabels(layer, cuts)
  const visible = rows.slice(0, shown)
  return (
    <div className="shortage-table">
      <div className="table-scroll">
        <table>
          <caption className="sr-only">
            {supply
              ? 'Counties by providers per 100,000 people, fewest first'
              : `Counties with a ${layer === 'MedicallyUnderserved' ? 'medically underserved' : 'shortage'} designation, most severe first`}
          </caption>
          <thead>
            <tr>
              <th scope="col">County</th>
              <th scope="col">State</th>
              <th scope="col">{supply ? 'Providers' : 'Designations'}</th>
              <th scope="col">
                {supply
                  ? 'Per 100,000 people'
                  : layer === 'MedicallyUnderserved'
                    ? 'Lowest index'
                    : 'Highest HPSA score'}
              </th>
              <th scope="col">Step</th>
            </tr>
          </thead>
          <tbody>
            {visible.map((r) => (
              <tr key={r.fips} aria-current={r.fips === selected ? 'true' : undefined}>
                <th scope="row">
                  <button type="button" className="link-button" onClick={() => onSelect(r.fips)}>
                    {r.name}
                  </button>
                </th>
                <td>{r.state || '—'}</td>
                <td>{r.count}</td>
                <td>{r.score === null ? 'Not stated' : supply ? r.score.toFixed(1) : r.score}</td>
                <td>
                  <span
                    className="shortage-swatch"
                    style={{ background: `var(${bucketToken(r.bucket, layer)})` }}
                    aria-hidden="true"
                  />{' '}
                  {labels[r.bucket - 1]}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <p className="muted" aria-live="polite">
        Showing {visible.length.toLocaleString()} of {rows.length.toLocaleString()} counties.
      </p>
      {visible.length < rows.length && (
        <button
          type="button"
          className="btn btn-quiet btn-small"
          onClick={() => setShown((n) => n + PAGE)}
        >
          Show {Math.min(PAGE, rows.length - visible.length)} more
        </button>
      )}
    </div>
  )
}
