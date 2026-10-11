import { readFileSync } from 'node:fs'
import { describe, expect, it } from 'vitest'

/**
 * Tokens live on :root (light) and [data-theme='dark'] in index.css. Every text/background pair must pass
 * WCAG AA in BOTH themes, and the dark palette is the Clinical one (navy-black ground, lifted teal).
 */
const css = readFileSync(new URL('../index.css', import.meta.url), 'utf8')

function block(selector: RegExp): Record<string, string> {
  const body = selector.exec(css)?.[1] ?? ''
  const out: Record<string, string> = {}
  for (const m of body.matchAll(/--([\w-]+):\s*([^;]+);/g)) out[m[1]] = m[2].trim()
  return out
}

const light = block(/:root\s*\{([^}]*)\}/)
const darkOverrides = block(/\[data-theme='dark'\]\s*\{([^}]*)\}/)
const themes: Record<string, Record<string, string>> = {
  light,
  dark: { ...light, ...darkOverrides },
}
const html = readFileSync(new URL('../../index.html', import.meta.url), 'utf8')

function channel(hex: string, i: number): number {
  const c = Number.parseInt(hex.slice(1 + i * 2, 3 + i * 2), 16) / 255
  return c <= 0.03928 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4)
}
const luminance = (hex: string) =>
  0.2126 * channel(hex, 0) + 0.7152 * channel(hex, 1) + 0.0722 * channel(hex, 2)

/** Composite an #rrggbbaa color over an opaque #rrggbb background. */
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

describe('theme tokens', () => {
  it('defines the same color tokens in both themes', () => {
    const colors = (tokens: Record<string, string>) =>
      Object.keys(tokens)
        .filter((k) => k.startsWith('color-'))
        .sort()
    expect(colors(darkOverrides)).toEqual(colors(light))
  })

  it('keeps the Clinical dark palette: navy-black ground, lifted teal actions, a distinct navy band', () => {
    const dark = themes.dark
    expect(dark['color-bg']).toBe('#0b1220')
    expect(dark['color-surface']).toBe('#121b2b')
    expect(dark['color-primary']).toBe('#2ba3c7')
    expect(dark['color-on-primary']).toBe('#04121a')
    expect(dark['color-brand']).toBe('#0e2a4d')
    expect(luminance(dark['color-bg'])).toBeLessThan(0.02)
    expect(luminance(dark['color-brand'])).toBeGreaterThan(luminance(dark['color-bg']))
    expect(themes.light['color-primary']).toBe('#0a6e8f')
    expect(themes.light['color-brand']).toBe('#0b2545')
    expect(luminance(themes.light['color-bg'])).toBeGreaterThan(0.8)
    for (const k of ['color-amber', 'color-pink', 'color-sky', 'color-violet'])
      expect(dark[k]).toMatch(/^#[0-9a-f]{6}$/)
  })

  it('sets the theme before first paint and offers both schemes', () => {
    expect(html).toContain("localStorage.getItem('npi-theme')")
    expect(html).toContain("setAttribute('data-theme'")
    expect(html).toContain('name="color-scheme" content="light dark"')
    expect(html).toContain('rel="icon"')
  })

  it('components read tokens, never hard-coded colors', () => {
    const outside = css
      .replace(/:root\s*\{[^}]*\}/, '')
      .replace(/\[data-theme='dark'\]\s*\{[^}]*\}/, '')
    expect(outside.match(/#[0-9a-fA-F]{3,8}\b/g) ?? []).toEqual([])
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
    ['color-bg', 'color-ink', 'text on hovered mint buttons'],
    ['color-ink', 'color-bg-deep', 'text on the footer and code blocks'],
    ['color-ink-muted', 'color-bg-deep', 'muted text on the footer'],
    ['color-violet', 'color-bg-deep', 'violet kickers on the footer'],
    ['color-violet', 'color-bg', 'violet kickers on the page'],
    ['color-violet', 'color-surface', 'violet on cards'],
    ['color-amber', 'color-surface', 'amber on cards'],
    ['color-pink', 'color-surface', 'pink on cards'],
    ['color-sky', 'color-surface', 'sky on cards'],
    ['color-on-accent', 'color-amber', 'avatar text on amber'],
    ['color-on-accent', 'color-pink', 'avatar text on pink'],
    ['color-on-accent', 'color-sky', 'avatar text on sky'],
    ['color-on-accent', 'color-violet', 'avatar text on violet'],
    ['color-on-brand', 'color-brand', 'text on the brand band'],
    ['color-on-brand-muted', 'color-brand', 'muted text on the brand band'],
    ['color-link', 'color-surface-raised', 'links on inner panels'],
    ['color-ink', 'color-icon-tile', 'text on icon tiles'],
    ['color-ink', 'color-band-start', 'text on the API band, left edge'],
    ['color-ink', 'color-band-end', 'text on the API band, right edge'],
    ['color-ink-muted', 'color-band-start', 'muted text on the API band, left edge'],
    ['color-ink-muted', 'color-band-end', 'muted text on the API band, right edge'],
  ]

  describe.each(Object.keys(themes))('%s theme', (name) => {
    const t = themes[name]

    it.each(text)('%s on %s passes WCAG AA (4.5:1): %s', (fg, bg) => {
      expect(contrast(t[fg], t[bg])).toBeGreaterThanOrEqual(4.5)
    })

    it('text on the stat tiles passes over the brand band', () => {
      const tile = over(t['color-brand-tile'], t['color-brand'])
      expect(contrast(t['color-on-brand'], tile)).toBeGreaterThanOrEqual(4.5)
      expect(contrast(t['color-on-brand-muted'], tile)).toBeGreaterThanOrEqual(4.5)
    })

    it('icons on icon tiles pass 3:1 (non-text)', () => {
      expect(contrast(t['color-primary'], t['color-icon-tile'])).toBeGreaterThanOrEqual(3)
    })

    it('badge text passes on its tinted fill', () => {
      const tints: [string, string][] = [
        ['color-accent', 'color-accent-soft'],
        ['color-danger', 'color-danger-soft'],
        ['color-violet', 'color-violet-soft'],
        ['color-amber', 'color-amber-soft'],
        ['color-sky', 'color-sky-soft'],
        ['color-pink', 'color-pink-soft'],
      ]
      for (const [fg, soft] of tints) {
        expect(contrast(t[fg], over(t[soft], t['color-surface']))).toBeGreaterThanOrEqual(4.5)
      }
    })
  })
})
