import type { ExclusionView, SamExclusionView, StateMedicaidExclusionView } from '../lib/providerView'
import { SourceNote } from './SourceNote'

export const OIG_SEARCH_URL = 'https://exclusions.oig.hhs.gov/'
export const SAM_SEARCH_URL = 'https://sam.gov/search/?index=ex'

/**
 * The exclusion notices at the top of a provider page: one block per list that names the NPI. Shown only for an entry in effect.
 * Wording is factual: it says the NPI appears on the list, since when and under which authority, and sends the reader to the list's own
 * search to verify. It never says what the person did, never appears for a reinstated provider or for an NPI a list does not carry, and it
 * never merges the lists (an HHS exclusion in both OIG and SAM shows twice, once per list).
 */
export function ExclusionBanner({
  exclusions,
  samExclusions = [],
  stateExclusions = [],
}: {
  exclusions: ExclusionView[]
  samExclusions?: SamExclusionView[]
  stateExclusions?: StateMedicaidExclusionView[]
}) {
  if (exclusions.length === 0 && samExclusions.length === 0 && stateExclusions.length === 0) return null
  return (
    <>
      {exclusions.length > 0 ? (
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
      ) : null}
      {samExclusions.length > 0 ? (
        <section className="exclusion-banner" aria-label="SAM.gov exclusions notice">
          <h2>Listed on the SAM.gov exclusions list</h2>
          <ul>
            {samExclusions.map((x, i) => (
              <li key={`${x.agency}-${x.since}-${x.type}-${i}`}>
                {samLine(x)}
              </li>
            ))}
          </ul>
          <p>
            This NPI is named on an entry in the SAM.gov exclusions extract. Entries are matched by exact
            NPI only, and an NPI on that list is sometimes one that was entered for a different person or
            an employer, so check on SAM.gov that the entry is about this provider.{' '}
            <a href={SAM_SEARCH_URL} target="_blank" rel="noreferrer">
              Verify on SAM.gov
            </a>
            .
          </p>
          <SourceNote kind="GsaSamExclusions" label="SAM.gov Exclusions public extract" />
        </section>
      ) : null}
      {stateExclusions.length > 0 ? (
        <section className="exclusion-banner" aria-label="State Medicaid exclusion list notice">
          <h2>Listed on a state Medicaid exclusion list</h2>
          <ul>
            {stateExclusions.map((x, i) => (
              <li key={`${x.stateCode}-${x.since}-${x.action}-${i}`}>
                {stateLine(x)}
                {x.url ? (
                  <>
                    {' '}
                    <a href={x.url} target="_blank" rel="noreferrer">
                      Verify on the state&rsquo;s page ({x.stateCode})
                    </a>
                    .
                  </>
                ) : null}
              </li>
            ))}
          </ul>
          <p>
            This NPI is named on a list published by the state&rsquo;s Medicaid agency. Entries are
            matched by exact NPI only, and only some states&rsquo; lists are loaded here, so a
            provider who is not flagged has not been shown to be absent from every state list.
          </p>
          <SourceNote kind="StateMedicaidExclusion" label="State Medicaid exclusion lists" />
        </section>
      ) : null}
    </>
  )
}

/** One factual line for a state entry, built only from the fields the state prints. */
function stateLine(x: StateMedicaidExclusionView): string {
  const parts = [`${x.listName}`]
  if (x.action) parts.push(x.action)
  parts.push(x.since ? `listed since ${x.since}` : 'listing date not stated')
  parts.push(`term: ${x.until}`)
  return `${parts.join('; ')}.`
}

/** One factual line for a SAM entry, built only from the fields SAM prints. */
function samLine(x: SamExclusionView): string {
  const parts = [x.since ? `Listed since ${x.since}` : 'Listing date not stated']
  if (x.agency) parts.push(`by ${x.agency}`)
  const detail = [x.type, x.program ? `${x.program} program` : '', x.classification].filter(Boolean).join(', ')
  return `${parts.join(' ')}${detail ? `, ${detail}` : ''}. Term: ${x.until}.`
}
