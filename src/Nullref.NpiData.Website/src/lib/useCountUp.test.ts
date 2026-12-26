// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from 'vitest'
import { renderHook } from '@testing-library/react'
import { countAt, useCountUp } from './useCountUp'

function mockMotion(reduce: boolean) {
  vi.stubGlobal(
    'matchMedia',
    vi.fn((query: string) => ({
      matches: reduce && query.includes('prefers-reduced-motion'),
      media: query,
      addEventListener: vi.fn(),
      removeEventListener: vi.fn(),
    })),
  )
}

afterEach(() => vi.unstubAllGlobals())

describe('countAt', () => {
  it('starts at 0, ends on the target and never overshoots', () => {
    expect(countAt(0, 9_551_447)).toBe(0)
    expect(countAt(1, 9_551_447)).toBe(9_551_447)
    expect(countAt(2, 9_551_447)).toBe(9_551_447)
    expect(countAt(-1, 10)).toBe(0)
  })
  it('is monotonic', () => {
    let last = -1
    for (let i = 0; i <= 20; i++) {
      const v = countAt(i / 20, 1000)
      expect(v).toBeGreaterThanOrEqual(last)
      last = v
    }
  })
})

describe('useCountUp', () => {
  it('shows the final value at once when the user prefers reduced motion', () => {
    mockMotion(true)
    const { result } = renderHook(() => useCountUp(7_280_346))
    expect(result.current).toBe(7_280_346)
  })
  it('starts from 0 when motion is allowed', () => {
    mockMotion(false)
    vi.stubGlobal('requestAnimationFrame', vi.fn(() => 1))
    vi.stubGlobal('cancelAnimationFrame', vi.fn())
    const { result } = renderHook(() => useCountUp(7_280_346))
    expect(result.current).toBe(0)
  })
})
