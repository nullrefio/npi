import { describe, expect, it } from 'vitest'
import type { SourceCatalog, SourceEntry } from './api'
import { filterCatalog, keyLabel, matchedPercent, stateLabel } from './sourceCatalog'

const entry = (over: Partial<SourceEntry>): SourceEntry => ({
  kind: 'OigLeie',
  name: 'OIG exclusions',
  publisher: 'HHS OIG',
  group: 'g',
  keyedBy: 'Npi',
  updateSchedule: 'Monthly',
  coverage: 'Excluded people and entities.',
  state: 'Missing',
  ...over,
})

const catalog: SourceCatalog = {
  checkedTimestamp: '2026-10-19T00:00:00',
  sourceCount: 3,
  loadedCount: 2,
  freshCount: 1,
  staleCount: 1,
  groups: [
    {
      title: 'Registry',
      value: 'registry',
      sources: [
        entry({ kind: 'NppesFull', name: 'NPPES registry', publisher: 'CMS', state: 'Fresh', lastLoadedTimestamp: '2026-10-10T00:00:00' }),
        entry({ kind: 'CmsRevoked', name: 'Revoked', publisher: 'CMS', state: 'Stale', lastLoadedTimestamp: '2026-01-01T00:00:00' }),
      ],
    },
    { title: 'Exclusions', value: 'exclusions', sources: [entry({})] },
  ],
}

describe('filterCatalog', () => {
  it('keeps everything with no search and the all filter', () => {
    expect(filterCatalog(catalog, '', 'all').flatMap((g) => g.sources)).toHaveLength(3)
  })
  it('searches name, publisher and kind, and drops empty groups', () => {
    const groups = filterCatalog(catalog, 'oig', 'all')
    expect(groups.map((g) => g.value)).toEqual(['exclusions'])
  })
  it('filters by freshness', () => {
    expect(filterCatalog(catalog, '', 'loaded').flatMap((g) => g.sources)).toHaveLength(2)
    expect(filterCatalog(catalog, '', 'stale').flatMap((g) => g.sources.map((s) => s.kind))).toEqual(['CmsRevoked'])
    expect(filterCatalog(catalog, '', 'missing').flatMap((g) => g.sources.map((s) => s.kind))).toEqual(['OigLeie'])
  })
})

describe('labels', () => {
  it('words the freshness state', () => {
    expect(stateLabel(entry({ state: 'Fresh' }))).toBe('Up to date')
    expect(stateLabel(entry({ state: 'Stale' }))).toBe('Overdue')
    expect(stateLabel(entry({ state: 'Unknown', lastLoadedTimestamp: '2026-01-01T00:00:00' }))).toBe('Loaded')
    expect(stateLabel(entry({ state: 'Unknown' }))).toBe('Not loaded')
  })
  it('words the key and the match share', () => {
    expect(keyLabel('Npi')).toBe('Matched by NPI')
    expect(keyLabel('Unknown')).toBe('')
    expect(matchedPercent(0.9746)).toBe('97.5%')
    expect(matchedPercent(1)).toBe('100%')
    expect(matchedPercent(null)).toBe('')
  })
})
