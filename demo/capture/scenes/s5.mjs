// Scene 5, PDF: a real download. The click and the "Building PDF…" state are recorded; the saved file is checked
// and rasterized (pdftoppm, 2x) for Remotion; it is never opened in Chrome's viewer.
import fs from 'node:fs'
import path from 'node:path'
import { spawnSync } from 'node:child_process'
import { baseUrl, cfg, outRoot, assertNoLocalhost, clickOn, blurCard } from '../lib.mjs'
export async function run({ page, rec }) {
  const dir = path.join(outRoot, 'pdf')
  fs.rmSync(dir, { recursive: true, force: true })
  fs.mkdirSync(dir, { recursive: true })
  rec.pause()
  await page.goto(`${baseUrl}/provider/${cfg.organization.npi}`, { waitUntil: 'domcontentloaded' })
  await page.getByRole('button', { name: 'Download PDF' }).waitFor({ timeout: 90000 })
  await page.evaluate(() => document.fonts.ready)
  await blurCard(page, 'Authorized official') // a named person (principle 4)
  await assertNoLocalhost(page, 's5')
  await rec.resume()
  await rec.hold(900)
  const btn = page.getByRole('button', { name: /PDF/ })
  const dl = page.waitForEvent('download', { timeout: 60000 })
  await clickOn(rec, btn, 900)
  await rec.hold(1300) // shows the busy state and any toast
  const download = await dl
  const file = path.join(dir, 'provider.pdf')
  await download.saveAs(file)
  await rec.hold(1500)
  // Verify the file (V2): valid PDF, at least one page, the NPI and "nullref.io" are in it.
  const text = spawnSync('pdftotext', ['-layout', file, '-'], { encoding: 'utf8' }).stdout
  const info = spawnSync('pdfinfo', [file], { encoding: 'utf8' }).stdout
  const pages = parseInt((info.match(/Pages:\s+(\d+)/) || [])[1] || '0', 10)
  if (!pages) throw new Error('downloaded file is not a valid PDF')
  if (!text.includes(cfg.organization.npi)) throw new Error('PDF does not contain the NPI')
  if (!/nullref\.io/i.test(text)) throw new Error('PDF footer "nullref.io" not found')
  spawnSync('pdftoppm', ['-r', '144', '-png', file, path.join(dir, 'page')])
  // The PDF prints the authorized official's name: blur the value area of that section in the page image (principle 4).
  const bbox = spawnSync('pdftotext', ['-bbox', '-f', '1', '-l', '1', file, '-'], { encoding: 'utf8' }).stdout
  const words = [...bbox.matchAll(/<word xMin="([\d.]+)" yMin="([\d.]+)" xMax="([\d.]+)" yMax="([\d.]+)">([^<]*)<\/word>/g)].map((m) => ({ x0: +m[1], y0: +m[2], x1: +m[3], y1: +m[4], t: m[5] }))
  const head = words.find((w) => w.t.toUpperCase() === 'OFFICIAL')
  const next = words.find((w) => w.t.toUpperCase() === 'SPECIALTIES' && head && w.y0 > head.y0)
  if (head && next) {
    const k = 2 // 144 dpi / 72
    const x = Math.round(150 * k), y = Math.round(head.y1 * k + 6), w = Math.round(480 * k) , h = Math.round((next.y0 - head.y1) * k - 22)
    const png = path.join(dir, 'page-1.png'), tmp = path.join(dir, 'tmp.png')
    const r = spawnSync('ffmpeg', ['-y', '-loglevel', 'error', '-i', png, '-filter_complex', `[0]split[a][b];[b]crop=${w}:${h}:${x}:${y},boxblur=16:3[c];[a][c]overlay=${x}:${y}`, tmp], { encoding: 'utf8' })
    if (r.status !== 0) throw new Error('blur failed: ' + r.stderr)
    fs.renameSync(tmp, png)
  } else throw new Error('could not locate the authorized official section in the PDF to blur it')
  const pngs = fs.readdirSync(dir).filter((f) => f.endsWith('.png')).sort()
  fs.writeFileSync(path.join(dir, 'text.txt'), text)
  return { pdf: { pages, pngs, file: 'provider.pdf', filename: download.suggestedFilename() } }
}
