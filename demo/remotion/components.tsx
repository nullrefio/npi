import React from 'react'
import { AbsoluteFill, Easing, interpolate, continueRender, delayRender, useCurrentFrame } from 'remotion'
import { COLORS, FPS } from './data'
import { INSTRUMENT_SANS } from './font'

// Instrument Sans, the site's own font, embedded (see font.ts).
export const sans = '"Instrument Sans", system-ui, sans-serif'
const handle = delayRender('fonts')
let done = false
const finish = () => { if (!done) { done = true; continueRender(handle) } }
new FontFace('Instrument Sans', `url(${INSTRUMENT_SANS})`, { weight: '500 700' }).load().then((ff) => { document.fonts.add(ff); finish() }, finish)
setTimeout(finish, 8000)

export const ease = Easing.inOut(Easing.cubic)
export const clamp01 = (x: number) => Math.max(0, Math.min(1, x))

/** Camera: view that centers `rect` (content coordinates) in a viewport, with a margin. */
export type Rect = { x: number; y: number; w: number; h: number }
export const viewFor = (r: Rect, vw: number, vh: number, margin = 0.92, maxScale = 3, top = 0) => {
  const s = Math.min((vw * margin) / r.w, ((vh - top) * margin) / r.h, maxScale)
  return { s, tx: vw / 2 - s * (r.x + r.w / 2), ty: top + (vh - top) / 2 - s * (r.y + r.h / 2) }
}
/** keys: [{t (seconds), rect}] -> interpolated view at time t with an ease between keys. */
export const camera = (keys: { t: number; rect: Rect }[], t: number, vw: number, vh: number, margin?: number, maxScale?: number, top?: number) => {
  const views = keys.map((k) => ({ t: k.t, ...viewFor(k.rect, vw, vh, margin, maxScale, top) }))
  if (t <= views[0].t) return views[0]
  for (let i = 0; i < views.length - 1; i++) {
    const a = views[i], b = views[i + 1]
    if (t >= a.t && t <= b.t) {
      const p = ease(clamp01((t - a.t) / Math.max(0.001, b.t - a.t)))
      // interpolate scale in log space so the zoom feels even
      const s = Math.exp(Math.log(a.s) + (Math.log(b.s) - Math.log(a.s)) * p)
      return { t, s, tx: a.tx + (b.tx - a.tx) * p, ty: a.ty + (b.ty - a.ty) * p }
    }
  }
  return views[views.length - 1]
}

/** Cursor position (clip time) from logged keyframes. */
export type CurEvent = { type: 'move' | 'click'; t: number; x?: number; y?: number; ms?: number }
const START = { x: 960, y: 760 }
export const cursorAt = (events: CurEvent[], t: number) => {
  let cur = { ...START }
  for (const e of events) {
    if (e.type !== 'move') continue
    if (t < e.t) break
    const p = clamp01((t - e.t) / (e.ms || 0.5))
    const k = ease(p)
    const next = { x: cur.x + (e.x! - cur.x) * k, y: cur.y + (e.y! - cur.y) * k }
    if (p < 1) return next
    cur = { x: e.x!, y: e.y! }
  }
  return cur
}

export const Cursor: React.FC<{ events: CurEvent[]; t: number }> = ({ events, t }) => {
  if (!events.length) return null
  const p = cursorAt(events, t)
  const clicks = events.filter((e) => e.type === 'click')
  const recent = clicks.find((c) => t >= c.t && t - c.t < 0.5)
  const press = clicks.some((c) => t >= c.t - 0.02 && t - c.t < 0.14)
  const rp = recent ? cursorAt(events, recent.t) : null
  const age = recent ? (t - recent.t) / 0.5 : 0
  return (
    <>
      {rp && (
        <div style={{ position: 'absolute', left: rp.x - 26, top: rp.y - 26, width: 52, height: 52, borderRadius: 52, border: `4px solid ${COLORS.teal}`, opacity: 0.9 * (1 - age), transform: `scale(${0.3 + 1.1 * Easing.out(Easing.cubic)(age)})` }} />
      )}
      <svg width="34" height="34" viewBox="0 0 24 24" style={{ position: 'absolute', left: p.x, top: p.y, transform: `scale(${press ? 0.88 : 1})`, transformOrigin: '3px 2px', filter: 'drop-shadow(0 2px 3px rgba(11,37,69,.35))' }}>
        <path d="M3 2l7.2 18 2.6-7.4L20.4 10z" fill={COLORS.ink} stroke="#fff" strokeWidth="1.6" strokeLinejoin="round" />
      </svg>
    </>
  )
}

export const Caption: React.FC<{ text: string; frames: number; square?: boolean }> = ({ text, frames, square }) => {
  const f = useCurrentFrame()
  if (!text) return null
  const a = interpolate(f, [8, 20, frames - 14, frames - 4], [0, 1, 1, 0], { extrapolateLeft: 'clamp', extrapolateRight: 'clamp' })
  const y = interpolate(f, [8, 20], [14, 0], { extrapolateLeft: 'clamp', extrapolateRight: 'clamp', easing: Easing.out(Easing.cubic) })
  const style: React.CSSProperties = square
    ? { position: 'absolute', left: 60, right: 60, top: 810, display: 'flex', justifyContent: 'center' }
    : { position: 'absolute', left: 0, right: 0, bottom: 58, display: 'flex', justifyContent: 'center' }
  return (
    <div style={{ ...style, opacity: a, transform: `translateY(${y}px)` }}>
      <div style={{ fontFamily: sans, fontWeight: 600, fontSize: square ? 54 : 44, lineHeight: 1.18, color: '#fff', background: 'rgba(11,37,69,0.94)', padding: square ? '22px 34px' : '16px 32px', borderRadius: 16, boxShadow: '0 10px 30px rgba(11,37,69,.35)', maxWidth: square ? 960 : 1500, textAlign: 'center', letterSpacing: -0.2 }}>
        {text}
      </div>
    </div>
  )
}

export const Logo: React.FC<{ size: number }> = ({ size }) => (
  <svg width={size} height={size} viewBox="0 0 64 64">
    <rect width="64" height="64" rx="14" fill="#0b2545" />
    <circle cx="32" cy="32" r="21" fill="none" stroke="#fff" strokeWidth="4" />
    <path d="M24 41V23l16 18V23" fill="none" stroke="#fff" strokeWidth="5" strokeLinecap="round" strokeLinejoin="round" />
  </svg>
)

export const TitleCard: React.FC<{ title: string; line: string }> = ({ title, line }) => {
  const f = useCurrentFrame()
  const a = (d: number) => interpolate(f, [d, d + 14], [0, 1], { extrapolateLeft: 'clamp', extrapolateRight: 'clamp' })
  const up = (d: number) => interpolate(f, [d, d + 18], [18, 0], { extrapolateLeft: 'clamp', extrapolateRight: 'clamp', easing: Easing.out(Easing.cubic) })
  return (
    <AbsoluteFill style={{ background: COLORS.navy, alignItems: 'center', justifyContent: 'center', fontFamily: sans }}>
      <div style={{ display: 'flex', alignItems: 'center', gap: 34, opacity: a(2), transform: `translateY(${up(2)}px)` }}>
        <div style={{ width: 130, height: 130, borderRadius: 30, background: '#fff', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
          <svg width="104" height="104" viewBox="0 0 64 64"><circle cx="32" cy="32" r="21" fill="none" stroke="#0b2545" strokeWidth="4" /><path d="M24 41V23l16 18V23" fill="none" stroke="#0b2545" strokeWidth="5" strokeLinecap="round" strokeLinejoin="round" /></svg>
        </div>
        <div style={{ fontSize: 150, fontWeight: 700, color: '#fff', letterSpacing: -4 }}>{title}</div>
      </div>
      <div style={{ marginTop: 34, fontSize: 52, fontWeight: 500, color: '#BFD3EA', opacity: a(14), transform: `translateY(${up(14)}px)` }}>{line}</div>
    </AbsoluteFill>
  )
}
