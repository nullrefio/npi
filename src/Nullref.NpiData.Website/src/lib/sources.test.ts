import { describe, expect, it } from 'vitest'
import type { HealthSource, ImportRun } from './api'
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
  it('marks a source stale only when the health check says so', () => {
    const health = [
      { fileKind: 'OigLeie', state: 'Stale' },
      { fileKind: 'HrsaHpsa', state: 'Fresh' },
      { fileKind: 'NppesFull', state: 'Missing' },
    ] as unknown as HealthSource[]
    const rows = sourceRows([run('OigLeie'), run('HrsaHpsa')], health)
    expect(rows.find((r) => r.kind === 'OigLeie')?.stale).toBe(true)
    expect(rows.find((r) => r.kind === 'HrsaHpsa')?.stale).toBe(false)
    expect(rows.find((r) => r.kind === 'NppesFull')?.stale).toBe(false)
    expect(rows.find((r) => r.kind === 'CmsOptOut')?.stale).toBe(false)
  })
  it('never marks anything stale without health data', () => {
    expect(sourceRows([run('OigLeie')]).every((r) => !r.stale)).toBe(true)
    expect(sourceRows([run('OigLeie')], []).every((r) => !r.stale)).toBe(true)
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
