// Scene 8, open API: Swagger -> expand an endpoint -> Try it out -> JSON. Uses GET /api/v1/facility/{ccn}: one path
// parameter, a clean form, and a response with no individual's name (the provider endpoint returns the authorized official).
import { baseUrl, assertNoLocalhost, clickOn } from '../lib.mjs'
const CCN = '330024'
export async function run({ page, rec }) {
  rec.pause()
  await page.goto(baseUrl + '/api/swagger/index.html', { waitUntil: 'domcontentloaded' })
  await page.waitForSelector('.opblock', { timeout: 90000 })
  const op = page.locator('.opblock', { has: page.locator(`.opblock-summary-path[data-path="/api/v1/facility/{ccn}"]`) })
  await op.scrollIntoViewIfNeeded()
  await page.evaluate(() => window.scrollBy(0, -300))
  await rec.resume()
  await rec.hold(700)
  await clickOn(rec, op.locator('.opblock-summary'), 800)
  await rec.hold(400)
  await clickOn(rec, op.locator('.try-out__btn'), 700)
  const input = op.locator('tr[data-param-name="ccn"] input')
  await clickOn(rec, input, 600)
  await page.keyboard.type(CCN, { delay: 110 })
  await rec.hold(300)
  await clickOn(rec, op.locator('.execute'), 700, { cut: true })
  await op.locator('.live-responses-table .microlight').first().waitFor({ timeout: 90000 })
  await page.waitForTimeout(600)
  const txt = await op.locator('.responses-wrapper').innerText()
  if (/localhost|127\.0\.0\.1/i.test(txt)) throw new Error('"localhost" is visible in the Swagger response')
  await assertNoLocalhost(page, 's8')
  await op.locator('.live-responses-table').scrollIntoViewIfNeeded()
  await rec.resume()
  await rec.hold(2200)
}
