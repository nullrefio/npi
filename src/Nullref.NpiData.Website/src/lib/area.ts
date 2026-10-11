import type { AreaWage } from './api'

/** "77.2" under ten, whole numbers above: a rate per 100,000 is never more precise than the data. */
export function formatRate(n: number): string {
  return n < 10 ? n.toFixed(1) : Math.round(n).toLocaleString('en-US')
}

export const formatMoney = (n: number): string => `$${Math.round(n).toLocaleString('en-US')}`

export const formatPercent = (n: number): string => `${n.toFixed(1)}%`

/**
 * "77 per 100,000 people (the state: 80)". The comparison is the plain statement of two numbers, never a verdict: the counts come from
 * practice addresses in the registry.
 */
export function supplyText(
  per100k: number | null | undefined,
  statePer100k: number | null | undefined,
): string | null {
  if (per100k === null || per100k === undefined) return null
  const state =
    statePer100k === null || statePer100k === undefined
      ? ''
      : ` (the state: ${formatRate(statePer100k)})`
  return `${formatRate(per100k)} per 100,000 people${state}`
}

/**
 * The wage line, always worded as the occupation's wage in the area: "BLS median wage for Physical Therapists in Atlanta, 2024: $91,950 a
 * year. This is not this provider's pay." Null when BLS gives no median (it withholds some).
 */
export function wageText(wage: AreaWage | null | undefined, subject = 'this provider'): string | null {
  if (!wage || wage.annualMedian === null || wage.annualMedian === undefined) return null
  const where = wage.areaName ? ` in ${wage.areaName}` : ''
  return `BLS median wage for ${wage.occupationTitle}${where}, ${wage.year}: ${formatMoney(wage.annualMedian)} a year. This is not ${subject}’s pay.`
}
