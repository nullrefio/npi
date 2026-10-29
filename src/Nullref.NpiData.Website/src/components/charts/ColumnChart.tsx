import { useRef } from 'react'
import { formatCompact, formatFull, labelStep, niceTicks } from '../../lib/chartScale'
import type { LabeledValue } from '../../lib/chartScale'
import { ChartTooltip } from './ChartTooltip'
import { useChartTooltip } from './useChartTooltip'

export interface ColumnChartProps {
  /** Ordered bands or months; the order given is the order drawn. */
  items: readonly LabeledValue[]
  /** Text after the value in the tooltip, e.g. "clinicians". */
  unit?: string
  formatValue?: (value: number) => string
  /** Most x labels to show before skipping some. Default 12. */
  maxLabels?: number
}

const W = 600
const H = 230
const M = { top: 16, right: 8, bottom: 38, left: 64 }

/** A column histogram over ordered bands or months: one series in the primary color, one y-axis, the tallest column labeled. */
export function ColumnChart({ items, unit = '', formatValue = formatCompact, maxLabels = 12 }: ColumnChartProps) {
  const wrap = useRef<HTMLDivElement>(null)
  const { tip, show, hide } = useChartTooltip()
  const max = Math.max(0, ...items.map((i) => i.value))
  const ticks = niceTicks(max)
  const top = ticks[ticks.length - 1]
  const iw = W - M.left - M.right
  const ih = H - M.top - M.bottom
  const slot = items.length > 0 ? iw / items.length : iw
  const bw = Math.max(2, slot - 2)
  const y = (v: number) => M.top + ih - (top > 0 ? (v / top) * ih : 0)
  const step = labelStep(items.length, maxLabels)
  const peak = items.findIndex((i) => i.value === max && max > 0)
  return (
    <div className="chart-wrap" ref={wrap}>
      <svg viewBox={`0 0 ${W} ${H}`} className="chart-svg" role="img" aria-label={`Column chart, ${items.length} columns`}>
        {ticks.map((t) => (
          <g key={t}>
            <line className="chart-grid" x1={M.left} x2={W - M.right} y1={y(t)} y2={y(t)} />
            <text x={M.left - 6} y={y(t) + 4} textAnchor="end">
              {formatCompact(t)}
            </text>
          </g>
        ))}
        <line className="chart-axis" x1={M.left} x2={W - M.right} y1={y(0)} y2={y(0)} />
        {items.map((it, i) => {
          const x = M.left + i * slot + (slot - bw) / 2
          const h = Math.max(it.value > 0 ? 1 : 0, y(0) - y(it.value))
          const text = `${it.label}: ${formatFull(it.value)}${unit ? ` ${unit}` : ''}`
          const r = Math.min(4, bw / 2, h)
          return (
            <g key={`${it.label}-${i}`}>
              {/* Rounded at the data end, square at the baseline: a rounded rect plus a square one covering its lower half. */}
              <rect className="chart-fill-primary" x={x} y={y(it.value)} width={bw} height={h} rx={r} />
              {h > r ? <rect className="chart-fill-primary" x={x} y={y(0) - Math.min(h, r + 1)} width={bw} height={Math.min(h, r + 1)} /> : null}
              <rect
                className="chart-hit chart-focusable"
                x={M.left + i * slot}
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
              {i % step === 0 ? (
                <text x={x + bw / 2} y={H - 8} textAnchor="middle">
                  {it.label}
                </text>
              ) : null}
              {i === peak ? (
                <text className="chart-value" x={x + bw / 2} y={y(it.value) - 4} textAnchor="middle">
                  {formatValue(it.value)}
                </text>
              ) : null}
            </g>
          )
        })}
      </svg>
      <ChartTooltip tip={tip} />
    </div>
  )
}
