// One command: npm run render:all  (prepare assets, render every cut, a poster frame and the .srt files)
import fs from 'node:fs'
import path from 'node:path'
import { spawnSync } from 'node:child_process'
import { fileURLToPath } from 'node:url'
const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const cfg = JSON.parse(fs.readFileSync(path.join(root, 'scenes.json'), 'utf8'))
const caps = JSON.parse(fs.readFileSync(path.join(root, 'captions.json'), 'utf8'))
const out = path.join(root, 'out')
fs.mkdirSync(out, { recursive: true })
const run = (cmd, args) => { const r = spawnSync(cmd, args, { cwd: root, stdio: 'inherit', env: process.env }); if (r.status !== 0) { console.error('failed:', cmd, args.join(' ')); process.exit(1) } }
run('node', ['scripts/prepare.mjs'])
// Render in chunks: a single long render can exhaust the render browser's tab; chunks are joined losslessly.
const ENTRY = 'remotion/index.ts'
const files = { Main60: 'npidata-demo-60s.mp4', Short30: 'npidata-demo-30s.mp4', Teaser15: 'npidata-demo-15s.mp4', Square30: 'npidata-demo-30s-square.mp4' }
const only = process.argv.slice(2)
const CHUNK = 240
for (const [id, file] of Object.entries(files)) {
  if (only.length && !only.includes(id)) continue
  const c = cfg.cuts[id]
  const total = c.scenes.reduce((a, s) => a + Math.round(c.durations[s] * 30), 0)
  const parts = path.join(out, 'parts-' + id)
  fs.rmSync(parts, { recursive: true, force: true }); fs.mkdirSync(parts, { recursive: true })
  const list = []
  for (let from = 0, i = 0; from < total; from += CHUNK, i++) {
    const to = Math.min(total - 1, from + CHUNK - 1)
    const part = path.join(parts, `p${String(i).padStart(2, '0')}.mp4`)
    run('npx', ['remotion', 'render', ENTRY, id, part, `--frames=${from}-${to}`, '--codec=h264', '--crf=16', '--pixel-format=yuv420p', '--muted', '--log=error'])
    list.push(`file '${part}'`)
  }
  fs.writeFileSync(path.join(parts, 'list.txt'), list.join('\n') + '\n')
  run('ffmpeg', ['-y', '-loglevel', 'error', '-f', 'concat', '-safe', '0', '-i', path.join(parts, 'list.txt'), '-c', 'copy', '-movflags', '+faststart', path.join(out, file)])
  fs.rmSync(parts, { recursive: true, force: true })
  // .srt next to each cut (captions are burned in; the file is for the site's <track>)
  let t = 0; const lines = []; let n = 1
  const ts = (x) => { const h = Math.floor(x / 3600), m = Math.floor((x % 3600) / 60), s = x % 60; return `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}:${s.toFixed(3).padStart(6, '0').replace('.', ',')}` }
  for (const s of c.scenes) { const d = c.durations[s]; if (caps[s]) lines.push(`${n++}\n${ts(t + 0.3)} --> ${ts(t + d - 0.15)}\n${caps[s]}\n`); t += d }
  fs.writeFileSync(path.join(out, file.replace('.mp4', '.srt')), lines.join('\n'))
}
if (!only.length || only.includes('Main60')) run('npx', ['remotion', 'still', ENTRY, 'Main60', 'out/npidata-demo-poster.png', '--frame=426', '--log=error'])
for (const f of fs.readdirSync(out).filter((f) => f.endsWith('.mp4'))) console.log(f, (fs.statSync(path.join(out, f)).size / 1e6).toFixed(1) + ' MB')
