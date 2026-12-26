import { expect, test } from '@playwright/test'

// Every page except Home (which draws its own full-width bands) and the 404 card (deliberately narrow)
// must sit in the same column as the header: the same left edge and width.
const PAGES = [
  '/search',
  '/specialty',
  '/location',
  '/equipment-suppliers',
  '/shortage-areas',
  '/price',
  '/va-facility',
  '/changes',
  '/sources',
  '/about',
  '/documentation',
  '/terms',
  '/privacy',
  '/data-disclaimer',
  '/removal',
]

for (const width of [1440, 1100]) {
  test.describe(`at ${width}px wide`, () => {
    test.use({ viewport: { width, height: 900 } })

    for (const path of PAGES) {
      test(`${path} is as wide as the header`, async ({ page }) => {
        await page.goto(path)
        await expect(page.getByRole('heading', { level: 1 }).first()).toBeVisible()
        const m = await page.evaluate(() => {
          const box = (el: Element) => {
            const r = el.getBoundingClientRect()
            return { left: r.left, width: r.width }
          }
          const header = document.querySelector('.header-row')!
          const main = document.querySelector('main')!
          const first = main.firstElementChild!
          const cs = getComputedStyle(main)
          return {
            header: box(header),
            main: box(main),
            first: box(first),
            padLeft: parseFloat(cs.paddingLeft),
            padRight: parseFloat(cs.paddingRight),
          }
        })
        // The page column lines up with the header...
        expect(m.main.left).toBeCloseTo(m.header.left, 0)
        expect(m.main.width).toBeCloseTo(m.header.width, 0)
        // ...and the page content fills that column instead of being capped narrower.
        expect(m.first.left).toBeCloseTo(m.main.left + m.padLeft, 0)
        expect(m.first.width).toBeCloseTo(m.main.width - m.padLeft - m.padRight, 0)
      })
    }
  })
}

test.describe('phone width', () => {
  test.use({ viewport: { width: 390, height: 800 } })

  for (const path of ['/', ...PAGES]) {
    test(`${path} does not scroll sideways`, async ({ page }) => {
      await page.goto(path)
      await expect(page.getByRole('heading', { level: 1 }).first()).toBeVisible()
      const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
      )
      expect(overflow).toBeLessThanOrEqual(1)
    })
  }
})
