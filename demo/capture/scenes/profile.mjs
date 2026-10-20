// Scenes 3 and 4 share one still capture: a full-page screenshot of the provider page plus the page rects of every
// panel and every dated source line. Remotion scrolls and zooms the image smoothly (30 fps) instead of recording a
// 12 fps screencast of a scroll. `mode: 'still'` tells run.mjs there is no video for this one.
import fs from 'node:fs'
import path from 'node:path'
import { baseUrl, cfg, outRoot, assertNoLocalhost, blurCard, writeMeta } from '../lib.mjs'
export const mode = 'still'
export async function run({ page }) {
  await page.goto(`${baseUrl}/provider/${cfg.organization.npi}`, { waitUntil: 'domcontentloaded' })
  await page.getByRole('heading', { name: /Sources for this page/ }).waitFor({ timeout: 90000 })
  await page.evaluate(() => document.fonts.ready)
  await blurCard(page, 'Authorized official') // a named person: never legible (principle 4)
  await assertNoLocalhost(page, 'profile')
  await page.waitForTimeout(500)
  const dir = path.join(outRoot, 'profile')
  fs.mkdirSync(dir, { recursive: true })
  const info = await page.evaluate(() => {
    const abs = (r) => ({ x: r.left + scrollX, y: r.top + scrollY, w: r.width, h: r.height })
    const hdr = document.querySelector('header')
    const panels = {}
    for (const h of document.querySelectorAll('h2')) {
      const t = h.textContent.trim()
      const card = h.closest('section, article') || h.parentElement
      panels[t] = abs(card.getBoundingClientRect())
    }
    const sources = [...document.querySelectorAll('p,small,div,span')]
      .filter((e) => e.children.length < 4 && /^Source:/.test(e.textContent.trim()) && /as of [A-Z][a-z]{2} \d/.test(e.textContent))
      .map((e) => ({ text: e.textContent.trim().slice(0, 140), ...abs(e.getBoundingClientRect()) }))
    return { width: document.documentElement.clientWidth, height: document.documentElement.scrollHeight, headerPosition: hdr ? getComputedStyle(hdr).position : null, headerHeight: hdr ? hdr.getBoundingClientRect().height : 0, panels, sources }
  })
  await page.screenshot({ path: path.join(dir, 'page.png'), fullPage: true })
  await page.screenshot({ path: path.join(dir, 'header.png'), clip: { x: 0, y: 0, width: info.width, height: Math.ceil(info.headerHeight) } })
  writeMeta('profile', info)
  return info
}
