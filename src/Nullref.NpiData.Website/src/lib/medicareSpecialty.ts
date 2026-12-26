import { MAX_MEDICARE_SPECIALTIES } from './searchParams'

/** A CMS Medicare provider type code such as 14-08 (digits, letters and hyphens, up to 10 characters). */
export const MEDICARE_TYPE_CODE = /^[A-Za-z0-9-]{1,10}$/

/** Splits typed text into the provider type codes it holds (upper case, no repeats, at most the limit). Anything else is ignored. */
export function parseMedicareSpecialties(text: string): string[] {
  const codes = text
    .split(/[\s,;]+/)
    .filter((c) => MEDICARE_TYPE_CODE.test(c))
    .map((c) => c.toUpperCase())
  return [...new Set(codes)].slice(0, MAX_MEDICARE_SPECIALTIES)
}

/** The typed pieces that are not a code, and the codes beyond the limit, so the box can say what it is not using. */
export function ignoredMedicareSpecialties(text: string): string[] {
  const pieces = text.split(/[\s,;]+/).filter(Boolean)
  const bad = pieces.filter((c) => !MEDICARE_TYPE_CODE.test(c))
  const valid = [...new Set(pieces.filter((c) => MEDICARE_TYPE_CODE.test(c)).map((c) => c.toUpperCase()))]
  return [...bad, ...valid.slice(MAX_MEDICARE_SPECIALTIES)]
}
