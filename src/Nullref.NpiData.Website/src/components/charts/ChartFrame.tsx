import { useId, useState } from 'react'
import type { ReactNode } from 'react'
import { SourceNote } from '../SourceNote'

export interface ChartTable {
  columns: string[]
  rows: (string | number)[][]
}

interface Props {
  title: string
  /** One line saying what the chart shows. */
  subtitle: string
  /** Import source kind and label for the source and as-of line (see `SourceNote`). */
  sourceKind: string
  sourceLabel: string
  /** The same numbers as the chart, shown by the Table toggle. */
  table: ChartTable
  /** Read by screen readers instead of the drawing, e.g. "Family medicine is the largest specialty, with 12,400 clinicians." */
  summary: string
  /** True when there is nothing to draw: the frame shows `emptyText` and no toggle. */
  empty?: boolean
  emptyText?: string
  children: ReactNode
}

/** The shared chrome of every chart: title, one-line description, the drawing or its table, the source and as-of line. */
export function ChartFrame({ title, subtitle, sourceKind, sourceLabel, table, summary, empty, emptyText, children }: Props) {
  const [showTable, setShowTable] = useState(false)
  const id = useId()
  return (
    <figure className="chart-frame" aria-labelledby={`${id}-t`} style={{ marginInline: 0 }}>
      <div className="chart-frame-head">
        <div>
          <h3 id={`${id}-t`}>{title}</h3>
          <p className="chart-subtitle">{subtitle}</p>
        </div>
        {empty ? null : (
          <button type="button" className="chart-toggle" aria-pressed={showTable} onClick={() => setShowTable((v) => !v)}>
            {showTable ? 'Chart' : 'Table'}
          </button>
        )}
      </div>
      {empty ? (
        <p className="chart-empty">{emptyText ?? 'No data for this chart yet.'}</p>
      ) : showTable ? (
        <table className="chart-table">
          <caption className="sr-only">{title}</caption>
          <thead>
            <tr>
              {table.columns.map((c) => (
                <th key={c} scope="col">
                  {c}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {table.rows.map((r, i) => (
              <tr key={i}>
                {r.map((cell, j) => (j === 0 ? <th key={j} scope="row">{cell}</th> : <td key={j}>{typeof cell === 'number' ? cell.toLocaleString('en-US') : cell}</td>))}
              </tr>
            ))}
          </tbody>
        </table>
      ) : (
        <>
          <p className="sr-only">{summary}</p>
          <div aria-hidden={false}>{children}</div>
        </>
      )}
      <SourceNote kind={sourceKind} label={sourceLabel} />
    </figure>
  )
}
