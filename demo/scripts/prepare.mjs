// Copies the capture output into public/ and writes remotion/manifest.json (clip lengths, cursor paths, page rects).
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const out = path.join(root, 'capture', 'out')
const pub = path.join(root, 'public')
fs.mkdirSync(path.join(pub, 'clips'), { recursive: true })
const manifest = { scenes: {} }
for (const s of ['s1', 's2', 's5', 's6', 's7', 's8']) {
  const mp4 = path.join(out, `${s}.mp4`), meta = path.join(out, `${s}.json`)
  if (!fs.existsSync(mp4) || !fs.existsSync(meta)) { console.warn(`missing capture for ${s}`); continue }
  fs.copyFileSync(mp4, path.join(pub, 'clips', `${s}.mp4`))
  const m = JSON.parse(fs.readFileSync(meta, 'utf8'))
  manifest.scenes[s] = { seconds: m.seconds, cursor: m.cursor || [], zoom: m.zoom || null, pdf: m.pdf || null }
}
const prof = path.join(out, 'profile')
if (fs.existsSync(path.join(prof, 'page.png'))) {
  fs.copyFileSync(path.join(prof, 'page.png'), path.join(pub, 'clips', 'profile-page.png'))
  fs.copyFileSync(path.join(prof, 'header.png'), path.join(pub, 'clips', 'profile-header.png'))
  manifest.profile = JSON.parse(fs.readFileSync(path.join(out, 'profile.json'), 'utf8'))
}
const pdf = path.join(out, 'pdf', 'page-1.png')
if (fs.existsSync(pdf)) fs.copyFileSync(pdf, path.join(pub, 'clips', 'pdf-page-1.png'))
fs.writeFileSync(path.join(root, 'remotion', 'manifest.json'), JSON.stringify(manifest, null, 1))
console.log('manifest written:', Object.keys(manifest.scenes).join(', '), manifest.profile ? '+ profile' : '')
