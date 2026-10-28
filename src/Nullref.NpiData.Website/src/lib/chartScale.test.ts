import { describe, expect, it } from 'vitest'
import { bands, foldOther, formatCompact, formatPercent, labelStep, niceTicks, slotClass, slotOf } from './chartScale'

describe('chartScale', () => {
  it('niceTicks starts at zero and covers the max', () => {
    for (const max of [1, 7, 93, 1234, 0.4]) {
      const t = niceTicks(max)
      expect(t[0]).toBe(0)
      expect(t[t.length - 1]).toBeGreaterThanOrEqual(max)
    }
    expect(niceTicks(0)).toEqual([0, 1])
    expect(niceTicks(100)).toEqual([0, 25, 50, 75, 100])
  })
  it('formats compact numbers', () => {
    expect(formatCompact(950)).toBe('950')
    expect(formatCompact(12400)).toBe('12.4K')
    expect(formatCompact(3400000)).toBe('3.4M')
    expect(formatCompact(2e9)).toBe('2B')
  })
  it('formats percent with a floor label', () => {
    expect(formatPercent(1, 1000)).toBe('<1%')
    expect(formatPercent(1, 4)).toBe('25%')
    expect(formatPercent(0, 0)).toBe('0%')
  })
  it('assigns slots in fixed order and folds the seventh to neutral', () => {
    expect([0, 1, 5].map(slotOf)).toEqual([1, 2, 6])
    expect(slotOf(6)).toBe(0)
    expect(slotClass(6)).toBe('other')
  })
  it('folds the tail into Other and sorts descending', () => {
    const out = foldOther([{ label: 'a', value: 1 }, { label: 'b', value: 5 }, { label: 'c', value: 3 }, { label: 'd', value: 2 }], 2)
    expect(out.map((o) => o.label)).toEqual(['b', 'c', 'Other'])
    expect(out[2].value).toBe(3)
    expect(foldOther([{ label: 'a', value: 1 }], 2)).toHaveLength(1)
  })
  it('bands and label steps', () => {
    const b = bands(3, 100, 2)
    expect(b).toHaveLength(3)
    expect(b[2].x + b[2].w).toBeCloseTo(100)
    expect(labelStep(120, 8)).toBe(15)
    expect(labelStep(5, 8)).toBe(1)
  })
})
