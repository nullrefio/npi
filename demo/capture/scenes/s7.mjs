// Scene 7, shortage map: pick a state (the map zooms), click a county -> side panel with designations and provider count.
// The live site only has the primary care layer loaded (the others show 0 counties), so the plan's "toggle to Mental health" is not shown.
import { baseUrl, cfg, assertNoLocalhost, clickOn, sleep } from '../lib.mjs'
const STATE = 'Oregon'
export async function run({ page, rec }) {
  rec.pause()
  await page.goto(baseUrl + '/shortage-areas', { waitUntil: 'domcontentloaded' })
  await page.getByText(/counties have a primary care designation/).waitFor({ timeout: 90000 })
  await page.waitForTimeout(2500)
  await page.evaluate(() => document.fonts.ready)
  await assertNoLocalhost(page, 's7')
  const select = page.locator('select').first()
  const canvas = page.locator('canvas').first()
  // Paused pass: find a county in the zoomed state whose panel has a provider count.
  await select.selectOption({ label: STATE })
  await page.waitForTimeout(3500)
  const box = await canvas.boundingBox()
  const grid = [[0.5, 0.45], [0.4, 0.5], [0.6, 0.4], [0.3, 0.45], [0.7, 0.5], [0.5, 0.6], [0.45, 0.35], [0.55, 0.3]]
  let pick = null
  for (const [fx, fy] of grid) {
    const x = box.x + box.width * fx, y = box.y + box.height * fy
    await page.mouse.click(x, y)
    const ok = await page.getByText(/practice here|active providers/i).first().waitFor({ timeout: 25000 }).then(() => true, () => false)
    if (ok) { pick = { x, y }; break }
  }
  if (!pick) throw new Error('no county with a provider count was found')
  await page.keyboard.press('Escape')
  await page.getByRole('button', { name: 'Reset view' }).click()
  await select.selectOption({ label: 'All states' })
  await page.waitForTimeout(2500)
  await page.evaluate(() => window.scrollTo(0, 230))
  await rec.resume()
  await rec.hold(1500)
  const sb = await select.boundingBox()
  rec.logMove(sb.x + sb.width / 2, sb.y + sb.height / 2, 900); await sleep(900)
  rec.logClick(); await sleep(150)
  await select.selectOption({ label: STATE })
  await rec.hold(2600) // the map zooms to the state
  rec.logMove(pick.x, pick.y, 1000); await sleep(1000)
  rec.logClick(); await sleep(150)
  await page.mouse.click(pick.x, pick.y)
  rec.pause()
  await page.getByText(/practice here|active providers/i).first().waitFor({ timeout: 60000 })
  await page.waitForTimeout(800)
  await rec.resume()
  await rec.hold(2600)
}
