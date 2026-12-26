import { useRef } from 'react'
import { Link } from 'react-router-dom'
import { foldOther, formatCompact, formatFull } from '../../lib/chartScale'
import type { LabeledValue } from '../../lib/chartScale'
import { ChartTooltip } from './ChartTooltip'
import { useChartTooltip } from './useChartTooltip'

export interface BarListProps {
  items: readonly LabeledValue[]
  /** Keep this many rows and fold the rest into one "Other" row. Default: no folding. */
  maxItems?: number
  /** Text after the value in the tooltip, e.g. "clinicians". */
  unit?: string
  /** Formats the value at the bar end; defaults to a compact number. */
  formatValue?: (value: number) => string
}

/**
 * A ranked list as horizontal bars: label left (a link when the row has an `href`), value at the bar end. One series, so the primary
 * color; a folded "Other" row is neutral. Bars are rounded at the data end and square at the baseline.
 */
export function BarList({ items, maxItems, unit = '', formatValue = formatCompact }: BarListProps) {
  const folded = maxItems ? foldOther(items, maxItems) : [...items]
  const otherIndex = maxItems && items.length > maxItems ? folded.length - 1 : -1
  const max = Math.max(0, ...folded.map((r) => r.value))
  const wrap = useRef<HTMLDivElement>(null)
  const { tip, show, hide } = useChartTooltip()
  return (
    <div className="chart-wrap" ref={wrap}>
      <ul className="bar-list">
        {folded.map((r, i) => {
          const pct = max > 0 ? Math.max(r.value > 0 ? 1 : 0, (r.value / max) * 100) : 0
          const text = `${r.label}: ${formatFull(r.value)}${unit ? ` ${unit}` : ''}`
          // An "Other" row is neutral whether this list folded it or the caller supplied it as the last row.
          const fill = (i === otherIndex && otherIndex >= 0 && r.label === 'Other') || (r.label === 'Other' && !r.href && i === folded.length - 1) ? 'chart-fill-other' : 'chart-fill-primary'
          return (
            <li key={`${r.label}-${i}`}>
              {r.href ? (
                <Link className="bar-label" to={r.href} title={r.label}>
                  {r.label}
                </Link>
              ) : (
                <span className="bar-label" title={r.label}>
                  {r.label}
                </span>
              )}
              <div style={{ display: 'flex', alignItems: 'center', gap: 8, minWidth: 0 }}>
                <svg
                  height="22"
                  style={{ flex: 1, minWidth: 0 }}
                  role="img"
                  aria-label={text}
                  tabIndex={0}
                  className="chart-focusable"
                  onPointerEnter={(e) => show(text, e.currentTarget, wrap.current)}
                  onPointerDown={(e) => show(text, e.currentTarget, wrap.current)}
                  onPointerLeave={hide}
                  onFocus={(e) => show(text, e.currentTarget, wrap.current)}
                  onBlur={hide}
                >
                  <rect className={fill} x="0" y="3" width={`${pct}%`} height="16" rx="4" />
                  {/* Squares the baseline end of the rounded bar. */}
                  <rect className={fill} x="0" y="3" style={{ width: `min(4px, ${pct}%)` }} height="16" />
                  {/* A larger invisible target than the bar itself. */}
                  <rect className="chart-hit" x="0" y="0" width="100%" height="22" />
                </svg>
                <span className="chart-value-text" style={{ minWidth: 40, textAlign: 'right', fontVariantNumeric: 'tabular-nums', color: 'var(--color-ink)', fontSize: '0.875rem' }}>
                  {formatValue(r.value)}
                </span>
              </div>
            </li>
          )
        })}
      </ul>
      <ChartTooltip tip={tip} />
    </div>
  )
}
