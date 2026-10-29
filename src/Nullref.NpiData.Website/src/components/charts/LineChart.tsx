import { useRef, useState } from 'react'
import type { KeyboardEvent } from 'react'
import { formatCompact, formatFull, labelStep, niceTicks, slotClass } from '../../lib/chartScale'
import { ChartTooltip } from './ChartTooltip'
import { useChartTooltip } from './useChartTooltip'
import { useNarrow } from '../../lib/useNarrow'
import { Legend } from './Legend'

export interface LineSeries {
  name: string
  /** One value per x label; null leaves a gap. */
  values: readonly (number | null)[]
}

export interface LineChartProps {
  /** X labels, e.g. months as "Jan 2026". */
  labels: readonly string[]
  /** One series uses the primary color; two use chart slots 1 and 2. More than two is not drawn. */
  series: readonly LineSeries[]
  unit?: string
  maxLabels?: number
}

const W = 600
const H = 250
const M = { top: 16, right: 96, bottom: 38, left: 64 }

/** Change over time: 1 or 2 lines, a crosshair with a tooltip on hover, tap or the arrow keys, and direct labels at the line ends. */
export function LineChart({ labels, series, unit = '', maxLabels = 8 }: LineChartProps) {
  const narrow = useNarrow()
  const lines = series.slice(0, 2)
  const wrap = useRef<HTMLDivElement>(null)
  const svg = useRef<SVGSVGElement>(null)
  const { tip, show, hide } = useChartTooltip()
  const [cursor, setCursor] = useState<number | null>(null)
  const all = lines.flatMap((l) => l.values.filter((v): v is number => v !== null))
  const ticks = niceTicks(Math.max(0, ...all))
  const top = ticks[ticks.length - 1]
  const iw = W - M.left - M.right
  const ih = H - M.top - M.bottom
  const n = labels.length
  const x = (i: number) => M.left + (n > 1 ? (i / (n - 1)) * iw : iw / 2)
  const y = (v: number) => M.top + ih - (top > 0 ? (v / top) * ih : 0)
  const step = labelStep(n, narrow ? Math.min(maxLabels, 4) : maxLabels)
  const single = lines.length === 1
  const cls = (i: number) => (single ? 'primary' : slotClass(i))

  const path = (vals: readonly (number | null)[]) => {
    let d = ''
    let pen = false
    vals.forEach((v, i) => {
      if (v === null) {
        pen = false
        return
      }
      d += `${pen ? 'L' : 'M'}${x(i).toFixed(1)} ${y(v).toFixed(1)}`
      pen = true
    })
    return d
  }
  const textAt = (i: number) => `${labels[i]}: ${lines.map((l) => `${l.name} ${l.values[i] === null || l.values[i] === undefined ? 'no data' : formatFull(l.values[i] as number)}`).join(', ')}${unit ? ` ${unit}` : ''}`
  const move = (i: number) => {
    const clamped = Math.max(0, Math.min(n - 1, i))
    setCursor(clamped)
    const marker = svg.current?.querySelector(`[data-cursor-anchor]`)
    if (marker) show(textAt(clamped), marker, wrap.current)
  }
  const onPointer = (e: React.PointerEvent<SVGRectElement>) => {
    const box = svg.current?.getBoundingClientRect()
    if (!box || n === 0) return
    const px = ((e.clientX - box.left) / box.width) * W
    const i = n > 1 ? Math.round(((px - M.left) / iw) * (n - 1)) : 0
    const clamped = Math.max(0, Math.min(n - 1, i))
    setCursor(clamped)
    // The anchor moves with the cursor on the next render, so position from the data instead of the DOM.
    if (wrap.current && box) {
      const sx = (x(clamped) / W) * box.width
      show(textAt(clamped), { getBoundingClientRect: () => ({ left: box.left + sx, top: box.top + (M.top / H) * box.height, width: 0, height: 0 }) } as unknown as Element, wrap.current)
    }
  }
  const onKey = (e: KeyboardEvent) => {
    if (e.key === 'ArrowRight') move((cursor ?? -1) + 1)
    else if (e.key === 'ArrowLeft') move((cursor ?? n) - 1)
    else if (e.key === 'Escape') {
      setCursor(null)
      hide()
    } else return
    e.preventDefault()
  }
  const dir = lines.length <= 4

  return (
    <div className="chart-wrap" ref={wrap}>
      <svg
        ref={svg}
        viewBox={`0 0 ${W} ${H}`}
        className="chart-svg chart-focusable"
        role="img"
        tabIndex={0}
        aria-label={`Line chart of ${lines.map((l) => l.name).join(' and ')}, ${n} points. Use the arrow keys to read values.`}
        onKeyDown={onKey}
        onBlur={() => {
          setCursor(null)
          hide()
        }}
      >
        {ticks.map((t) => (
          <g key={t}>
            <line className="chart-grid" x1={M.left} x2={W - M.right} y1={y(t)} y2={y(t)} />
            <text x={M.left - 6} y={y(t) + 4} textAnchor="end">
              {formatCompact(t)}
            </text>
          </g>
        ))}
        <line className="chart-axis" x1={M.left} x2={W - M.right} y1={y(0)} y2={y(0)} />
        {labels.map((l, i) =>
          i % step === 0 ? (
            <text key={`${l}-${i}`} x={x(i)} y={H - 8} textAnchor="middle">
              {l}
            </text>
          ) : null,
        )}
        {cursor !== null ? <line className="chart-axis" x1={x(cursor)} x2={x(cursor)} y1={M.top} y2={y(0)} data-cursor-anchor="" /> : null}
        {lines.map((l, li) => {
          const lastIdx = l.values.reduce<number>((acc, v, i) => (v !== null ? i : acc), -1)
          const last = lastIdx >= 0 ? (l.values[lastIdx] as number) : null
          return (
            <g key={l.name}>
              <path className={`chart-line chart-stroke-${cls(li)}`} d={path(l.values)} />
              {cursor !== null && l.values[cursor] !== null && l.values[cursor] !== undefined ? (
                <circle className={`chart-fill-${cls(li)} chart-mark`} cx={x(cursor)} cy={y(l.values[cursor] as number)} r="5" />
              ) : null}
              {dir && last !== null ? (
                <text className="chart-value" x={x(lastIdx) + 8} y={y(last) + 4}>
                  {lines.length > 1 && !narrow ? `${l.name} ${formatCompact(last)}` : formatCompact(last)}
                </text>
              ) : null}
            </g>
          )
        })}
        {/* Larger-than-the-line hit area for pointer and touch. */}
        <rect className="chart-hit" x={M.left} y={M.top} width={iw} height={ih} onPointerMove={onPointer} onPointerDown={onPointer} onPointerLeave={hide} />
      </svg>
      {lines.length > 1 ? <Legend names={lines.map((l) => l.name)} /> : null}
      <ChartTooltip tip={tip} />
    </div>
  )
}
