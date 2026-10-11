import { describe, expect, it } from 'vitest'
import { disclaimerRows, SOURCE_LEGAL_NOTES } from './legal'
import { SOURCES } from './sources'

describe('legal source notes', () => {
  it('has a note for every source the site shows, so none falls back to the generic text', () => {
    for (const s of SOURCES) expect(SOURCE_LEGAL_NOTES[s.kind], s.kind).toBeDefined()
  })
  it('describes how each source is matched and where to correct it', () => {
    const rows = disclaimerRows()
    expect(rows).toHaveLength(SOURCES.length)
    for (const { source, note } of rows) {
      expect(note.match.length, source.kind).toBeGreaterThan(5)
      expect(note.correct.length, source.kind).toBeGreaterThan(5)
    }
  })
  it('links only to https addresses', () => {
    for (const note of Object.values(SOURCE_LEGAL_NOTES)) {
      if (note.correctUrl) expect(note.correctUrl.startsWith('https://')).toBe(true)
    }
  })
})
