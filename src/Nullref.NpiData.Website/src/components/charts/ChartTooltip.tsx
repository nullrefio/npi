import type { TooltipState } from './useChartTooltip'

export function ChartTooltip({ tip }: { tip: TooltipState | null }) {
  if (!tip) return null
  return (
    <div className="chart-tooltip" role="status" style={{ left: tip.x, top: tip.y }}>
      {tip.text}
    </div>
  )
}
