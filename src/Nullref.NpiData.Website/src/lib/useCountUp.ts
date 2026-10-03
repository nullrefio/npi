import { useEffect, useState } from 'react'

export const COUNT_UP_MS = 1200

export function prefersReducedMotion(): boolean {
  return (
    typeof window !== 'undefined' &&
    typeof window.matchMedia === 'function' &&
    window.matchMedia('(prefers-reduced-motion: reduce)').matches
  )
}

/** Ease-out: quick at first, settling on the target. `progress` is clamped to 0..1. */
export function countAt(progress: number, target: number): number {
  const p = Math.min(Math.max(progress, 0), 1)
  return Math.round(target * (1 - Math.pow(1 - p, 3)))
}

/**
 * Counts from 0 up to `target` once it is on screen. With reduced motion the target is returned at once and
 * nothing animates.
 */
export function useCountUp(target: number): number {
  const reduced = prefersReducedMotion()
  const [value, setValue] = useState(0)
  useEffect(() => {
    if (reduced) return
    let frame = 0
    const start = performance.now()
    const tick = (now: number) => {
      const progress = (now - start) / COUNT_UP_MS
      setValue(countAt(progress, target))
      if (progress < 1) frame = requestAnimationFrame(tick)
    }
    frame = requestAnimationFrame(tick)
    return () => cancelAnimationFrame(frame)
  }, [target, reduced])
  return reduced ? target : value
}
