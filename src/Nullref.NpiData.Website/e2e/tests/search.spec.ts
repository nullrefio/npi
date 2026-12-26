import { expect, test } from '@playwright/test'
import type { APIRequestContext } from '@playwright/test'

const API = process.env.E2E_API_URL ?? 'http://localhost:6240/api/v1'

async function firstProvider(request: APIRequestContext) {
  const res = await request.get(
    `${API}/provider?lastName=A&addressType=PracticeLocation&primaryTaxonomyOnly=false&includeOtherNames=false&status=Active&pageNumber=1&pageSize=25`,
  )
  expect(res.ok()).toBeTruthy()
  const body = (await res.json()) as { items: { npi: string; lastName: string; practiceState: string }[] }
  const p = body.items.find((i) => i.lastName && i.practiceState)
  if (!p) throw new Error('No provider with a last name and state in the database')
  return p
}

test('search by name and state, open a provider, copy the NPI', async ({ page, request, context }) => {
  await context.grantPermissions(['clipboard-read', 'clipboard-write'])
  const p = await firstProvider(request)
  await page.goto('/search')
  await page.getByLabel('Last name (starts with)').fill(p.lastName)
  await page.getByLabel('State').selectOption(p.practiceState)
  await page.getByRole('button', { name: 'Search' }).click()
  await expect(page).toHaveURL(new RegExp(`lastName=${p.lastName}`))
  await expect(page.getByRole('link', { name: new RegExp(p.lastName, 'i') }).first()).toBeVisible()
  await page.getByRole('link', { name: new RegExp(p.lastName, 'i') }).first().click()
  await expect(page).toHaveURL(/\/provider\/\d{10}$/)
  await page.getByRole('button', { name: 'Copy NPI' }).click()
  const clip = await page.evaluate(() => navigator.clipboard.readText())
  expect(clip).toMatch(/^\d{10}$/)
})

test('paging forward and back, and a shared URL reopens the same search', async ({ page, browser, request }) => {
  await firstProvider(request)
  await page.goto('/search?lastName=A&pageSize=25')
  const next = page.getByRole('link', { name: 'Next' })
  if (await next.count()) {
    await next.click()
    await expect(page).toHaveURL(/pageNumber=2/)
    await page.goBack()
    await expect(page).not.toHaveURL(/pageNumber=2/)
  }
  const shared = page.url()
  const second = await (await browser.newContext()).newPage()
  await second.goto(shared)
  await expect(second.getByRole('heading', { name: 'Search results' })).toBeVisible()
  await expect(second.getByLabel('Last name (starts with)')).toHaveValue('A')
})

test('the search page shows people from the start, and Clear all brings everyone back', async ({ page, request }) => {
  const p = await firstProvider(request)
  await page.goto('/search')
  await expect(page.getByRole('heading', { name: 'All active providers' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Search' })).toBeEnabled()
  await expect(page.getByRole('link', { name: /\S/ }).filter({ hasText: /./ }).first()).toBeVisible()
  await expect(page.locator('.results-table tbody tr, .result-cards article').first()).toBeVisible()

  await page.getByLabel('State').selectOption(p.practiceState)
  await page.getByRole('button', { name: 'Search' }).click()
  await expect(page).toHaveURL(new RegExp(`stateFilter=${p.practiceState}`))
  await expect(page.getByRole('heading', { name: 'Search results' })).toBeVisible()

  await page.getByRole('button', { name: 'Clear all', exact: true }).click()
  await expect(page).toHaveURL(/\/search$/)
  await expect(page.getByRole('heading', { name: 'All active providers' })).toBeVisible()
  await expect(page.locator('.results-table tbody tr, .result-cards article').first()).toBeVisible()
})

test('an unknown NPI shows a clear message', async ({ page }) => {
  await page.goto('/provider/0000000000')
  await expect(page.getByRole('heading', { name: /No provider with that NPI/ })).toBeVisible()
})
