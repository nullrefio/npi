import type { CSSProperties } from 'react'

/** The bright palette from the theme (all pass AA with dark text on top, which the avatars use). */
const TONES = [
  'var(--color-accent)',
  'var(--color-amber)',
  'var(--color-pink)',
  'var(--color-sky)',
  'var(--color-violet)',
]

/** A stable colour for a seed (an NPI, a code), so a provider keeps its colour everywhere. */
export function toneFor(seed: string | null | undefined): string {
  const s = seed ?? ''
  let h = 0
  for (let i = 0; i < s.length; i++) h = (h * 31 + s.charCodeAt(i)) >>> 0
  return TONES[h % TONES.length]
}

export const toneStyle = (seed: string | null | undefined): CSSProperties =>
  ({ '--tone': toneFor(seed) }) as CSSProperties

/** "FERRONI, BRYAN R" / "Acme Clinic" to two letters for an avatar. */
export function initials(displayName: string | null | undefined): string {
  const words = (displayName ?? '')
    .replace(/[^A-Za-z\s,'-]/g, ' ')
    .split(/[\s,]+/)
    .filter(Boolean)
  if (words.length === 0) return 'NP'
  // The API sends persons as "LAST, First ..."; a comma means last name first.
  const isLastFirst = (displayName ?? '').includes(',')
  const first = isLastFirst ? (words[1] ?? words[0]) : words[0]
  const last = isLastFirst ? words[0] : words[words.length - 1]
  const a = first[0] ?? ''
  const b = words.length > 1 ? (last[0] ?? '') : (first[1] ?? '')
  return (a + b).toUpperCase()
}

/** Whole years between an ISO date and now, or null when the date is missing or in the future. */
export function yearsSince(
  value: string | null | undefined,
  now: Date = new Date(),
): number | null {
  const m = /^(\d{4})-(\d{2})-(\d{2})/.exec(value ?? '')
  if (!m) return null
  const then = new Date(Number(m[1]), Number(m[2]) - 1, Number(m[3]))
  let years = now.getFullYear() - then.getFullYear()
  const beforeAnniversary =
    now.getMonth() < then.getMonth() ||
    (now.getMonth() === then.getMonth() && now.getDate() < then.getDate())
  if (beforeAnniversary) years -= 1
  return years < 0 ? null : years
}

/** "ATLANTA" + "GA" to "Atlanta, GA" is done by callers; this joins the non-empty parts. */
export const joinParts = (parts: (string | null | undefined)[], sep = ', ') =>
  parts.filter((p): p is string => !!p && p.trim().length > 0).join(sep)

/** "PracticeCity" to "Practice city". */
export function sortLabel(field: string): string {
  const spaced = field.replace(/([a-z])([A-Z])/g, '$1 $2').toLowerCase()
  const label = spaced.charAt(0).toUpperCase() + spaced.slice(1)
  if (field === 'DistanceMiles') return 'Distance'
  return label === 'Npi' ? 'NPI' : label.replace(/\bnpi\b/i, 'NPI')
}
