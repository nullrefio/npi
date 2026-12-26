import { afterEach, vi } from 'vitest'

// This file runs for every test file, including the node-environment ones, so everything
// browser-specific is guarded on `window` actually existing.
const hasDom = typeof window !== 'undefined'

if (hasDom) {
  await import('@testing-library/jest-dom/vitest')
  const { cleanup } = await import('@testing-library/react')

  afterEach(() => {
    cleanup()
    window.localStorage.clear()
  })

  // jsdom implements neither of these, and the app calls both on route change / responsive checks.
  window.scrollTo = vi.fn() as unknown as typeof window.scrollTo

  if (!window.matchMedia) {
    window.matchMedia = ((query: string) => ({
      matches: false,
      media: query,
      onchange: null,
      addEventListener: vi.fn(),
      removeEventListener: vi.fn(),
      addListener: vi.fn(),
      removeListener: vi.fn(),
      dispatchEvent: vi.fn(),
    })) as unknown as typeof window.matchMedia
  }
}

afterEach(() => {
  vi.restoreAllMocks()
})
