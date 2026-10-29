import { useEffect, useState } from 'react'

const QUERY = '(max-width: 640px)'

/** True at phone width. The charts are drawn in a fixed coordinate space and scaled to the column, so they thin out their labels there. */
export function useNarrow(): boolean {
  const supported = typeof window !== 'undefined' && typeof window.matchMedia === 'function'
  const [narrow, setNarrow] = useState(() => (supported ? window.matchMedia(QUERY).matches : false))
  useEffect(() => {
    if (!supported) return
    const mq = window.matchMedia(QUERY)
    const on = () => setNarrow(mq.matches)
    on()
    mq.addEventListener?.('change', on)
    return () => mq.removeEventListener?.('change', on)
  }, [supported])
  return narrow
}
