import { expect, test } from '@playwright/test'

// Follows links from each directory the way a visitor would, so nothing depends on particular data.
type Page = import('@playwright/test').Page
const h1 = (page: Page) => page.getByRole('heading', { level: 1 })

/** The landing lists are built from loaded data: on a database without them the page shows only its intro, so skip rather than fail. */
async function needList(page: Page, name: string) {
  const list = page.getByRole('list', { name })
  const shown = await list.getByRole('link').first().waitFor({ timeout: 10_000 }).then(() => true, () => false)
  test.skip(!shown, `no "${name}" list: the landing data is not loaded in this database`)
  return list
}

test('specialty directory: pick a specialty, then a state, then a city', async ({ page }) => {
  await page.goto('/specialty')
  await (await needList(page, 'Specialties')).getByRole('link').first().click()
  await expect(page).toHaveURL(/\/specialty\/[^/]+$/)
  await expect(h1(page)).toContainText('providers in the United States')

  await page.getByRole('list', { name: 'States' }).getByRole('link').first().click()
  await expect(page).toHaveURL(/\/specialty\/[^/]+\/[^/]+$/)
  await expect(h1(page)).toBeVisible()

  await page.getByRole('list', { name: 'Cities' }).getByRole('link').first().click()
  await expect(page).toHaveURL(/\/specialty\/[^/]+\/[^/]+\/[^/]+$/)
  await expect(h1(page)).toBeVisible()
})

test('location directory: pick a state, then a city, then a specialty', async ({ page }) => {
  await page.goto('/location')
  await (await needList(page, 'States')).getByRole('link').first().click()
  await expect(page).toHaveURL(/\/location\/[^/]+$/)
  await expect(h1(page)).toContainText('Healthcare providers in')

  await page.getByRole('list', { name: 'Cities' }).getByRole('link').first().click()
  await expect(page).toHaveURL(/\/location\/[^/]+\/[^/]+$/)
  await expect(h1(page)).toContainText('Healthcare providers in')
  await expect(page.getByRole('list', { name: 'Specialties' })).toBeVisible()
})

test('equipment suppliers: search narrows the list, a supplier opens its page', async ({ page }) => {
  await page.goto('/equipment-suppliers')
  const results = page.getByRole('region', { name: 'Results' })
  const links = results.locator('a[href^="/equipment-suppliers/"]')
  const loaded = await links.first().waitFor({ timeout: 10_000 }).then(() => true, () => false)
  test.skip(!loaded, 'no equipment suppliers: the CMS supplier file is not loaded in this database')
  await page.getByLabel('Name or city').fill('zzzzqqqq')
  await expect(results.getByText('No supplier matches')).toBeVisible()
  await page.getByLabel('Name or city').fill('')
  await expect(links.first()).toBeVisible()
  await links.first().click()
  await expect(page).toHaveURL(/\/equipment-suppliers\/[^/]+$/)
  await expect(h1(page)).toBeVisible()
})

test('VA facilities: a short search asks for more, a real one lists facilities that open', async ({ page }) => {
  await page.goto('/va-facility')
  await expect(page.getByText('Type at least two letters.')).toBeVisible()
  await page.getByLabel('Name, city or facility id').fill('zzzzqqqq')
  await expect(page.getByText('No VA facility matches that search.')).toBeVisible()
  await page.getByLabel('Name, city or facility id').fill('atlanta')
  const link = page.getByRole('list', { name: 'VA facilities' }).getByRole('link').first()
  const loaded = await link.waitFor({ timeout: 10_000 }).then(() => true, () => false)
  test.skip(!loaded, 'no VA facilities: the VA Lighthouse data is not loaded in this database')
  await link.click()
  await expect(page).toHaveURL(/\/va-facility\/[^/]+$/)
  await expect(h1(page)).toBeVisible()
})

test('a bad VA facility id gets a clear message, not a blank page', async ({ page }) => {
  await page.goto('/va-facility/not-a-real-id-000')
  await expect(h1(page)).toHaveText(/Invalid VA facility id|No VA facility with that id|Could not load this facility/)
})

test('Medicare prices: a malformed code is rejected, a real code opens its price page', async ({ page }) => {
  await page.goto('/price')
  await page.getByLabel('Procedure or service code').fill('12')
  await page.getByRole('button', { name: 'Show price' }).click()
  await expect(page.getByRole('alert')).toContainText('five letters or digits')

  await page.getByLabel('Procedure or service code').fill('99213')
  await page.getByRole('button', { name: 'Show price' }).click()
  await expect(page).toHaveURL(/\/price\/99213/)
  await expect(h1(page)).toHaveText('Medicare price for 99213')
})

test('recent changes: the state filter and type checkboxes are kept in the address', async ({ page }) => {
  await page.goto('/changes')
  await expect(h1(page)).toHaveText('Recent changes')
  await page.getByLabel('Practice state').selectOption('TX')
  await expect(page).toHaveURL(/TX/)
  await page.reload()
  await expect(page.getByLabel('Practice state')).toHaveValue('TX')
  const first = page.getByRole('group', { name: 'Type' }).getByRole('checkbox').first()
  const was = await first.isChecked()
  await first.click()
  await expect(first).toBeChecked({ checked: !was })
  // Either entries or the explanation for an empty feed, never a blank area.
  await expect(page.locator('.change-list, p:has-text("No changes match")').first()).toBeVisible()
})

test('static pages link to each other: terms, privacy, disclaimer, removal, documentation', async ({ page }) => {
  await page.goto('/removal')
  await page.getByRole('link', { name: 'data disclaimer' }).first().click()
  await expect(page).toHaveURL(/\/data-disclaimer/)
  await expect(h1(page)).toHaveText('Data disclaimer')
  await expect(page.locator('table').first()).toBeVisible()
  await page.goto('/changes')
  await page.getByRole('link', { name: 'change feed API' }).click()
  await expect(page).toHaveURL(/\/documentation/)
})
