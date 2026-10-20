import scenesCfg from '../scenes.json'
import captions from '../captions.json'
import manifest from './manifest.json'

export const FPS = 30
export const OVERLAP = 9 // frames: a scene fades in over the end of the previous one
export const cfg = scenesCfg as any
export const caps = captions as any
export const man = manifest as any
export const COLORS = { navy: '#0B2545', ink: '#0E1B2C', teal: '#0A6E8F', ground: '#F3F6FA', white: '#FFFFFF' }

export type CutName = 'Main60' | 'Short30' | 'Teaser15' | 'Square30'
export const cutFrames = (name: CutName) => {
  const c = cfg.cuts[name]
  const total = c.scenes.reduce((a: number, s: string) => a + Math.round(c.durations[s] * FPS), 0)
  return total
}
