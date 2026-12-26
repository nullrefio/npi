export function formatPhone(value: string | null | undefined): string {
  const d = (value ?? '').replace(/\D/g, '')
  if (d.length === 10) return `(${d.slice(0, 3)}) ${d.slice(3, 6)}-${d.slice(6)}`
  if (d.length === 11 && d.startsWith('1')) return formatPhone(d.slice(1))
  return value ?? ''
}

export function formatPostalCode(value: string | null | undefined): string {
  const v = (value ?? '').trim()
  return /^\d{9}$/.test(v) ? `${v.slice(0, 5)}-${v.slice(5)}` : v
}

function titleCase(value: string): string {
  return value
    .toLowerCase()
    .replace(/(^|[\s\-'.(])([a-z])/g, (_, p: string, c: string) => p + c.toUpperCase())
}

/** The API sends names in the registry's upper case. */
export function formatName(value: string | null | undefined): string {
  return value ? titleCase(value) : ''
}

export function formatCredential(value: string | null | undefined): string {
  return (value ?? '').trim()
}

/** An as-of date from the API, or null when it is missing or a placeholder (a year before 1900, such as 0001-01-01), so a fallback can take over. */
export function realDate(value: string | null | undefined): string | null {
  if (!value) return null
  const year = Number(/^(\d{4})/.exec(value)?.[1])
  return year >= 1900 ? value : null
}

export function formatDate(value: string | null | undefined): string {
  if (!value) return ''
  const m = /^(\d{4})-(\d{2})-(\d{2})/.exec(value)
  if (!m) return value
  const months = [
    'Jan',
    'Feb',
    'Mar',
    'Apr',
    'May',
    'Jun',
    'Jul',
    'Aug',
    'Sep',
    'Oct',
    'Nov',
    'Dec',
  ]
  return `${months[Number(m[2]) - 1]} ${Number(m[3])}, ${m[1]}`
}

export function formatAddress(parts: {
  line1?: string | null
  line2?: string | null
  city?: string | null
  state?: string | null
  postalCode?: string | null
}): string[] {
  const lines = [parts.line1, parts.line2].filter((l): l is string => !!l).map(formatName)
  const cityLine = [
    parts.city ? formatName(parts.city) : '',
    [parts.state, formatPostalCode(parts.postalCode)].filter(Boolean).join(' '),
  ]
    .filter(Boolean)
    .join(', ')
  if (cityLine) lines.push(cityLine)
  return lines
}

export function mapLink(lines: string[]): string {
  return `https://www.google.com/maps/search/?api=1&query=${encodeURIComponent(lines.join(', '))}`
}

export const nppesUrl = (npi: string) => `https://npiregistry.cms.hhs.gov/provider-view/${npi}`

/** "0.0" is the center ZIP itself; whole miles from ten up, one decimal below. */
export function formatMiles(miles: number): string {
  if (miles === 0) return 'same ZIP'
  return miles >= 10 ? `${Math.round(miles)} mi` : `${miles.toFixed(1)} mi`
}
