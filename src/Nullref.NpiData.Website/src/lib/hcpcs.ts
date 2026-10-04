export const CODE = /^[A-Za-z0-9]{5}$/

/** Splits typed text into the five character codes it holds (upper case, no repeats). Anything else is ignored until it is a whole code. */
export function parseHcpcs(text: string): string[] {
  const codes = text
    .split(/[\s,;]+/)
    .filter((c) => CODE.test(c))
    .map((c) => c.toUpperCase())
  return [...new Set(codes)].slice(0, 20)
}
