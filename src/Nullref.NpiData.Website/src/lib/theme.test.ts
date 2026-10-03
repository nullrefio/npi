import { readFileSync } from 'node:fs'
import { describe, expect, it } from 'vitest'

/** The site is dark only: tokens live on :root in index.css, and every text/background pair must pass WCAG AA. */
const css = readFileSync(new URL('../index.css', import.meta.url), 'utf8')

function tokens(): Record<string, string> {
  const root = /:root\s*\{([^}]*)\}/.exec(css)?.[1] ?? ''
  const out: Record<string, string> = {}
  for (const m of root.matchAll(/--([\w-]+):\s*([^;]+);/g)) out[m[1]] = m[2].trim()
  return out
}

function channel(hex: string, i: number): number {
  const c = Number.parseInt(hex.slice(1 + i * 2, 3 + i * 2), 16) / 255
  return c <= 0.03928 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4)
}
const luminance = (hex: string) => 0.2126 * channel(hex, 0) + 0.7152 * channel(hex, 1) + 0.0722 * channel(hex, 2)

/** Composite an #rrggbbaa colour over an opaque #rrggbb background. */
function over(fg: string, bg: string): string {
  const a = fg.length === 9 ? Number.parseInt(fg.slice(7), 16) / 255 : 1
  const mix = (i: number) =>
    Math.round(
      Number.parseInt(fg.slice(1 + i * 2, 3 + i * 2), 16) * a +
        Number.parseInt(bg.slice(1 + i * 2, 3 + i * 2), 16) * (1 - a),
    )
      .toString(16)
      .padStart(2, '0')
  return `#${mix(0)}${mix(1)}${mix(2)}`
}

function contrast(a: string, b: string): number {
  const [hi, lo] = [luminance(a), luminance(b)].sort((x, y) => y - x)
  return (hi + 0.05) / (lo + 0.05)
}

describe('dark theme', () => {
  const t = tokens()

  it('is dark only: no light palette, no theme override, no toggle selector', () => {
    expect(css).not.toMatch(/data-theme/)
    expect(css).not.toMatch(/prefers-color-scheme/)
    expect(t['color-bg']).toBe('#0b0b1a')
    expect(luminance(t['color-bg'])).toBeLessThan(0.02)
    expect(readFileSync(new URL('../../index.html', import.meta.url), 'utf8')).toContain('name="color-scheme" content="dark"')
  })

  it('uses the brand indigo and mint', () => {
    expect(t['color-primary']).toBe('#6252f0')
    expect(t['color-accent']).toBe('#5eead4')
  })

  const text: [string, string, string][] = [
    ['color-ink', 'color-bg', 'text on page'],
    ['color-ink', 'color-surface', 'text on cards'],
    ['color-ink', 'color-surface-raised', 'text in inputs'],
    ['color-ink-muted', 'color-bg', 'muted text on page'],
    ['color-ink-muted', 'color-surface', 'muted text on cards'],
    ['color-ink-muted', 'color-surface-raised', 'muted text in inputs'],
    ['color-link', 'color-bg', 'links on page'],
    ['color-link', 'color-surface', 'links on cards'],
    ['color-accent', 'color-bg', 'mint on page'],
    ['color-accent', 'color-surface', 'mint on cards'],
    ['color-danger', 'color-surface', 'danger on cards'],
    ['color-on-primary', 'color-primary', 'text on indigo buttons'],
    ['color-on-primary', 'color-primary-hover', 'text on hovered indigo buttons'],
    ['color-on-accent', 'color-accent', 'text on mint fills'],
  ]
  it.each(text)('%s on %s passes WCAG AA (4.5:1): %s', (fg, bg) => {
    expect(contrast(t[fg], t[bg])).toBeGreaterThanOrEqual(4.5)
  })

  it('badge text passes on its tinted fill', () => {
    const surface = t['color-surface']
    expect(contrast(t['color-accent'], over(t['color-accent-soft'], surface))).toBeGreaterThanOrEqual(4.5)
    expect(contrast(t['color-danger'], over(t['color-danger-soft'], surface))).toBeGreaterThanOrEqual(4.5)
  })

  it('components read tokens, never hard-coded colours', () => {
    const outsideRoot = css.replace(/:root\s*\{[^}]*\}/, '')
    // gradients and glows may use rgba/hex stops; plain colour properties may not.
    const bad = [...outsideRoot.matchAll(/(?:^|\s)(color|background-color|border-color|border|outline)\s*:\s*[^;]*#[0-9a-fA-F]{3,8}/gm)]
    expect(bad.map((m) => m[0].trim())).toEqual([])
  })
})
