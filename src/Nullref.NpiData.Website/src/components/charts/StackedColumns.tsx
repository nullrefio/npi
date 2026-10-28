import { useRef } from 'react'
import { formatCompact, formatFull, labelStep, niceTicks, slotClass } from '../../lib/chartScale'
import { ChartTooltip } from './ChartTooltip'
import { useChartTooltip } from './useChartTooltip'
import { Legend } from './Legend'

export interface StackedColumn {
  label: string
  /** One value per series, in the order of `series`. */
  values: readonly number[]
}

export interface StackedColumnsProps {
  /** Two or three segment names, in slot order (blue, orange, aqua). More than three is rejected: the chart uses the first three. */
  series: readonly string[]
  columns: readonly StackedColumn[]
  unit?: string
  maxLabels?: number
}

const W = 600
const H = 240
const M = { top: 16, right: 8, bottom: 28, left: 44 }

/** Parts of a whole over time: stacked columns with at most three segments, a 2 px surface gap between segments, and a legend. */
export function StackedColumns({ series, columns, unit = '', maxLabels = 12 }: StackedColumnsProps) {
  const names = series.slice(0, 3)
  const wrap = useRef<HTMLDivElement>(null)
  const { tip, show, hide } = useChartTooltip()
  const totals = columns.map((c) => names.reduce((s, _, i) => s + (c.values[i] ?? 0), 0))
  const ticks = niceTicks(Math.max(0, ...totals))
  const top = ticks[ticks.length - 1]
  const iw = W - M.left - M.right
  const ih = H - M.top - M.bottom
  const slot = columns.length > 0 ? iw / columns.length : iw
  const bw = Math.max(4, Math.min(48, slot - 6))
  const scale = (v: number) => (top > 0 ? (v / top) * ih : 0)
  const base = M.top + ih
  const step = labelStep(columns.length, maxLabels)
  return (
    <div className="chart-wrap" ref={wrap}>
      <svg viewBox={`0 0 ${W} ${H}`} className="chart-svg" role="img" aria-label={`Stacked column chart of ${names.join(', ')}, ${columns.length} columns`}>
        {ticks.map((t) => (
          <g key={t}>
            <line className="chart-grid" x1={M.left} x2={W - M.right} y1={base - scale(t)} y2={base - scale(t)} />
            <text x={M.left - 6} y={base - scale(t) + 4} textAnchor="end">
              {formatCompact(t)}
            </text>
          </g>
        ))}
        <line className="chart-axis" x1={M.left} x2={W - M.right} y1={base} y2={base} />
        {columns.map((c, ci) => {
          const x = M.left + ci * slot + (slot - bw) / 2
          const text = `${c.label}: ${names.map((n, i) => `${n} ${formatFull(c.values[i] ?? 0)}`).join(', ')}${unit ? ` ${unit}` : ''}`
          return (
            <g key={`${c.label}-${ci}`}>
              {names.map((n, i) => {
                const v = c.values[i] ?? 0
                const h = scale(v)
                const below = names.slice(0, i).reduce((a, _, k) => a + (c.values[k] ?? 0), 0)
                const y = base - scale(below) - h
                if (h <= 0) return null
                // The 2 px surface gap is a stroke in the surface color, so segments never touch.
                return <rect key={n} className={`chart-fill-${slotClass(i)} chart-mark`} x={x} y={y} width={bw} height={h} />
              })}
              <rect
                className="chart-hit chart-focusable"
                x={M.left + ci * slot}
                y={M.top}
                width={slot}
                height={ih}
                tabIndex={0}
                role="img"
                aria-label={text}
                onPointerEnter={(e) => show(text, e.currentTarget, wrap.current)}
                onPointerDown={(e) => show(text, e.currentTarget, wrap.current)}
                onPointerLeave={hide}
                onFocus={(e) => show(text, e.currentTarget, wrap.current)}
                onBlur={hide}
              />
              {ci % step === 0 ? (
                <text x={x + bw / 2} y={H - 8} textAnchor="middle">
                  {c.label}
                </text>
              ) : null}
            </g>
          )
        })}
      </svg>
      <Legend names={names} />
      <ChartTooltip tip={tip} />
    </div>
  )
}
