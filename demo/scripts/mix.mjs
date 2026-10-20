// Mixes the per-scene voice-over clips (audio/<Cut>/<scene>.wav) into the silent renders in out/.
//   node scripts/mix.mjs            -> out/npidata-demo-60s-voiced.mp4, ...-30s-voiced.mp4, ...-15s-voiced.mp4, ...-30s-square-voiced.mp4
// Placement: each clip starts 0.2 s into its scene. A clip that runs long is sped up (at most 10%) and may spill
// into the next scene, but never overlaps the previous clip. The closing clip ends 0.3 s before the end of the video.
// The silent renders are left untouched.
import fs from 'node:fs'
import path from 'node:path'
import { spawnSync } from 'node:child_process'
import { fileURLToPath } from 'node:url'

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const scenes = JSON.parse(fs.readFileSync(path.join(root, 'scenes.json'), 'utf8'))
const jobs = [
  { cut: 'Main60', audio: 'Main60', video: 'npidata-demo-60s' },
  { cut: 'Short30', audio: 'Short30', video: 'npidata-demo-30s' },
  { cut: 'Teaser15', audio: 'Teaser15', video: 'npidata-demo-15s' },
  { cut: 'Square30', audio: 'Short30', video: 'npidata-demo-30s-square' },
]
const LEAD = 0.2, GAP = 0.1, TAIL = 0.3, MAX_TEMPO = 1.1, SPILL = 0.4

const run = (cmd, args) => {
  const r = spawnSync(cmd, args, { encoding: 'utf8' })
  if (r.status !== 0) throw new Error(`${cmd} failed: ${r.stderr}`)
  return r.stdout
}
const dur = (f) => parseFloat(run('ffprobe', ['-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', f]))

for (const job of jobs) {
  const src = path.join(root, 'out', `${job.video}.mp4`)
  const total = dur(src)
  const { scenes: order, durations } = scenes.cuts[job.cut]
  const clips = []
  let t = 0
  for (const sc of order) {
    const f = path.join(root, 'audio', job.audio, `${sc}.wav`)
    if (fs.existsSync(f)) clips.push({ sc, f, len: dur(f), scene: t, sceneLen: durations[sc] })
    t += durations[sc]
  }
  // Place the clips; if the schedule overflows the video, speed every clip up a little more (up to MAX_TEMPO overall).
  let report = []
  for (let g = 1; ; g += 0.02) {
    let prevEnd = 0, ok = true
    report = []
    clips.forEach((c, i) => {
      const last = i === clips.length - 1
      c.tempo = Math.min(MAX_TEMPO, Math.max(g, c.len / (c.sceneLen - LEAD + SPILL)))
      let len = c.len / c.tempo
      let start = c.scene + LEAD
      if (last) start = Math.min(start, total - TAIL - len)
      start = Math.max(start, prevEnd + (i ? GAP : 0))
      c.start = start
      prevEnd = start + len
      if (prevEnd > total - 0.05) ok = false
      report.push(`${c.sc}: ${start.toFixed(2)}-${prevEnd.toFixed(2)} s${c.tempo > 1.001 ? ` (x${c.tempo.toFixed(2)})` : ''}`)
    })
    if (ok) break
    if (g >= MAX_TEMPO) throw new Error(`${job.video}: voice-over does not fit; shorten the lines in voiceover.json`)
  }
  const inputs = clips.flatMap((c) => ['-i', c.f])
  const filters = clips.map((c, i) => `[${i + 1}:a]${c.tempo > 1 ? `atempo=${c.tempo.toFixed(4)},` : ''}adelay=${Math.round(c.start * 1000)}:all=1[a${i}]`)
  const mix = `${clips.map((_, i) => `[a${i}]`).join('')}amix=inputs=${clips.length}:normalize=0:dropout_transition=0,loudnorm=I=-16:TP=-1.5:LRA=7,apad,atrim=0:${total}[aout]`
  const out = path.join(root, 'out', `${job.video}-voiced.mp4`)
  run('ffmpeg', ['-y', '-loglevel', 'error', '-i', src, ...inputs, '-filter_complex', [...filters, mix].join(';'),
    '-map', '0:v', '-map', '[aout]', '-c:v', 'copy', '-c:a', 'aac', '-b:a', '192k', '-ar', '48000', '-t', String(total), '-movflags', '+faststart', out])
  console.log(`${path.basename(out)}  ${dur(out).toFixed(2)} s\n  ${report.join('\n  ')}`)
}
