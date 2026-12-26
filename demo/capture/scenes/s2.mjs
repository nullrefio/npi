// Scene 2, search: popular search chip -> results with the exact count -> one filter section -> page 2.
import { baseUrl, cfg, assertNoLocalhost, clickOn, moveTo, smoothScroll } from '../lib.mjs'
// Results are on screen and no "Updating results" state is left.
async function settled(page) {
  await page.waitForFunction(() => !/Updating results/i.test(document.body.innerText) && document.querySelectorAll('.result').length > 0, null, { timeout: 90000 })
  await page.evaluate(() => document.fonts.ready)
  await page.waitForTimeout(500)
}
export async function run({ page, rec }) {
  rec.pause()
  await page.goto(baseUrl + '/', { waitUntil: 'domcontentloaded' })
  await page.waitForSelector('.search-card')
  await page.evaluate(() => document.fonts.ready)
  await rec.resume()
  await rec.hold(500)
  await clickOn(rec, page.getByText(cfg.search.chip, { exact: true }), 900, { cut: true })
  await page.waitForSelector('a[href^="/provider/"]', { timeout: 90000 })
  await page.waitForSelector('.pager')
  await settled(page)
  await page.evaluate(() => document.fonts.ready)
  await assertNoLocalhost(page, 's2')
  await rec.resume()
  await rec.hold(1300)
  await clickOn(rec, page.locator('summary', { hasText: 'Provider and specialty' }), 800)
  await rec.hold(1100)
  rec.pause()
  await page.evaluate(() => window.scrollTo(0, 1400))
  await rec.resume()
  await rec.hold(500)
  const next = page.locator('.pager a.page-link', { hasText: /^2$/ })
  await clickOn(rec, next, 800, { cut: true })
  await page.waitForFunction(() => /pageNumber=2/.test(location.search))
  await settled(page)
  await page.evaluate(() => window.scrollTo(0, 0))
  await rec.resume()
  await rec.hold(1500)
}
