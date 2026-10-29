import { expect, test } from '@playwright/test'

// Every route in App.tsx that needs no particular data: it loads, has one h1 and its own title,
// and runs without an uncaught script error or a 5xx from the site.
const PAGES: { path: string; h1: RegExp; title: RegExp }[] = [
  { path: '/', h1: /Every U\.S\. provider/, title: /^NPI Data/ },
  { path: '/search', h1: /providers|Search results/i, title: /Search providers/ },
  { path: '/specialty', h1: /Healthcare providers by specialty/, title: /specialty/i },
  { path: '/location', h1: /Healthcare providers by state/, title: /state/i },
  { path: '/equipment-suppliers', h1: /Medicare equipment suppliers/, title: /equipment suppliers/i },
  { path: '/market', h1: /Market briefs/, title: /Market briefs/ },
  { path: '/shortage-areas', h1: /Health professional shortage areas/, title: /shortage/i },
  { path: '/price', h1: /Medicare prices by area/, title: /Medicare fee schedule price/ },
  { path: '/va-facility', h1: /VA health facilities/, title: /VA health facilities/ },
  { path: '/changes', h1: /Recent changes/, title: /Recent changes/ },
  { path: '/sources', h1: /Data sources/, title: /Data sources/ },
  { path: '/about', h1: /What is an NPI\?/, title: /What is an NPI/ },
  { path: '/documentation', h1: /ready to credential/, title: /Documentation/ },
  { path: '/terms', h1: /Terms of use/, title: /Terms of use/ },
  { path: '/privacy', h1: /Privacy/, title: /Privacy/ },
  { path: '/data-disclaimer', h1: /Data disclaimer/, title: /Data disclaimer/ },
  { path: '/removal', h1: /Corrections and address removal/, title: /Corrections/ },
]

for (const { path, h1, title } of PAGES) {
  test(`${path} loads cleanly`, async ({ page }) => {
    const problems: string[] = []
    page.on('pageerror', (e) => problems.push(`script error: ${e.message}`))
    page.on('response', (r) => {
      if (r.status() >= 500) problems.push(`${r.status()} ${new URL(r.url()).pathname}`)
    })
    const res = await page.goto(path)
    expect(res?.status()).toBe(200)
    await expect(page.getByRole('heading', { level: 1 })).toHaveCount(1)
    await expect(page.getByRole('heading', { level: 1 })).toHaveText(h1)
    await expect(page).toHaveTitle(title)
    await expect(page.getByRole('main')).toBeVisible()
    expect(problems).toEqual([])
  })
}

test('an unknown address shows the not-found page with a way back', async ({ page }) => {
  await page.goto('/no-such-page')
  await expect(page.getByRole('heading', { level: 1, name: 'Page not found' })).toBeVisible()
  await page.getByRole('link', { name: 'Search providers' }).last().click()
  await expect(page).toHaveURL(/\/search/)
})

test('the bulk verify page is either the tool or the not-found page, depending on the release switch', async ({ page }) => {
  await page.goto('/verify')
  const h1 = page.getByRole('heading', { level: 1 })
  await expect(h1).toHaveText(/Check a list of NPIs|Page not found/)
  if ((await h1.textContent()) === 'Check a list of NPIs') {
    await expect(page.getByRole('button', { name: 'Check list' })).toBeVisible()
    await expect(page.getByLabel('Or paste your list')).toBeVisible()
  }
})
