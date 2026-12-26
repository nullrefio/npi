import { expect, test } from '@playwright/test'
import type { APIRequestContext } from '@playwright/test'

const API = process.env.E2E_API_URL ?? 'http://localhost:6240/api/v1'

async function someNpis(request: APIRequestContext, n: number) {
  const res = await request.get(
    `${API}/provider?lastName=A&addressType=PracticeLocation&primaryTaxonomyOnly=false&includeOtherNames=false&status=Active&pageNumber=1&pageSize=25`,
  )
  expect(res.ok()).toBeTruthy()
  const body = (await res.json()) as { items: { npi: string }[] }
  if (body.items.length < n) throw new Error('Not enough providers loaded')
  return body.items.slice(0, n).map((i) => i.npi)
}

test('a provider page has its NPI, a title with the name, and clean console', async ({ page, request }) => {
  const [npi] = await someNpis(request, 1)
  const errors: string[] = []
  page.on('pageerror', (e) => errors.push(e.message))
  await page.goto(`/provider/${npi}`)
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
  await expect(page).toHaveTitle(new RegExp(`NPI ${npi}`))
  await expect(page.getByText(npi).first()).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Sources for this page' })).toBeVisible()
  expect(errors).toEqual([])
})

test('several different providers all render a page', async ({ page, request }) => {
  for (const npi of await someNpis(request, 5)) {
    await page.goto(`/provider/${npi}`)
    await expect(page.getByRole('heading', { level: 1 }), npi).toBeVisible()
    await expect(page.getByRole('heading', { level: 1 }), npi).not.toHaveText('Page not found')
  }
})

test('a provider page keeps the layout width of the other pages', async ({ page, request }) => {
  const [npi] = await someNpis(request, 1)
  await page.goto(`/provider/${npi}`)
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
  const [header, main] = await page.evaluate(() =>
    ['.header-row', 'main'].map((s) => {
      const r = document.querySelector(s)!.getBoundingClientRect()
      return { left: r.left, width: r.width }
    }),
  )
  expect(main.left).toBeCloseTo(header.left, 0)
  expect(main.width).toBeCloseTo(header.width, 0)
})
