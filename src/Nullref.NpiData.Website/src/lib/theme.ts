import { useCallback, useEffect, useState } from 'react'

export type Theme = 'light' | 'dark'

/** Keep the key and the rule below in step with the inline script in index.html. */
export const THEME_KEY = 'npi-theme'

export function resolveTheme(stored: string | null, prefersDark: boolean): Theme {
  if (stored === 'light' || stored === 'dark') return stored
  return prefersDark ? 'dark' : 'light'
}

function readStored(): string | null {
  try {
    return window.localStorage.getItem(THEME_KEY)
  } catch {
    return null
  }
}

function writeStored(theme: Theme): void {
  try {
    window.localStorage.setItem(THEME_KEY, theme)
  } catch {
    // storage blocked: the choice lasts for this page view only
  }
}

function currentTheme(): Theme {
  const set = document.documentElement.getAttribute('data-theme')
  if (set === 'light' || set === 'dark') return set
  return resolveTheme(readStored(), window.matchMedia('(prefers-color-scheme: dark)').matches)
}

/** The one place that sets data-theme. Components only read var(--color-*). */
export function applyTheme(theme: Theme): void {
  document.documentElement.setAttribute('data-theme', theme)
  document
    .querySelector('meta[name="theme-color"]')
    ?.setAttribute('content', theme === 'dark' ? '#0a0a11' : '#f6f6fc')
}

export function useTheme(): { theme: Theme; toggle: () => void } {
  const [theme, setTheme] = useState<Theme>(currentTheme)

  useEffect(() => {
    applyTheme(theme)
  }, [theme])

  const toggle = useCallback(() => {
    setTheme((previous) => {
      const next: Theme = previous === 'dark' ? 'light' : 'dark'
      writeStored(next)
      return next
    })
  }, [])

  return { theme, toggle }
}
