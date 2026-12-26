import { describe, expect, it } from 'vitest'
import { assignmentText, MAX_PAGES, parseSupplierParams, serializeSupplierParams } from './suppliers'

describe('supplier search parameters', () => {
  it('reads the filters from the address', () => {
    const s = parseSupplierParams(new URLSearchParams('q=oxygen&state=ga&category=A&category=B&assignment=1&page=3'))
    expect(s).toMatchObject({ search: 'oxygen', state: 'GA', categories: ['A', 'B'], acceptsAssignment: true, pageNumber: 3, pageSize: 25 })
  })
  it('falls back to the first page and no filters', () => {
    expect(parseSupplierParams(new URLSearchParams('page=abc'))).toMatchObject({ search: '', state: '', categories: [], acceptsAssignment: false, pageNumber: 1 })
    expect(parseSupplierParams(new URLSearchParams('page=-4')).pageNumber).toBe(1)
    expect(parseSupplierParams(new URLSearchParams('page=999999')).pageNumber).toBe(MAX_PAGES)
  })
  it('keeps at most ten categories and a two letter state', () => {
    const many = Array.from({ length: 14 }, (_, i) => `category=c${i}`).join('&')
    expect(parseSupplierParams(new URLSearchParams(`${many}&state=Georgia`))).toMatchObject({ state: 'GE' })
    expect(parseSupplierParams(new URLSearchParams(many)).categories).toHaveLength(10)
  })
  it('writes only what is set, and round trips', () => {
    expect(serializeSupplierParams(parseSupplierParams(new URLSearchParams())).toString()).toBe('')
    const q = 'q=oxygen&state=GA&category=Canes+and%2For+Crutches&assignment=1&page=2'
    expect(serializeSupplierParams(parseSupplierParams(new URLSearchParams(q))).toString()).toBe(q)
  })
})

describe('assignmentText', () => {
  it('treats not stated as neither yes nor no', () => {
    expect(assignmentText(true)).toBe('Accepts Medicare assignment')
    expect(assignmentText(false)).toContain('does not accept')
    expect(assignmentText(null)).toBe('Not stated in the file')
    expect(assignmentText(undefined)).toBe('Not stated in the file')
  })
})
