import { expect, test } from '@playwright/test'

test('the header menu reaches every main section', async ({ page }) => {
  await page.goto('/')
  const nav = page.getByRole('navigation', { name: 'Main' })
  for (const [name, url] of [
    ['Provider search', /\/search/],
    ['Shortage map', /\/shortage-areas/],
    ['Medicare prices', /\/price/],
    ['API docs', /\/documentation/],
    ['About the data', /\/about/],
  ] as const) {
    await nav.getByRole('link', { name }).click()
    await expect(page).toHaveURL(url)
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
  }
})

test('the brand link and the Search providers button work from any page', async ({ page }) => {
  await page.goto('/about')
  await page.getByRole('link', { name: 'Search providers' }).first().click()
  await expect(page).toHaveURL(/\/search/)
  await page.getByRole('link', { name: 'NPI Data' }).first().click()
  await expect(page).toHaveURL(/\/$/)
})

test('every footer link opens a real page', async ({ page }) => {
  await page.goto('/about')
  const hrefs = await page
    .locator('footer a[href^="/"]')
    .evaluateAll((as) => [...new Set(as.map((a) => a.getAttribute('href')!))].filter((h) => !h.startsWith('/api')))
  expect(hrefs.length).toBeGreaterThan(8)
  for (const href of hrefs) {
    await page.goto(href)
    await expect(page.getByRole('heading', { level: 1 }), href).toBeVisible()
    if (href !== '/verify') await expect(page.getByRole('heading', { level: 1 }), href).not.toHaveText('Page not found')
  }
})

test('the skip link moves focus to the main content', async ({ page }) => {
  await page.goto('/about')
  await page.keyboard.press('Tab')
  const skip = page.getByRole('link', { name: 'Skip to content' })
  await expect(skip).toBeFocused()
  await page.keyboard.press('Enter')
  await expect(page).toHaveURL(/#main$/)
})

test('the dark mode toggle switches the theme and keeps it after a reload', async ({ page }) => {
  await page.goto('/about')
  const toggle = page.getByRole('button', { name: 'Dark mode' })
  const before = await toggle.getAttribute('aria-pressed')
  await toggle.click()
  await expect(toggle).toHaveAttribute('aria-pressed', before === 'true' ? 'false' : 'true')
  const after = await toggle.getAttribute('aria-pressed')
  await page.reload()
  await expect(page.getByRole('button', { name: 'Dark mode' })).toHaveAttribute('aria-pressed', after!)
})

test.describe('phone menu', () => {
  test.use({ viewport: { width: 390, height: 800 } })

  test('the hamburger opens the menu, a link closes it, Escape closes it', async ({ page }) => {
    await page.goto('/about')
    const button = page.getByRole('button', { name: 'Open menu' })
    await button.click()
    await expect(page.getByRole('button', { name: 'Close menu' })).toHaveAttribute('aria-expanded', 'true')
    await page.keyboard.press('Escape')
    await expect(page.getByRole('button', { name: 'Open menu' })).toHaveAttribute('aria-expanded', 'false')
    await page.getByRole('button', { name: 'Open menu' }).click()
    await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Shortage map' }).click()
    await expect(page).toHaveURL(/\/shortage-areas/)
    await expect(page.getByRole('button', { name: 'Open menu' })).toBeVisible()
  })
})
