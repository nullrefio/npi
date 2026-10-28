interface Props {
  /** Already formatted, e.g. "12,400" or "1.2M". */
  value: string
  label: string
  /** Optional line under the label, e.g. "up 3% on last year". Ink color, never a status color. */
  delta?: string
  /** Optional source and date, e.g. "CMS PPEF, Oct 2026". */
  source?: string
}

/** One headline number: a stat tile, not a chart. */
export function StatTile({ value, label, delta, source }: Props) {
  return (
    <div className="stat-tile">
      <div className="stat-value">{value}</div>
      <div className="stat-label">{label}</div>
      {delta ? <p className="stat-delta">{delta}</p> : null}
      {source ? <p className="stat-source">{source}</p> : null}
    </div>
  )
}
