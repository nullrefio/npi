import { describe, expect, it } from 'vitest'
import {
  EMPTY_CHANGES,
  changeSource,
  nextState,
  parseChangesParams,
  previousState,
  serializeChangesParams,
  typeLabel,
  withFilters,
} from './changes'

describe('changes URL state', () => {
  it('round trips types, state, cursor and trail', () => {
    const state = { types: ['ExclusionAdded', 'Deactivated'] as const, state: 'GA', before: 900, trail: [0, 1500] }
    const params = serializeChangesParams({ ...state, types: [...state.types] })
    expect(params.toString()).toBe('type=ExclusionAdded&type=Deactivated&state=GA&before=900&trail=0%2C1500')
    expect(parseChangesParams(params)).toEqual({ ...state, types: [...state.types] })
  })

  it('drops anything it does not recognize', () => {
    const parsed = parseChangesParams(new URLSearchParams('type=Bogus&type=NameChanged&state=Georgia&before=-4&trail=x,2,'))
    expect(parsed).toEqual({ types: ['NameChanged'], state: '', before: null, trail: [2] })
  })

  it('upper-cases a state and keeps defaults out of the URL', () => {
    expect(parseChangesParams(new URLSearchParams('state=ga')).state).toBe('GA')
    expect(serializeChangesParams(EMPTY_CHANGES).toString()).toBe('')
  })

  it('walks forward and back through the trail, with 0 standing for the newest page', () => {
    const page2 = nextState(EMPTY_CHANGES, 500)
    expect(page2).toEqual({ ...EMPTY_CHANGES, before: 500, trail: [0] })
    const page3 = nextState(page2, 250)
    expect(page3).toEqual({ ...EMPTY_CHANGES, before: 250, trail: [0, 500] })
    expect(previousState(page3)).toEqual(page2)
    expect(previousState(page2)).toEqual(EMPTY_CHANGES)
    expect(previousState(EMPTY_CHANGES)).toBeNull()
  })

  it('a filter change starts again from the newest change', () => {
    expect(withFilters(['NameChanged'], 'TX')).toEqual({ types: ['NameChanged'], state: 'TX', before: null, trail: [] })
  })
})

describe('change wording', () => {
  it('names every type and falls back for an unknown one', () => {
    expect(typeLabel('ExclusionAdded')).toBe('Exclusion listed')
    expect(typeLabel('SomethingNew')).toBe('Change')
  })

  it('links the source that holds the change', () => {
    expect(changeSource({ changeType: 'ExclusionAdded', npi: '1234567893' }).label).toBe('HHS-OIG exclusions list')
    expect(changeSource({ changeType: 'NameChanged', npi: '1234567893' }).url).toContain('1234567893')
  })
})
