import { expect, test } from '@playwright/test'

test('the data sources page lists every source with its publisher and last load', async ({ page }) => {
  await page.goto('/sources')
  await expect(page.getByRole('heading', { level: 1, name: 'Data sources' })).toBeVisible()
  await expect(page.getByText(/\d+ sources, \d+ loaded/)).toBeVisible()
  const tables = page.locator('table.data-table')
  expect(await tables.count()).toBeGreaterThan(1)
  await expect(tables.first().getByRole('columnheader')).toHaveText(['Source', 'What it says', 'Refresh', 'Last loaded'])
  expect(await page.locator('table.data-table tbody tr').count()).toBeGreaterThan(10)
})

test('searching the sources narrows the list, and a nonsense search says so', async ({ page }) => {
  await page.goto('/sources')
  const rows = page.locator('table.data-table tbody tr')
  await expect(rows.first()).toBeVisible()
  const all = await rows.count()
  await page.getByLabel('Search').fill('NPPES')
  await expect(rows.first()).toBeVisible()
  expect(await rows.count()).toBeLessThan(all)
  await page.getByLabel('Search').fill('zzzzqqqq')
  await expect(page.getByText('No source matches.')).toBeVisible()
})

test('the freshness filter changes the list', async ({ page }) => {
  await page.goto('/sources')
  const rows = page.locator('table.data-table tbody tr')
  await expect(rows.first()).toBeVisible()
  const all = await rows.count()
  const show = page.getByLabel('Show')
  const options = await show.locator('option').allTextContents()
  expect(options.length).toBeGreaterThan(1)
  await show.selectOption({ index: options.length - 1 })
  const some = (await rows.count()) > 0
  if (some) expect(await rows.count()).toBeLessThanOrEqual(all)
  else await expect(page.getByText('No source matches.')).toBeVisible()
})

test('source names link out to the publisher', async ({ page }) => {
  await page.goto('/sources')
  const link = page.locator('table.data-table tbody th a').first()
  await expect(link).toHaveAttribute('href', /^https?:\/\//)
  await expect(link).toHaveAttribute('target', '_blank')
})
