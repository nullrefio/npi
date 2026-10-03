import type { Provider } from './api'
import { formatName } from './format'

/** schema.org JSON-LD built from API data only; missing fields are left out. */
export function providerJsonLd(p: Provider): Record<string, unknown> {
  const isOrg = p.entityType === 'Organization'
  const name = formatName(isOrg ? p.organizationName : p.displayName)
  const address =
    p.practiceAddressLine1 || p.practiceCity
      ? {
          '@type': 'PostalAddress',
          ...(p.practiceAddressLine1 ? { streetAddress: formatName(p.practiceAddressLine1) } : {}),
          ...(p.practiceCity ? { addressLocality: formatName(p.practiceCity) } : {}),
          ...(p.practiceState ? { addressRegion: p.practiceState } : {}),
          ...(p.practicePostalCode ? { postalCode: p.practicePostalCode } : {}),
        }
      : undefined
  return {
    '@context': 'https://schema.org',
    '@type': isOrg ? 'MedicalOrganization' : 'Physician',
    ...(name ? { name } : {}),
    identifier: p.npi,
    ...(p.practicePhone ? { telephone: p.practicePhone } : {}),
    ...(address ? { address } : {}),
    ...(p.primaryTaxonomy ? { medicalSpecialty: p.primaryTaxonomy } : {}),
  }
}

/** The JSON-LD as a string safe to put inside a script element (no closing-tag breakout). */
export const structuredDataScript = (p: Provider): string =>
  JSON.stringify(providerJsonLd(p)).replace(/</g, '\\u003c')
