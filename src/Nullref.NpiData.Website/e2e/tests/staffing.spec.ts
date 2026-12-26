import { expect, test } from '@playwright/test'
import type { Page } from '@playwright/test'
import * as fx from '../visuals/fixtures'

// Self-contained: the API is answered from synthetic fixtures. Run: npx playwright test staffing
const json = (body: unknown, status = 200) => ({ status, contentType: 'application/json', body: JSON.stringify(body) })

async function mockApi(page: Page, seen: string[]) {
  await page.route('**/api/v1/**', async (route) => {
    const url = new URL(route.request().url())
    const p = url.pathname.replace(/^.*\/api\/v1/, '')
    seen.push(p + url.search)
    if (p === '/staffing/summary') return route.fulfill(json(fx.staffSummary))
    if (p === '/staffing/hospitals') return route.fulfill(json(url.searchParams.get('outliers') === 'true' ? fx.staffOutliers : { ...fx.staffHospitals, totalItems: 6 }))
    if (p === '/staffing/nursing-homes') return route.fulfill(json(fx.staffHomes))
    return route.fulfill(json({}))
  })
}

test('the staffing page ranks, filters by state, switches tabs and downloads a CSV', async ({ page }) => {
  const seen: string[] = []
  await mockApi(page, seen)
  await page.goto('/staffing-demand')
  await expect(page.getByRole('heading', { name: 'Contract labor in hospitals and nursing homes', level: 1 })).toBeVisible()
  await expect(page.getByRole('heading', { name: /listed apart/ })).toBeVisible()
  await expect(page.getByText('check the hospital’s cost report').first()).toBeVisible()

  await page.locator('#staff-state').selectOption('GA')
  await expect(page).toHaveURL(/state=GA/)
  await expect.poll(() => seen.some((u) => u.startsWith('/staffing/hospitals') && u.includes('state=GA'))).toBe(true)

  await page.locator('#staff-sort').selectOption('dollars')
  await expect.poll(() => seen.some((u) => u.includes('order=ContractLabor%2CDesc'))).toBe(true)

  const [download] = await Promise.all([page.waitForEvent('download'), page.getByRole('button', { name: 'Export CSV' }).click()])
  expect(download.suggestedFilename()).toBe('hospital-contract-labor-ga.csv')
  const text = (await (await download.createReadStream()).toArray()).join('')
  expect(text).toContain('Contract labor share')
  expect(text).toContain('Peachtree General Hospital')

  await page.getByRole('tab', { name: 'Nursing homes' }).click()
  await expect(page).toHaveURL(/tab=nursing-homes/)
  await expect(page.getByRole('link', { name: 'Fixture Nursing Center Llc' }).first()).toBeVisible()
  await expect(page.getByText('Q3 2025 31.0% to Q2 2026 41.2%')).toBeVisible()
})
