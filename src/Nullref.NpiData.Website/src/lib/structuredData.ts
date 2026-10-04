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
  const school = formatName(p.training?.medicalSchool)
  const hospitals = (p.facilities ?? [])
    .filter((f) => f.facilityName)
    .map((f) => ({ '@type': 'Hospital', name: formatName(f.facilityName) }))
  const groups = (p.groups ?? [])
    .filter((g) => g.groupName)
    .map((g) => ({ '@type': 'Organization', name: formatName(g.groupName) }))
  return {
    '@context': 'https://schema.org',
    '@type': isOrg ? 'MedicalOrganization' : 'Physician',
    ...(name ? { name } : {}),
    identifier: p.npi,
    ...(p.practicePhone ? { telephone: p.practicePhone } : {}),
    ...(address ? { address } : {}),
    ...(p.primaryTaxonomy ? { medicalSpecialty: p.primaryTaxonomy } : {}),
    // from CMS Doctors and Clinicians, when the file lists the provider; individuals only
    ...(!isOrg && school ? { alumniOf: { '@type': 'EducationalOrganization', name: school } } : {}),
    ...(!isOrg && hospitals.length > 0 ? { hospitalAffiliation: hospitals } : {}),
    ...(!isOrg && groups.length > 0 ? { memberOf: groups } : {}),
  }
}

/** The JSON-LD as a string safe to put inside a script element (no closing-tag breakout). */
export const structuredDataScript = (p: Provider): string =>
  JSON.stringify(providerJsonLd(p)).replace(/</g, '\\u003c')
