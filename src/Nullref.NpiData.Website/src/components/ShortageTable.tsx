import { useState } from 'react'
import { bucketLabels, bucketToken } from '../lib/shortageMap'
import type { Layer, TableRow } from '../lib/shortageMap'
import { formatMetric, metricInfo, metricLabels } from '../lib/marketMetric'

const PAGE = 100

interface Props {
  rows: readonly TableRow[]
  layer: Layer
  cuts?: readonly number[]
  /** The market layer's metric. */
  metric?: string
  selected: string | null
  onSelect: (fips: string) => void
}

/** The table view: the same counties the map colors, worst first. The keyboard and screen reader route to a county. */
export function ShortageTable({ rows, layer, cuts = [], metric, selected, onSelect }: Props) {
  const supply = layer === 'Supply'
  const market = layer === 'Market'
  const info = metricInfo(metric ?? '')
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
        {market
          ? 'No county has a value for this metric here: the supply or the Census population is not loaded, or the counties are too small.'
          : supply
          ? 'No county has a provider rate here: the supply or the Census population is not loaded.'
          : 'No counties have a designation in this layer here.'}
      </p>
    )
  const labels = market ? metricLabels(metric ?? '', cuts) : bucketLabels(layer, cuts)
  const visible = rows.slice(0, shown)
  return (
    <div className="shortage-table">
      <div className="table-scroll">
        <table>
          <caption className="sr-only">
            {market
              ? `Counties by ${info.short}, ${info.ascending ? 'lowest' : 'highest'} first`
              : supply
              ? 'Counties by providers per 100,000 people, fewest first'
              : `Counties with a ${layer === 'MedicallyUnderserved' ? 'medically underserved' : 'shortage'} designation, most severe first`}
          </caption>
          <thead>
            <tr>
              <th scope="col">County</th>
              <th scope="col">State</th>
              <th scope="col">{supply || market ? 'Clinicians' : 'Designations'}</th>
              <th scope="col">
                {market
                  ? info.label
                  : supply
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
                <td>
                  {r.score === null
                    ? 'Not stated'
                    : market
                      ? formatMetric(metric ?? '', r.score)
                      : supply
                        ? r.score.toFixed(1)
                        : r.score}
                </td>
                <td>
                  <span
                    className="shortage-swatch"
                    style={{ background: `var(${bucketToken(r.bucket, layer, metric)})` }}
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
