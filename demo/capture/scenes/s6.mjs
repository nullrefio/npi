// Scene 6, list check: paste a short list of NPIs (organizations only, so no individual's name appears) -> result table.
import { baseUrl, cfg, assertNoLocalhost, clickOn, moveTo } from '../lib.mjs'
export async function run({ page, rec }) {
  rec.pause()
  await page.goto(baseUrl + '/verify', { waitUntil: 'domcontentloaded' })
  await page.waitForSelector('textarea', { timeout: 90000 })
  await page.evaluate(() => document.fonts.ready)
  await rec.resume()
  await rec.hold(700)
  const ta = page.locator('textarea')
  await clickOn(rec, ta, 800)
  await page.keyboard.type('npi\n' + cfg.verify.npis.join('\n'), { delay: 35 })
  await rec.hold(500)
  await clickOn(rec, page.getByRole('button', { name: 'Check list' }), 800, { cut: true })
  await page.waitForSelector('table', { timeout: 120000 })
  await page.evaluate(() => document.fonts.ready)
  await assertNoLocalhost(page, 's6')
  await page.evaluate(() => document.querySelector('table').scrollIntoView({ block: 'center' }))
  await rec.resume()
  await rec.hold(2800)
  const rect = await page.evaluate(() => { const r = document.querySelector('table').getBoundingClientRect(); return { x: r.x, y: r.y, w: r.width, h: r.height } })
  return { zoom: rect }
}
