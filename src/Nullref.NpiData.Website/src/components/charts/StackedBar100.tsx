import { useRef } from 'react'
import { formatFull, formatPercent, slotClass } from '../../lib/chartScale'
import type { LabeledValue } from '../../lib/chartScale'
import { ChartTooltip } from './ChartTooltip'
import { useChartTooltip } from './useChartTooltip'
import { Legend } from './Legend'

export interface StackedBar100Props {
  /** Parts of one whole at one moment, in slot order. Zero parts are kept in the legend but draw no segment. */
  segments: readonly LabeledValue[]
  unit?: string
}

/** One 100% stacked bar (never a pie): segments with a 2 px gap, percent labels in ink where they fit, and a legend with the counts. */
export function StackedBar100({ segments, unit = '' }: StackedBar100Props) {
  const parts = segments.slice(0, 6)
  const total = parts.reduce((s, p) => s + p.value, 0)
  const wrap = useRef<HTMLDivElement>(null)
  const { tip, show, hide } = useChartTooltip()
  const starts = parts.map((_, i) => (total > 0 ? (parts.slice(0, i).reduce((a, x) => a + x.value, 0) / total) * 100 : 0))
  return (
    <div className="chart-wrap" ref={wrap}>
      <svg height="36" width="100%" className="chart-svg chart-svg-px" role="img" aria-label={`100% bar: ${parts.map((p) => `${p.label} ${formatPercent(p.value, total)}`).join(', ')}`}>
        {parts.map((p, i) => {
          const pct = total > 0 ? (p.value / total) * 100 : 0
          const start = starts[i]
          if (pct <= 0) return null
          const text = `${p.label}: ${formatFull(p.value)}${unit ? ` ${unit}` : ''} (${formatPercent(p.value, total)})`
          return (
            <g key={p.label}>
              <rect
                className={`chart-fill-${slotClass(i)} chart-mark chart-focusable`}
                x={`${start}%`}
                y="4"
                width={`${pct}%`}
                height="28"
                tabIndex={0}
                role="img"
                aria-label={text}
                onPointerEnter={(e) => show(text, e.currentTarget, wrap.current)}
                onPointerDown={(e) => show(text, e.currentTarget, wrap.current)}
                onPointerLeave={hide}
                onFocus={(e) => show(text, e.currentTarget, wrap.current)}
                onBlur={hide}
              />
              {pct >= 12 ? (
                <text className="chart-value" x={`${start + pct / 2}%`} y="23" textAnchor="middle" pointerEvents="none">
                  {formatPercent(p.value, total)}
                </text>
              ) : null}
            </g>
          )
        })}
      </svg>
      <Legend names={parts.map((p) => p.label)} formatName={(n, i) => `${n}: ${formatFull(parts[i].value)} (${formatPercent(parts[i].value, total)})`} />
      <ChartTooltip tip={tip} />
    </div>
  )
}
