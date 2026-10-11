/** Helpers for the bulk verify page and the export button: reading the CSV the API returns, summarizing it, and saving it as a file. */

/** The most rows the verify page previews. */
export const PREVIEW_ROWS = 50

/** The largest search the API exports in full (the same window as deep paging). */
export const EXPORT_MAX_ROWS = 10_000

/** Reads CSV text (RFC 4180: quoted fields, doubled quotes, line breaks in quotes). Blank lines are skipped. */
export function parseCsv(text: string): string[][] {
  const records: string[][] = []
  let record: string[] = []
  let field = ''
  let quoted = false
  const src = text.charCodeAt(0) === 0xfeff ? text.slice(1) : text
  const endField = () => {
    record.push(field)
    field = ''
  }
  const endRecord = () => {
    endField()
    if (record.length > 1 || record[0] !== '') records.push(record)
    record = []
  }
  for (let i = 0; i < src.length; i++) {
    const c = src[i]
    if (quoted) {
      if (c === '"') {
        if (src[i + 1] === '"') {
          field += '"'
          i++
        } else quoted = false
      } else field += c
    } else if (c === '"' && field === '') quoted = true
    else if (c === ',') endField()
    else if (c === '\n') endRecord()
    else if (c !== '\r') field += c
  }
  if (field !== '' || record.length > 0) endRecord()
  return records
}

export interface VerifySummary {
  rows: number
  found: number
  notFound: number
  invalidNpi: number
  deactivated: number
  excluded: number
  nameMismatch: number
  header: string[]
  /** The first `PREVIEW_ROWS` rows, keyed by column name. */
  preview: Record<string, string>[]
  /** The as-of dates the file carries (from its first row): source label and date, skipping sources with no date. */
  asOf: { column: string; date: string }[]
}

/** Counts what a verify-batch result says, for the summary above the preview. */
export function summarizeVerify(csv: string): VerifySummary {
  const [header = [], ...body] = parseCsv(csv)
  const rows = body.map((r) => Object.fromEntries(header.map((h, i) => [h, r[i] ?? ''])) as Record<string, string>)
  const count = (column: string, value: string) => rows.filter((r) => r[column] === value).length
  return {
    rows: rows.length,
    found: count('found', 'Yes'),
    notFound: count('found', 'No'),
    invalidNpi: count('npi_valid', 'No'),
    deactivated: count('status', 'Deactivated'),
    excluded: count('excluded', 'Yes'),
    nameMismatch: count('last_name_match', 'No'),
    header,
    preview: rows.slice(0, PREVIEW_ROWS),
    asOf: header
      .filter((h) => h.startsWith('as_of_'))
      .map((h) => ({ column: h, date: rows[0]?.[h] ?? '' }))
      .filter((x) => x.date !== ''),
  }
}

/** Saves text as a file through a temporary link. Nothing is uploaded: the text came from the API and stays in the browser. */
export function saveCsv(csv: string, filename: string): void {
  const url = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' }))
  const a = document.createElement('a')
  a.href = url
  a.download = filename
  document.body.appendChild(a)
  a.click()
  a.remove()
  URL.revokeObjectURL(url)
}

/** Plain-language names for the as-of columns. */
export const AS_OF_LABELS: Record<string, string> = {
  as_of_nppes: 'NPPES registry',
  as_of_oig_leie: 'OIG exclusions list',
  as_of_cms_enrollment: 'Medicare enrollment',
  as_of_cms_opt_out: 'Medicare opt-out',
  as_of_cms_revoked: 'Medicare revocations',
  as_of_license_board: 'State license board',
}
