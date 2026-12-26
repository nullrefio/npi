import React from 'react'
import { AbsoluteFill, Freeze, Img, OffthreadVideo, Sequence, interpolate, staticFile, useCurrentFrame } from 'remotion'
import { COLORS, FPS, caps, man } from './data'
import { Cursor, Rect, TitleCard, camera, clamp01, ease, viewFor } from './components'

const W = 1920, H = 1080
const lerp = (a: number, b: number, p: number) => a + (b - a) * p

/** A recorded clip with the rendered cursor, an optional zoom onto a rect after the last click, and a slow push-in. */
export const VideoScene: React.FC<{ name: string; frames: number; zoom?: boolean; clipFrom?: number }> = ({ name, frames }) => {
  const f = useCurrentFrame()
  const m = man.scenes[name]
  const dur = frames / FPS
  const rate = Math.min(1.9, Math.max(1, m.seconds / dur))
  const t = f / FPS
  const tClip = t * rate
  const endFrame = Math.max(1, Math.floor((m.seconds * FPS) / rate) - 3)
  const fv = Math.min(f, endFrame)
  let s = 1 + 0.025 * clamp01(t / dur), tx = 0, ty = 0
  if (m.zoom) {
    const clicks = (m.cursor as any[]).filter((e) => e.type === 'click')
    const last = clicks.length ? clicks[clicks.length - 1].t : 0
    const t0 = last / rate + 0.6
    const p = ease(clamp01((t - t0) / 1.1))
    const v = viewFor(m.zoom as Rect, W, H, 0.82, 1.7)
    s = lerp(1, v.s, p); tx = lerp(0, v.tx, p); ty = lerp(0, v.ty, p)
  }
  return (
    <AbsoluteFill style={{ background: '#fff', overflow: 'hidden' }}>
      <div style={{ position: 'absolute', left: 0, top: 0, width: W, height: H, transformOrigin: '0 0', transform: `translate(${tx}px,${ty}px) scale(${s})` }}>
        <Freeze frame={fv}>
          <OffthreadVideo src={staticFile(`clips/${name}.mp4`)} playbackRate={rate} muted style={{ width: W, height: H }} />
        </Freeze>
        <Cursor events={m.cursor} t={tClip} />
      </div>
    </AbsoluteFill>
  )
}

const union = (rs: Rect[]): Rect => {
  const x0 = Math.min(...rs.map((r) => r.x)), y0 = Math.min(...rs.map((r) => r.y))
  const x1 = Math.max(...rs.map((r) => r.x + r.w)), y1 = Math.max(...rs.map((r) => r.y + r.h))
  return { x: x0, y: y0, w: x1 - x0, h: y1 - y0 }
}
const panel = (prefix: string): Rect => {
  const k = Object.keys(man.profile.panels).find((n) => n.startsWith(prefix))
  if (!k) throw new Error(`panel not found: ${prefix}`)
  return man.profile.panels[k]
}
const pad = (r: Rect, p: number): Rect => ({ x: r.x - p, y: r.y - p, w: r.w + 2 * p, h: r.h + 2 * p })
const HEADER = Math.ceil(man.profile?.headerHeight || 66)

const PageStill: React.FC<{ s: number; tx: number; ty: number; children?: React.ReactNode }> = ({ s, tx, ty, children }) => (
  <AbsoluteFill style={{ background: COLORS.ground, overflow: 'hidden' }}>
    {/* The page layer is clipped below the header so the page's own copy of the header never shows through. */}
    <div style={{ position: 'absolute', left: 0, top: HEADER, width: W, height: H - HEADER, overflow: 'hidden' }}>
      <div style={{ position: 'absolute', left: 0, top: -HEADER, width: man.profile.width, height: man.profile.height, transformOrigin: '0 0', transform: `translate(${tx}px,${ty}px) scale(${s})` }}>
        <Img src={staticFile('clips/profile-page.png')} style={{ width: man.profile.width, height: man.profile.height, display: 'block' }} />
        {children}
      </div>
    </div>
    <Img src={staticFile('clips/profile-header.png')} style={{ position: 'absolute', left: 0, top: 0, width: W, height: HEADER }} />
  </AbsoluteFill>
)

/** Scene 3: the hero. The full-page screenshot is scrolled and zoomed smoothly, panel by panel. */
export const ProfileScene: React.FC<{ frames: number }> = ({ frames }) => {
  const f = useCurrentFrame()
  const k = frames / FPS / 11
  const col = union([panel('Practice location'), panel('Organization details')])
  const hero: Rect = { x: col.x, y: 96, w: col.w, h: 500 }
  const top = union([panel('Practice location'), panel('Mailing address'), panel('Authorized official'), panel('Organization details')])
  const history = union([panel('Registry history'), panel('Specialties and licenses')])
  const medicare = union([panel('Medicare'), panel('Practice activity')])
  const area = union([panel('Health professional shortage areas'), panel('Area context')])
  const keys = [[0, hero], [1.5, hero], [2.5, top], [3.8, top], [4.8, history], [6.1, history], [7.1, medicare], [8.4, medicare], [9.4, area], [11, area]].map(([t, rect]) => ({ t: (t as number) * k, rect: pad(rect as Rect, 24) }))
  const v = camera(keys, f / FPS, W, H, 0.94, 1.6, HEADER)
  return <PageStill s={v.s} tx={v.tx} ty={Math.min(v.ty, HEADER * (1 - v.s))} />
}

/** Scene 4: the dated source lines, outlined and zoomed one panel at a time. */
export const SourcesScene: React.FC<{ frames: number }> = ({ frames }) => {
  const f = useCurrentFrame()
  const t = f / FPS
  const D = frames / FPS
  const srcs: any[] = man.profile.sources
  const find = (needle: string) => srcs.find((x) => x.text.includes(needle) && !x.text.includes('0001'))
  const stops = [
    { p: panel('Medicare'), s: find('Medicare Public Provider Enrollment') },
    { p: panel('Practice activity'), s: find('Physician & Other') },
    { p: panel('Health professional shortage areas'), s: find('HRSA Health Professional') },
  ]
  const n = stops.length, step = D / n
  const keys: { t: number; rect: Rect }[] = []
  stops.forEach((st, i) => {
    keys.push({ t: i * step + (i === 0 ? 0 : step * 0.28), rect: pad(st.p, 30) })
    keys.push({ t: (i + 1) * step - 0.05, rect: pad(st.p, 30) })
  })
  const v = camera(keys, t, W, H, 0.92, 2.1, HEADER)
  return (
    <PageStill s={v.s} tx={v.tx} ty={Math.min(v.ty, HEADER * (1 - v.s))}>
      {stops.map((st, i) => {
        if (!st.s) return null
        const a = clamp01((t - (i * step + step * 0.45)) / 0.3)
        return <div key={i} style={{ position: 'absolute', left: st.s.x - 8, top: st.s.y - 6, width: st.s.w + 16, height: st.s.h + 12, border: `3px solid ${COLORS.teal}`, borderRadius: 8, background: 'rgba(10,110,143,0.10)', opacity: a }} />
      })}
    </PageStill>
  )
}

/** Scene 5: the click on Download PDF, then the real downloaded PDF. */
export const PdfScene: React.FC<{ frames: number }> = ({ frames }) => {
  const f = useCurrentFrame()
  const m = man.scenes.s5
  const dur = frames / FPS
  const clicks = (m.cursor as any[]).filter((e) => e.type === 'click')
  const last = clicks.length ? clicks[clicks.length - 1].t : 1
  const natural = Math.min(m.seconds, last + 1.7)
  const tv = Math.min(natural, dur * 0.5)
  const rate = natural / tv
  const vf = Math.round(tv * FPS)
  const D = dur - tv
  const t = f / FPS - tv
  const full: Rect = { x: 0, y: 0, w: 1224, h: 1584 }
  const keys = [
    { t: 0, rect: full }, { t: D * 0.22, rect: full },
    { t: D * 0.42, rect: { x: 0, y: 0, w: 1224, h: 760 } },
    { t: D * 0.6, rect: { x: 0, y: 520, w: 1224, h: 760 } },
    { t: D * 0.8, rect: { x: 0, y: 1180, w: 1224, h: 404 } },
    { t: D, rect: { x: 0, y: 1180, w: 1224, h: 404 } },
  ]
  const v = camera(keys, Math.max(0, t), W, H, 0.94, 1.5, 0)
  const fadeIn = clamp01((f - vf + 8) / 10)
  return (
    <AbsoluteFill style={{ background: '#fff' }}>
      <Sequence durationInFrames={vf + 10}>
        <VideoScenePart rate={rate} frames={vf} />
      </Sequence>
      <Sequence from={vf - 8}>
        <AbsoluteFill style={{ background: '#DCE5EF', opacity: fadeIn, overflow: 'hidden' }}>
          <div style={{ position: 'absolute', left: 0, top: 0, width: 1224, height: 1584, transformOrigin: '0 0', transform: `translate(${v.tx}px,${v.ty}px) scale(${v.s})`, boxShadow: '0 30px 80px rgba(11,37,69,.35)' }}>
            <Img src={staticFile('clips/pdf-page-1.png')} style={{ width: 1224, height: 1584, display: 'block' }} />
          </div>
        </AbsoluteFill>
      </Sequence>
    </AbsoluteFill>
  )
}
const VideoScenePart: React.FC<{ rate: number; frames: number }> = ({ rate }) => {
  const f = useCurrentFrame()
  const m = man.scenes.s5
  const tClip = (f / FPS) * rate
  return (
    <AbsoluteFill style={{ background: '#fff' }}>
      <OffthreadVideo src={staticFile('clips/s5.mp4')} playbackRate={rate} muted style={{ width: W, height: H }} />
      <Cursor events={m.cursor} t={tClip} />
    </AbsoluteFill>
  )
}

export const SceneFor: React.FC<{ id: string; frames: number }> = ({ id, frames }) => {
  switch (id) {
    case 's1': case 's2': case 's7': case 's8': return <VideoScene name={id} frames={frames} />
    case 's6': return <VideoScene name="s6" frames={frames} />
    case 's3': return <ProfileScene frames={frames} />
    case 's4': return <SourcesScene frames={frames} />
    case 's5': return <PdfScene frames={frames} />
    case 's9': return <TitleCard title={caps._closing.title} line={caps._closing.line} />
    default: throw new Error('unknown scene ' + id)
  }
}
