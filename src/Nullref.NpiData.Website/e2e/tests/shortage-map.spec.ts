import { expect, test } from '@playwright/test'
import type { APIRequestContext } from '@playwright/test'

const API = process.env.E2E_API_URL ?? 'http://localhost:6240/api/v1'

/** A county that has a primary care designation, found through the API so the test does not depend on particular data. */
async function countyWithPrimaryCare(request: APIRequestContext) {
  const res = await request.get(`${API}/shortage-area/county-summary`)
  expect(res.ok()).toBeTruthy()
  const body = (await res.json()) as { items: { countyFips: string; layer: string }[] }
  const county = body.items.find(
    (i) =>
      i.layer === 'PrimaryCare' && !i.countyFips.startsWith('66') && !i.countyFips.startsWith('78'),
  )
  if (!county)
    throw new Error('No county with a primary care designation: load the HRSA HPSA file first')
  return county.countyFips
}

test('the shortage map page loads and shows the map or, without WebGL, the table', async ({
  page,
  request,
}) => {
  await countyWithPrimaryCare(request)
  await page.goto('/shortage-areas')
  await expect(
    page.getByRole('heading', { level: 1, name: 'Health professional shortage areas' }),
  ).toBeVisible()
  await expect(page.getByRole('status')).toContainText('counties have a primary care designation')
  const map = page.locator('.maplibregl-canvas')
  const table = page.getByRole('table')
  await expect(map.or(table).first()).toBeVisible()
})

test('a link to a county opens its panel, and the panel links into the provider search', async ({
  page,
  request,
}) => {
  const fips = await countyWithPrimaryCare(request)
  await page.goto(`/shortage-areas/${fips}`)
  const panel = page.getByRole('complementary')
  await expect(panel.getByRole('heading', { level: 2 })).toBeVisible()
  await expect(panel.getByRole('heading', { name: 'Primary care' })).toBeVisible()
  const find = panel.getByRole('link', { name: 'Find providers in this county' })
  await expect(find).toHaveAttribute('href', `/search?countyFipsFilter=${fips}`)
  await find.click()
  await expect(page).toHaveURL(new RegExp(`countyFipsFilter=${fips}`))
  await expect(page.getByRole('button', { name: new RegExp(`County FIPS: ${fips}`) })).toBeVisible()
})

test('the layer is kept in the address and the table lists the same counties', async ({
  page,
  request,
}) => {
  await countyWithPrimaryCare(request)
  await page.goto('/shortage-areas')
  await page.getByRole('radio', { name: 'Dental health' }).check()
  await expect(page).toHaveURL(/discipline=Dental/)
  await page.getByRole('button', { name: 'Table' }).click()
  await expect(page.getByRole('table')).toBeVisible()
  await expect(page.getByRole('status')).toContainText('dental designation')
  await page.reload()
  await expect(page.getByRole('radio', { name: 'Dental health' })).toBeChecked()
})

test('choosing a county from the table opens the panel and Escape closes it', async ({
  page,
  request,
}) => {
  await countyWithPrimaryCare(request)
  await page.goto('/shortage-areas')
  await page.getByRole('button', { name: 'Table' }).click()
  await page.getByRole('table').getByRole('button').first().click()
  await expect(page).toHaveURL(/\/shortage-areas\/\d{5}/)
  await expect(page.getByRole('complementary')).toBeVisible()
  await page.keyboard.press('Escape')
  await expect(page).toHaveURL(/\/shortage-areas(\?.*)?$/)
})
