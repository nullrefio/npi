import { describe, expect, it } from 'vitest'
import { PREVIEW_ROWS, parseCsv, summarizeVerify } from './bulk'

describe('parseCsv', () => {
  it('reads quotes, commas, line breaks inside quotes, blank lines and a byte-order mark', () => {
    expect(parseCsv('﻿a,"b,c"\r\n\r\n"x ""q"" y","l1\nl2"\n')).toEqual([
      ['a', 'b,c'],
      ['x "q" y', 'l1\nl2'],
    ])
  })

  it('keeps an empty last field and a final record with no line break', () => {
    expect(parseCsv('a,b,\n1,2,')).toEqual([
      ['a', 'b', ''],
      ['1', '2', ''],
    ])
  })
})

const header = 'row,npi,npi_valid,found,status,last_name_match,name,excluded,as_of_nppes,as_of_oig_leie,as_of_cms_revoked'
const line = (n: number, found: string, status: string, match: string, excluded: string, valid = 'Yes') =>
  `${n},100000000${n},${valid},${found},${status},${match},Person ${n},${excluded},2026-10-04,,`

describe('summarizeVerify', () => {
  it('counts what the file says and keeps only the as-of dates that exist', () => {
    const csv = [
      header,
      line(1, 'Yes', 'Active', 'Yes', 'No'),
      line(2, 'Yes', 'Deactivated', 'NotProvided', 'Yes'),
      line(3, 'No', 'NotFound', 'No', ''),
      line(4, 'No', 'NotFound', 'NotProvided', '', 'No'),
    ].join('\r\n')

    const s = summarizeVerify(csv)

    expect(s).toMatchObject({ rows: 4, found: 2, notFound: 2, invalidNpi: 1, deactivated: 1, excluded: 1, nameMismatch: 1 })
    expect(s.asOf).toEqual([{ column: 'as_of_nppes', date: '2026-10-04' }])
  })

  it('previews only the first rows but counts all of them', () => {
    const rows = Array.from({ length: PREVIEW_ROWS + 20 }, (_, i) => line(i + 1, 'Yes', 'Active', 'Yes', 'No'))

    const s = summarizeVerify([header, ...rows].join('\n'))

    expect(s.rows).toBe(PREVIEW_ROWS + 20)
    expect(s.preview).toHaveLength(PREVIEW_ROWS)
    expect(s.preview[0].row).toBe('1')
  })

  it('handles a header-only file', () => {
    expect(summarizeVerify(header)).toMatchObject({ rows: 0, found: 0, preview: [], asOf: [] })
  })
})
