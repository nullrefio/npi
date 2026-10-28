import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'

const css = readFileSync(resolve(process.cwd(), 'src/index.css'), 'utf8')

/** The declarations of the first block that starts with `selector {`, up to its closing brace at column 0. */
function block(selector: string): string {
  const start = css.indexOf(`${selector} {`)
  expect(start).toBeGreaterThanOrEqual(0)
  return css.slice(start, css.indexOf('\n}', start))
}

const light = ['#2a78d6', '#eb6834', '#1baf7a', '#eda100', '#e87ba4', '#6250d6']
const dark = ['#3987e5', '#d95926', '#199e70', '#c98500', '#d55181', '#9085e9']

describe('chart color tokens', () => {
  it.each([
    [':root', light],
    ["[data-theme='dark']", dark],
  ])('%s defines chart slots 1-6 with the validated values', (selector, values) => {
    const b = block(selector)
    values.forEach((hex, i) => expect(b).toContain(`--color-chart-${i + 1}: ${hex};`))
  })
  it('chart classes use tokens only, never literal colors', () => {
    const chartCss = css.slice(css.indexOf('/* Charts (src/components/charts)'))
    expect(chartCss).not.toMatch(/#[0-9a-fA-F]{3,8}\b/)
  })
})
