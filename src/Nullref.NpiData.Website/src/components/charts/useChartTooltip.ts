import { useCallback, useState } from 'react'

export interface TooltipState {
  text: string
  /** Pixels from the left and top of the `.chart-wrap` the tooltip sits in. */
  x: number
  y: number
}

/**
 * Tooltip state for a chart. `show` takes the element the pointer or focus is on and positions the tooltip above it, relative to the
 * chart's wrapper; touch taps arrive as pointer events, so a tap shows it too.
 */
export function useChartTooltip() {
  const [tip, setTip] = useState<TooltipState | null>(null)
  const show = useCallback((text: string, target: Element, wrap: Element | null) => {
    if (!wrap) return
    const t = target.getBoundingClientRect()
    const w = wrap.getBoundingClientRect()
    setTip({ text, x: t.left - w.left + t.width / 2, y: t.top - w.top })
  }, [])
  const hide = useCallback(() => setTip(null), [])
  return { tip, show, hide }
}
