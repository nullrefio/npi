import { describe, expect, it } from 'vitest'
import type { ImportRun } from './api'
import { DATA_GROUPS, SOURCES, sourceRows } from './sources'

const run = (fileKind: string, extra: Partial<ImportRun> = {}) =>
  ({ fileKind, startedTimestamp: '2026-09-02T10:00:00Z', finishedTimestamp: '2026-09-02T11:00:00Z', ...extra }) as unknown as ImportRun

describe('sourceRows', () => {
  it('lists every source once, loaded or not', () => {
    const rows = sourceRows([])
    expect(rows.map((r) => r.kind)).toEqual(SOURCES.map((s) => s.kind))
    expect(new Set(rows.map((r) => r.kind)).size).toBe(rows.length)
    expect(rows.every((r) => !r.loaded && r.asOf === '')).toBe(true)
  })
  it('prefers the publisher’s date, then the load date, and never invents one', () => {
    const rows = sourceRows([run('OigLeie', { sourceAsOfDate: '2026-08-01' }), run('HrsaHpsa')])
    expect(rows.find((r) => r.kind === 'OigLeie')?.asOf).toBe('2026-08-01')
    expect(rows.find((r) => r.kind === 'HrsaHpsa')?.asOf).toBe('2026-09-02T11:00:00Z')
    expect(rows.find((r) => r.kind === 'CmsOptOut')).toMatchObject({ loaded: false, asOf: '' })
  })
  it('every source belongs to exactly one home page group', () => {
    const grouped = DATA_GROUPS.flatMap((g) => g.kinds)
    expect(new Set(grouped).size).toBe(grouped.length)
    expect([...grouped].sort()).toEqual(SOURCES.map((s) => s.kind).sort())
    expect(DATA_GROUPS.every((g) => g.value && g.from && g.updated)).toBe(true)
  })
  it('every source says what it can and cannot tell you', () => {
    expect(SOURCES.every((s) => s.coverage.length > 20 && s.publisher && s.cadence)).toBe(true)
  })
})
