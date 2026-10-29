import fs from 'node:fs'
import { expect, test } from '@playwright/test'
import type { Page } from '@playwright/test'
import * as fx from '../visuals/fixtures'

// Self-contained like visuals.spec.ts: the API is answered from synthetic fixtures, so no database is needed.
const json = (body: unknown, status = 200) => ({ status, contentType: 'application/json', body: JSON.stringify(body) })
const sourceRun = { importRunId: 'r2', fileName: 'x.csv', fileKind: 'NppesFull', status: 'Succeeded', sourceAsOfDate: '2026-10-01', sourceDataYear: null, sourceUrl: null }

async function mockApi(page: Page) {
  await page.route('**/api/v1/**', async (route) => {
    const url = new URL(route.request().url())
    const p = url.pathname.replace(/^.*\/api\/v1/, '')
    if (p === '/import-run/latest') return route.fulfill(json(fx.latestRun))
    if (p.startsWith('/import-run/by-source/')) return route.fulfill(json(sourceRun))
    if (p === '/market/specialties') return route.fulfill(json(fx.marketSpecialties))
    if (p === '/market/family-medicine') {
      const state = url.searchParams.get('state')
      return route.fulfill(
        json(
          state
            ? fx.marketBrief({ level: 'State', code: state, name: state === 'TX' ? 'Texas' : 'Georgia', state, countyCount: 159 })
            : fx.marketBrief({ level: 'National', code: null, name: 'United States', state: null, countyCount: 3100 }),
        ),
      )
    }
    if (p === '/market/no-such-specialty') return route.fulfill(json({ title: 'Not found' }, 404))
    if (p.startsWith('/landing/')) return route.fulfill(json(p.endsWith('/insights') ? { slug: 'family-medicine', counties: [], registrations: [], billingOrganizations: [], topAreas: [] } : fx.specialtyPage))
    return route.fulfill(json({ title: 'Not found' }, 404))
  })
}

test('the hub opens a brief, which shows the limits, the sections and a table behind each chart', async ({ page }) => {
  await mockApi(page)
  await page.goto('/market')
  await page.getByLabel('Specialty').selectOption('family-medicine')
  await page.getByRole('button', { name: 'Open the brief' }).click()
  await expect(page).toHaveURL(/\/market\/family-medicine$/)
  await expect(page.getByRole('heading', { level: 1 })).toContainText('in the United States')
  await expect(page.getByText(/never a clinician/i).first()).toBeVisible()
  const frame = page.locator('figure', { hasText: 'Years since graduation' })
  await frame.getByRole('button', { name: 'Table' }).click()
  await expect(frame.getByRole('rowheader', { name: '10-19' })).toBeVisible()
})

test('the brief downloads as a two-page-at-most PDF named for the specialty and area', async ({ page }) => {
  await mockApi(page)
  await page.goto('/market/family-medicine/ga')
  const download = page.waitForEvent('download')
  await page.getByRole('button', { name: 'Download market brief (PDF)' }).click()
  const file = await download
  expect(file.suggestedFilename()).toBe('market-family-medicine-ga.pdf')
  const saved = await file.path()
  const bytes = fs.readFileSync(saved)
  expect(bytes.subarray(0, 5).toString()).toBe('%PDF-')
  expect((bytes.toString('latin1').match(/\/Type\s*\/Page[^s]/g) ?? []).length).toBeLessThanOrEqual(2)
})

test('the state picker moves to another state brief, and an organization links to its page', async ({ page }) => {
  await mockApi(page)
  await page.goto('/market/family-medicine/ga')
  await expect(page.getByRole('heading', { level: 1 })).toContainText('Georgia')
  await expect(page.getByRole('link', { name: 'Acme Primary Care' }).first()).toHaveAttribute('href', '/organization/1000000001')
  await page.getByLabel('State', { exact: true }).selectOption('TX')
  await expect(page).toHaveURL(/\/market\/family-medicine\/tx$/)
  await expect(page.getByRole('heading', { level: 1 })).toContainText('Texas')
})

test('an unknown specialty is a not-found page, not an error', async ({ page }) => {
  await mockApi(page)
  await page.goto('/market/no-such-specialty')
  await expect(page.getByRole('heading', { name: 'Market brief not found' })).toBeVisible()
})

test('a pasted county URL opens the same brief with a link to the county details', async ({ page }) => {
  await mockApi(page)
  await page.route('**/api/v1/market/family-medicine?county=13121', (route) =>
    route.fulfill(json(fx.marketBrief({ level: 'County', code: '13121', name: 'Fulton County, Georgia', state: 'GA', countyCount: 1 }))),
  )
  await page.goto('/market/family-medicine/county/13121')
  await expect(page.getByRole('heading', { level: 1 })).toContainText('Fulton County, Georgia')
  await expect(page.getByRole('link', { name: 'County shortage details' })).toHaveAttribute('href', '/shortage-areas/13121')
})
