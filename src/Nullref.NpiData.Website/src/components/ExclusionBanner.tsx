import type { ExclusionView } from '../lib/providerView'
import { SourceNote } from './SourceNote'

export const OIG_SEARCH_URL = 'https://exclusions.oig.hhs.gov/'

/**
 * The HHS-OIG exclusion notice at the top of a provider page. Shown only for an exclusion in effect. Wording is factual: it says the
 * NPI appears on the list, since when and under which authority, and sends the reader to OIG's own search to verify. It never says what
 * the person did, and it never appears for a reinstated provider or for an NPI the list does not carry.
 */
export function ExclusionBanner({ exclusions }: { exclusions: ExclusionView[] }) {
  if (exclusions.length === 0) return null
  return (
    <section className="exclusion-banner" aria-label="HHS-OIG exclusion list notice">
      <h2>Listed on the HHS-OIG exclusion list</h2>
      <ul>
        {exclusions.map((x, i) => (
          <li key={`${x.authority}-${x.since}-${i}`}>
            Listed since {x.since}, type {x.authority}
            {x.description ? ` (${x.description})` : ''}.
            {x.listedAs ? ` OIG lists this entry as ${x.listedAs}.` : ''}
          </li>
        ))}
      </ul>
      <p>
        This NPI matches an entry on the HHS Office of Inspector General list of excluded
        individuals and entities. Entries are matched by exact NPI only.{' '}
        <a href={OIG_SEARCH_URL} target="_blank" rel="noreferrer">
          Verify on OIG&rsquo;s own search
        </a>
        .
      </p>
      <SourceNote kind="OigLeie" label="HHS-OIG List of Excluded Individuals/Entities" />
    </section>
  )
}
