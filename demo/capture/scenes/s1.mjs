// Scene 1, hook: the home hero. (The live home page has no stats strip, so the hook is the hero and a search being typed.)
import { baseUrl, assertNoLocalhost, moveTo, typeSlow } from '../lib.mjs'
export async function run({ page, rec }) {
  rec.pause()
  await page.goto(baseUrl + '/', { waitUntil: 'domcontentloaded' })
  await page.waitForSelector('#home-q')
  await page.evaluate(() => document.fonts.ready)
  await assertNoLocalhost(page, 's1')
  await rec.resume()
  await rec.hold(900)
  await typeSlow(rec, page.locator('#home-q'), 'Kaiser', 90)
  await rec.hold(700)
  await moveTo(rec, page.locator('.search-card-submit'), 700)
  await rec.hold(900)
}
