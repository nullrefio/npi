import React from 'react'
import { AbsoluteFill, Composition, Sequence, interpolate, useCurrentFrame } from 'remotion'
import { COLORS, CutName, FPS, OVERLAP, caps, cfg, cutFrames } from './data'
import { Caption, Logo, sans } from './components'
import { SceneFor } from './scenes'

const Cut: React.FC<{ name: CutName }> = ({ name }) => {
  const c = cfg.cuts[name]
  const square: boolean = !!c.square
  let from = 0
  return (
    <AbsoluteFill style={{ background: COLORS.navy }}>
      {square && (
        <div style={{ position: 'absolute', left: 60, top: 54, display: 'flex', alignItems: 'center', gap: 20, fontFamily: sans, color: '#fff', fontWeight: 700, fontSize: 44 }}>
          <Logo size={64} /> NPI Data
        </div>
      )}
      {c.scenes.map((id: string, i: number) => {
        const frames = Math.round(c.durations[id] * FPS)
        const start = from
        from += frames
        const last = i === c.scenes.length - 1
        return (
          <Sequence key={id} from={start} durationInFrames={frames + (last ? 0 : OVERLAP)}>
            <Fade first={i === 0}>
              {square ? (
                <>
                  <div style={{ position: 'absolute', left: 0, top: 200, width: 1080, height: 608, overflow: 'hidden' }}>
                    <div style={{ width: 1920, height: 1080, transformOrigin: '0 0', transform: 'scale(0.5625)', position: 'relative' }}>
                      <SceneFor id={id} frames={frames} />
                    </div>
                  </div>
                  <Caption text={caps[id]} frames={frames} square />
                </>
              ) : (
                <>
                  <SceneFor id={id} frames={frames} />
                  <Caption text={caps[id]} frames={frames} />
                </>
              )}
            </Fade>
          </Sequence>
        )
      })}
    </AbsoluteFill>
  )
}
const Fade: React.FC<{ first: boolean; children: React.ReactNode }> = ({ first, children }) => {
  const f = useCurrentFrame()
  const o = first ? 1 : interpolate(f, [0, OVERLAP], [0, 1], { extrapolateRight: 'clamp' })
  return <AbsoluteFill style={{ opacity: o }}>{children}</AbsoluteFill>
}

export const Root: React.FC = () => (
  <>
    {(['Main60', 'Short30', 'Teaser15', 'Square30'] as CutName[]).map((n) => (
      <Composition key={n} id={n} component={Cut} defaultProps={{ name: n }} durationInFrames={cutFrames(n)} fps={FPS} width={n === 'Square30' ? 1080 : 1920} height={n === 'Square30' ? 1080 : 1080} />
    ))}
  </>
)
