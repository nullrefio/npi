// Shared capture helpers: browser, DevTools screencast recorder, rendered cursor, localhost guard.
import { chromium } from 'playwright-core'
import fs from 'node:fs'
import path from 'node:path'
import { spawnSync } from 'node:child_process'
import { fileURLToPath } from 'node:url'

const here = path.dirname(fileURLToPath(import.meta.url))
export const root = path.resolve(here, '..')
export const cfg = JSON.parse(fs.readFileSync(path.join(root, 'scenes.json'), 'utf8'))
export const baseUrl = (process.env.DEMO_BASE_URL || cfg.baseUrl).replace(/\/$/, '')
export const outRoot = path.join(root, 'capture', 'out')
const CHROME = process.env.CHROME_PATH || '/opt/pw-browsers/chromium-1194/chrome-linux/chrome'

export const sleep = (ms) => new Promise((r) => setTimeout(r, ms))

export async function launch() {
  const browser = await chromium.launch({
    executablePath: CHROME,
    args: ['--no-sandbox', '--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--hide-scrollbars', '--font-render-hinting=none'],
  })
  const context = await browser.newContext({
    viewport: cfg.viewport,
    deviceScaleFactor: 1,
    acceptDownloads: true,
    colorScheme: 'light',
    reducedMotion: 'no-preference',
  })
  // Light theme (V-D4). The cursor and click ripple are drawn later by Remotion (smooth at 30 fps), not in the page:
  // the DevTools screencast only delivers about 12 fps on a software renderer, which would make a cursor jerky.
  await context.addInitScript(() => {
    try { localStorage.setItem('npi-theme', 'light') } catch {}
  })
  return { browser, context }
}

/** Fails the capture when the page shows the dev host (V2). */
export async function assertNoLocalhost(page, where) {
  const hit = await page.evaluate(() => {
    const re = /localhost|127\.0\.0\.1/i
    if (re.test(document.body.innerText)) return 'text'
    for (const e of document.querySelectorAll('[href],[src],[title],[placeholder],[value]')) {
      for (const a of ['title', 'placeholder', 'value']) if (re.test(e.getAttribute(a) || '')) return a
    }
    return null
  })
  if (hit) throw new Error(`"localhost" is visible (${hit}) in ${where}; see PLAN-demo-video.md V2`)
}

export class Recorder {
  constructor(page, name) {
    this.page = page
    this.name = name
    this.dir = path.join(outRoot, name)
    this.frames = []
    this.paused = false
    this.skipped = 0
    this.pausedAt = 0
    this.last = 0
    this.cursor = []
    this.skew = null
    this.pos = { x: 960, y: 760 }
  }
  now() { return Date.now() / 1000 - this.skipped }
  /** Cursor keyframe: moves to (x, y) over ms, then optionally clicks. Converted to clip time in stop(). */
  logMove(x, y, ms) { this.cursor.push({ type: 'move', w: this.now(), x, y, ms }); this.pos = { x, y } }
  logClick() { this.cursor.push({ type: 'click', w: this.now() }) }
  async start() {
    fs.rmSync(this.dir, { recursive: true, force: true })
    fs.mkdirSync(path.join(this.dir, 'frames'), { recursive: true })
    this.cdp = await this.page.context().newCDPSession(this.page)
    this.cdp.on('Page.screencastFrame', ({ data, metadata, sessionId }) => {
      this.cdp.send('Page.screencastFrameAck', { sessionId }).catch(() => {})
      if (this.paused) return
      if (this.skew === null) this.skew = metadata.timestamp - Date.now() / 1000
      this.frames.push({ t: metadata.timestamp - this.skipped, data })
    })
    this.startWall = Date.now() / 1000
    await this.cdp.send('Page.startScreencast', { format: 'jpeg', quality: 92, everyNthFrame: 1 })
  }
  /** Stop collecting frames while the site loads; the wait is cut out of the clip. */
  pause() {
    if (this.paused) return
    this.paused = true
    this.pausedAt = Date.now() / 1000
  }
  async resume() {
    if (!this.paused) return
    this.skipped += Date.now() / 1000 - this.pausedAt
    this.paused = false
    // Force a repaint so the loaded state becomes a frame even if nothing else moves.
    await this.page.evaluate(() => { const d = document.documentElement; d.style.outline = '1px solid transparent'; requestAnimationFrame(() => { d.style.outline = '' }) })
  }
  async hold(ms) { await sleep(ms) }
  async stop() {
    const endT = Date.now() / 1000 - this.skipped
    await this.cdp.send('Page.stopScreencast').catch(() => {})
    const fr = this.frames
    if (!fr.length) throw new Error(`no frames for ${this.name}`)
    const list = []
    fr.forEach((f, i) => {
      const file = `f${String(i).padStart(5, '0')}.jpg`
      fs.writeFileSync(path.join(this.dir, 'frames', file), Buffer.from(f.data, 'base64'))
      const next = i + 1 < fr.length ? fr[i + 1].t : Math.max(endT, f.t + 0.4)
      list.push(`file 'frames/${file}'\nduration ${Math.max(0.001, next - f.t).toFixed(4)}`)
    })
    list.push(`file 'frames/f${String(fr.length - 1).padStart(5, '0')}.jpg'`)
    fs.writeFileSync(path.join(this.dir, 'list.txt'), list.join('\n') + '\n')
    const out = path.join(root, 'capture', 'out', `${this.name}.mp4`)
    const r = spawnSync('ffmpeg', ['-y', '-loglevel', 'error', '-f', 'concat', '-safe', '0', '-i', path.join(this.dir, 'list.txt'),
      '-vf', `fps=${cfg.fps},format=yuv420p`, '-c:v', 'libx264', '-crf', '10', '-preset', 'medium', '-movflags', '+faststart', out], { encoding: 'utf8' })
    if (r.status !== 0) throw new Error('ffmpeg failed: ' + r.stderr)
    fs.rmSync(path.join(this.dir, 'frames'), { recursive: true, force: true })
    // Cursor events to clip time (0 = first frame).
    const t0 = fr[0].t
    this.cursorOut = this.cursor.map((e) => ({ ...e, t: Math.max(0, e.w + this.skew - t0), w: undefined, ms: e.ms ? e.ms / 1000 : undefined }))
    const dur = parseFloat(spawnSync('ffprobe', ['-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', out], { encoding: 'utf8' }).stdout)
    return { file: out, seconds: dur, frames: fr.length, cursor: this.cursorOut }
  }
}

// ---- interaction helpers (all visible: a rendered cursor moves, then the real event fires) ----
export async function center(loc) {
  await loc.scrollIntoViewIfNeeded()
  const b = await loc.boundingBox()
  if (!b) throw new Error('element has no box')
  return { x: b.x + b.width / 2, y: b.y + b.height / 2, box: b }
}
export async function moveTo(rec, loc, ms = 800, dx = 0, dy = 0) {
  const c = await center(loc)
  rec.logMove(c.x + dx, c.y + dy, ms)
  await sleep(ms)
  return c
}
export async function clickOn(rec, loc, ms = 800, { cut = false } = {}) {
  await moveTo(rec, loc, ms)
  rec.logClick()
  await sleep(120)
  // cut: the click starts a load; stop recording first so the empty/loading frames never reach the clip.
  if (cut) rec.pause()
  await loc.click()
}
export async function typeSlow(rec, loc, text, delay = 60) {
  await clickOn(rec, loc, 600)
  await rec.page.keyboard.type(text, { delay })
}
export async function smoothScroll(page, y, ms = 1500) {
  await page.evaluate(([to, d]) => new Promise((res) => {
    const from = window.scrollY, t0 = performance.now()
    const ease = (t) => (t < 0.5 ? 2 * t * t : 1 - Math.pow(-2 * t + 2, 2) / 2)
    const step = (now) => {
      const t = Math.min(1, (now - t0) / d)
      window.scrollTo(0, from + (to - from) * ease(t))
      if (t < 1) requestAnimationFrame(step); else res()
    }
    requestAnimationFrame(step)
  }), [y, ms])
}
/** Blur everything inside the card whose heading matches, except the heading (V-D6, principle 4). */
export async function blurCard(page, headingText) {
  await page.evaluate((h) => {
    for (const hd of document.querySelectorAll('h2,h3')) {
      if (hd.textContent.trim().toLowerCase() !== h.toLowerCase()) continue
      const card = hd.closest('section, article') || hd.parentElement.parentElement
      for (const c of card.children) if (!c.contains(hd) && c !== hd) c.style.filter = 'blur(9px)'
      for (const c of card.querySelectorAll('dl, table, p, div')) if (!c.contains(hd) && !hd.contains(c)) c.style.filter = 'blur(9px)'
    }
  }, headingText)
}
export function writeMeta(name, meta) {
  fs.writeFileSync(path.join(outRoot, `${name}.json`), JSON.stringify(meta, null, 2))
}
