import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { expect, test } from '@playwright/test'
import type { Page } from '@playwright/test'
import * as fx from '../visuals/fixtures'

// Self-contained: the API is answered from fixtures (synthetic rows, not registry data), so no database is needed.
// Screenshots go to test-results/visuals/ (gitignored). Run: npx playwright test visuals
const here = path.dirname(fileURLToPath(import.meta.url))
const geoText = fs.readFileSync(path.join(here, '../../public/geo/us-counties.geojson'), 'utf8')
const allFips: string[] = (JSON.parse(geoText) as { features: { properties: { GEOID: string } }[] }).features.map((f) => f.properties.GEOID)
const gaFips = allFips.filter((f) => f.startsWith('13'))
const json = (body: unknown, status = 200) => ({ status, contentType: 'application/json', body: JSON.stringify(body) })
const sourceRun = { importRunId: 'r2', fileName: 'x.csv', fileKind: 'NppesFull', status: 'Succeeded', sourceAsOfDate: '2026-10-01', sourceDataYear: null, sourceUrl: null }

async function mockApi(page: Page) {
  await page.route('**/api/v1/**', async (route) => {
    const url = new URL(route.request().url())
    const p = url.pathname.replace(/^.*\/api\/v1/, '')
    const hit = (re: RegExp) => re.test(p)
    if (hit(/^\/import-run\/latest$/)) return route.fulfill(json(fx.latestRun))
    if (hit(/^\/import-run\/by-source\//)) return route.fulfill(json(sourceRun))
    if (hit(/^\/landing\/specialty\/family-medicine\/insights$/)) {
      const ga = url.searchParams.get('state') === 'GA'
      return route.fulfill(json({
        slug: 'family-medicine', state: ga ? 'GA' : null, counties: fx.countyRates(ga ? gaFips : allFips), graduationBands: fx.graduationBands,
        registrations: fx.monthsBack(36), populationYear: 2024,
        billingOrganizations: [['ACME PRIMARY CARE', 412], ['PEACHTREE MEDICAL GROUP', 380], ['SOUTHERN HEALTH PARTNERS', 301], ['NORTHSIDE CLINIC ASSOCIATES', 244], ['EASTSIDE FAMILY PRACTICE LLC', 190]].map(([label, value], i) => ({ label, code: `100000000${i}`, value })),
        topAreas: ga ? [['Fulton County', 410], ['DeKalb County', 220], ['Cobb County', 190]].map(([label, value]) => ({ label, code: '13121', value })) : [['California', 11200], ['Texas', 8100], ['New York', 7600], ['Florida', 6900], ['Georgia', 3400]].map(([label, value]) => ({ label, code: 'GA', value })),
      }))
    }
    if (hit(/^\/landing\/specialty\/family-medicine\/ga$/)) return route.fulfill(json(fx.specialtyStatePage))
    if (hit(/^\/landing\/specialty\/family-medicine$/)) return route.fulfill(json(fx.specialtyPage))
    if (hit(/^\/landing\/location\/ga\/area-insights$/))
      return route.fulfill(json({ scope: 'State', counties: fx.countyRates(gaFips), registrations: fx.monthsBack(36), populationYear: 2024, topSpecialties: ['Family Medicine', 'Internal Medicine', 'Nurse Practitioner', 'Registered Nurse', 'Pediatrics', 'Psychiatry', 'Dentist'].map((label, i) => ({ label, code: 'family-medicine', value: 3400 - i * 380 })) }))
    if (hit(/^\/landing\/location\/ga$/)) return route.fulfill(json(fx.locationStatePage))
    if (hit(/^\/landing\/insights$/))
      return route.fulfill(json({ scope: 'Country', counties: fx.countyRates(allFips), registrations: fx.monthsBack(120), populationYear: 2024, topSpecialties: ['Registered Nurse', 'Family Medicine', 'Nurse Practitioner', 'Internal Medicine', 'Physical Therapist', 'Clinical Social Worker', 'Dentist', 'Pharmacist', 'Psychiatry', 'Pediatrics'].map((label, i) => ({ label, code: 'family-medicine', value: 480000 - i * 41000 })) }))
    if (hit(/^\/landing\/county\/13121\/county-insights$/))
      return route.fulfill(json({ countyFips: '13121', topSpecialties: ['Registered Nurse', 'Family Medicine', 'Internal Medicine', 'Pediatrics', 'Dentist', 'Psychiatry', 'Pharmacist', 'Nurse Practitioner', 'Physical Therapist', 'Optometrist'].map((label, i) => ({ label, code: 'family-medicine', value: 5000 - i * 410 })) }))
    if (hit(/^\/provider\/changes\/weekly$/)) return route.fulfill(json(fx.weeklyChanges))
    if (hit(/^\/provider\/changes/)) return route.fulfill(json({ items: [], nextAfterSequence: 0, hasMore: false, nextBeforeSequence: null }))
    if (hit(/^\/facility\/110001\/clinician-specialties$/))
      return route.fulfill(json({ total: 940, otherCount: 160, items: ['Hospitalist', 'Anesthesiology', 'Emergency Medicine', 'Diagnostic Radiology', 'Cardiovascular Disease', 'Family Medicine', 'General Surgery', 'Orthopedic Surgery', 'Obstetrics & Gynecology', 'Pathology', 'Neurology', 'Psychiatry'].map((name, i) => ({ taxonomyCode: `T${i}`, name, count: 120 - i * 7 })) }))
    if (hit(/^\/facility\/110001$/)) return route.fulfill(json({ ...fx.facility, costReport: fx.costReport }))
    if (hit(/^\/facility\/335001$/)) return route.fulfill(json({ ...fx.facility, ccn: '335001', name: 'FIXTURE CARE CENTER', facilityType: 'SkilledNursing', nursingHome: fx.nursingHome }))
    if (hit(/^\/shortage-area\/county-summary$/)) return route.fulfill(json(fx.countySummary))
    if (hit(/^\/shortage-area\/county\/13121$/)) return route.fulfill(json(fx.countyDetail))
    if (hit(/^\/area\/supply-group$/)) return route.fulfill(json(fx.supplyGroups))
    if (hit(/^\/area\/supply\//) || hit(/^\/area\/county-supply/)) return route.fulfill(json({ items: fx.countyRates(allFips) }))
    if (hit(/^\/area\/13121$/)) return route.fulfill(json(fx.areaCounty))
    if (hit(/^\/organization\/leaderboard$/)) return route.fulfill(json(fx.orgPage))
    if (hit(/^\/organization\/1000000001\/clinicians$/)) return route.fulfill(json(fx.page([])))
    if (hit(/^\/organization\/1000000001$/)) return route.fulfill(json(fx.organization))
    if (hit(/^\/market\/specialties$/)) return route.fulfill(json(fx.marketSpecialties))
    if (hit(/^\/market\/family-medicine$/)) {
      if (url.searchParams.get('state') === 'GA') return route.fulfill(json(fx.marketBrief({ level: 'State', code: 'GA', name: 'Georgia', state: 'GA', countyCount: 159 })))
      if (url.searchParams.get('county') === '13121') return route.fulfill(json(fx.marketBrief({ level: 'County', code: '13121', name: 'Fulton County, Georgia', state: 'GA', countyCount: 1 })))
      return route.fulfill(json(fx.marketBrief({ level: 'National', code: null, name: 'United States', state: null, countyCount: 3100 })))
    }
    if (hit(/^\/market\/metric$/)) {
      const group = url.searchParams.get('group')
      return route.fulfill(json(fx.marketMetric(url.searchParams.get('metric') ?? 'SupplyGap', allFips, group ? null : (url.searchParams.get('slug') ?? 'family-medicine'))))
    }
    if (hit(/^\/staffing\/summary$/)) return route.fulfill(json(fx.staffSummary))
    if (hit(/^\/staffing\/hospitals$/)) return route.fulfill(json(url.searchParams.get('outliers') === 'true' ? fx.staffOutliers : fx.staffHospitals))
    if (hit(/^\/staffing\/nursing-homes$/)) return route.fulfill(json(fx.staffHomes))
    if (hit(/^\/ownership\/summary$/)) return route.fulfill(json(fx.ownSummary))
    if (hit(/^\/ownership\/owners$/)) return route.fulfill(json(fx.ownOwners))
    if (hit(/^\/ownership\/owner\/0100000001$/)) return route.fulfill(json(fx.ownOwner))
    if (hit(/^\/map-point\//)) return route.fulfill(json({ items: [] }))
    return route.fulfill(json({ title: 'Not found' }, 404))
  })
}

const SHOTS = path.join(here, '../../test-results/visuals')
const PAGES: { name: string; url: string; wait: RegExp }[] = [
  { name: 'home', url: '/', wait: /The registry at a glance/ },
  { name: 'specialty-national', url: '/specialty/family-medicine', wait: /Years since graduation/ },
  { name: 'specialty-state', url: '/specialty/family-medicine/ga', wait: /Years since graduation/ },
  { name: 'location-state', url: '/location/ga', wait: /Largest specialties/ },
  { name: 'changes', url: '/changes', wait: /Changes per week/ },
  { name: 'shortage-map', url: '/shortage-areas', wait: /Health professional shortage areas/ },
  { name: 'shortage-county', url: '/shortage-areas/13121', wait: /Largest specialties/ },
  { name: 'opportunity-gap', url: '/shortage-areas?discipline=Market&slug=family-medicine', wait: /counties have a supply gap figure/ },
  { name: 'opportunity-retirement', url: '/shortage-areas?discipline=Market&metric=RetirementExposure&slug=family-medicine', wait: /counties have a retirement exposure figure/ },
  { name: 'opportunity-county', url: '/shortage-areas/13121?discipline=Market&slug=family-medicine', wait: /Open the market brief/ },
  { name: 'facility-hospital', url: '/facility/110001', wait: /Affiliated clinicians by specialty/ },
  { name: 'facility-nursing-home', url: '/facility/335001', wait: /Nursing home staffing/ },
  { name: 'organization', url: '/organization/1000000001', wait: /By specialty/ },
  { name: 'organizations', url: '/organizations', wait: /Acme Primary Care/ },
  { name: 'market-hub', url: '/market', wait: /Open the brief/ },
  { name: 'market-national', url: '/market/family-medicine', wait: /Years since graduation/ },
  { name: 'market-state', url: '/market/family-medicine/ga', wait: /Years since graduation/ },
  { name: 'market-county', url: '/market/family-medicine/county/13121', wait: /Years since graduation/ },
  { name: 'ownership', url: '/ownership', wait: /Fixture Health Holdings/ },
  { name: 'owner', url: '/owner/0100000001', wait: /Fixture Health Holdings/ },
  { name: 'staffing-hospitals', url: '/staffing-demand', wait: /Reports above 25%, listed apart/ },
  { name: 'staffing-nursing-homes', url: '/staffing-demand?tab=nursing-homes', wait: /Fixture Nursing Center/ },
]

for (const theme of ['light', 'dark'] as const) {
  for (const [label, viewport] of [['1280', { width: 1280, height: 900 }], ['390', { width: 390, height: 844 }]] as const) {
    test.describe(`visuals ${theme} ${label}`, () => {
      test.use({ viewport, colorScheme: theme })
      for (const p of PAGES) {
        test(`${p.name}`, async ({ page }) => {
          await mockApi(page)
          await page.addInitScript((t) => window.localStorage.setItem('npi-theme', t), theme)
          await page.goto(p.url)
          await expect(page.getByText(p.wait).first()).toBeVisible({ timeout: 30000 })
          // The county maps paint after the boundary file arrives; software WebGL needs about ten seconds for the first frame.
          if (await page.locator('.shortage-map canvas').count()) await page.waitForTimeout(8000)
          await page.waitForTimeout(600)
          if (viewport.width < 600) {
            const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth)
            expect(overflow, 'no horizontal scroll at phone width').toBeLessThanOrEqual(1)
          }
          // Label collisions and clipping, checked for every chart on the page (the screenshots are for the eye; this is for every label).
          const labelProblems = await page.evaluate(() => {
            const problems: string[] = []
            for (const svg of Array.from(document.querySelectorAll('figure svg'))) {
              const box = svg.getBoundingClientRect()
              const texts = Array.from(svg.querySelectorAll('text')).filter((t) => (t.textContent ?? '').trim() && t.getBoundingClientRect().width > 0)
              const rects = texts.map((t) => ({ text: (t.textContent ?? '').trim(), r: t.getBoundingClientRect() }))
              for (const { text, r } of rects) {
                if (r.left < box.left - 1 || r.right > box.right + 1 || r.top < box.top - 1 || r.bottom > box.bottom + 1) problems.push(`clipped: "${text}"`)
              }
              for (let i = 0; i < rects.length; i++) {
                for (let j = i + 1; j < rects.length; j++) {
                  const a = rects[i].r
                  const b = rects[j].r
                  const w = Math.min(a.right, b.right) - Math.max(a.left, b.left)
                  const h = Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top)
                  if (w > 1 && h > 1) problems.push(`overlap: "${rects[i].text}" and "${rects[j].text}"`)
                }
              }
            }
            return problems
          })
          expect(labelProblems, 'no clipped or overlapping chart labels').toEqual([])
          fs.mkdirSync(SHOTS, { recursive: true })
          // A full-page capture resizes the window, which clears a WebGL canvas that does not keep its buffer; the maps are captured on their own,
          // scrolled into view and given time to draw, so the page shot may show them empty and the map shots show them painted.
          const maps = page.locator('.shortage-map')
          for (let i = 0; i < (await maps.count()); i++) {
            await maps.nth(i).scrollIntoViewIfNeeded()
            await page.waitForTimeout(6000)
            await maps.nth(i).screenshot({ path: path.join(SHOTS, `${p.name}-map${i + 1}-${label}-${theme}.png`) })
          }
          await page.screenshot({ path: path.join(SHOTS, `${p.name}-${label}-${theme}.png`), fullPage: true })
        })
      }
    })
  }
}

test.describe('specialty page interactions', () => {
  test.use({ viewport: { width: 1280, height: 900 } })
  test('hover a bar, toggle Table, use the county map and follow a link', async ({ page }) => {
    await mockApi(page)
    await page.goto('/specialty/family-medicine')
    await expect(page.getByText('Years since graduation').first()).toBeVisible({ timeout: 30000 })
    const bar = page.getByRole('img', { name: /Acme Primary Care: 412 clinicians/ })
    await bar.hover()
    await expect(page.getByRole('tooltip').or(page.locator('.chart-tooltip')).first()).toBeVisible()
    const frame = page.locator('figure', { hasText: 'Years since graduation' })
    await frame.getByRole('button', { name: 'Table' }).click()
    await expect(frame.getByRole('rowheader', { name: '10-19 years' })).toBeVisible()
    await expect(page.locator('.shortage-map canvas').first()).toBeVisible({ timeout: 30000 })
    await page.getByRole('link', { name: 'Georgia' }).first().click()
    await expect(page).toHaveURL(/\/specialty\/family-medicine\/ga$/)
  })
})
