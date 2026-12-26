import { describe, expect, it } from 'vitest'
import { parseHcpcs } from './hcpcs'

describe('parseHcpcs', () => {
  it('keeps whole five character codes, upper case, without repeats', () => {
    expect(parseHcpcs('27447, 99214;g0439 99214')).toEqual(['27447', '99214', 'G0439'])
  })
  it('ignores a half typed code and an empty trailing item', () => {
    expect(parseHcpcs('27447, 992')).toEqual(['27447'])
    expect(parseHcpcs('27447, ')).toEqual(['27447'])
    expect(parseHcpcs('')).toEqual([])
  })
  it('keeps at most 20 codes, the most the API takes', () => {
    const many = Array.from({ length: 25 }, (_, i) => `9921${String.fromCharCode(65 + (i % 26))}`).join(',')
    expect(parseHcpcs(many)).toHaveLength(20)
  })
})
