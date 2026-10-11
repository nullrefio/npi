import { Link } from 'react-router-dom'
import { ContactLine } from '../components/ContactLine'
import { LEGAL_UPDATED } from '../lib/legal'
import { useDocumentMeta } from '../lib/useDocumentMeta'

export default function RemovalPage() {
  useDocumentMeta(
    'Corrections and address removal | NPI Data',
    'How to get a record corrected at its source, and how a provider can ask for a street address to be hidden for safety.',
  )
  return (
    <article className="prose">
      <h1>Corrections and address removal</h1>
      <p className="muted">Last updated {LEGAL_UPDATED}</p>

      <h2>Corrections go to the source</h2>
      <p>
        This site copies public registries. It does not own or edit their records, so it cannot
        correct, add or remove one. If something is wrong, ask the publisher to fix it. The fix reaches
        this site the next time we load that source. The{' '}
        <Link to="/data-disclaimer">data disclaimer</Link> names, for each source, who to ask.
      </p>
      <ul>
        <li>
          <strong>Name, address, taxonomy or license in the NPI record:</strong> the provider updates
          it in{' '}
          <a href="https://nppes.cms.hhs.gov/" target="_blank" rel="noopener noreferrer">
            NPPES
          </a>
          .
        </li>
        <li>
          <strong>An exclusion listing:</strong> contact the{' '}
          <a href="https://oig.hhs.gov/exclusions/" target="_blank" rel="noopener noreferrer">
            HHS Office of Inspector General
          </a>
          .
        </li>
        <li>
          <strong>A state license:</strong> the state board that issued it.
        </li>
      </ul>

      <h2>Hiding a street address for safety</h2>
      <p>
        There is one thing we do ourselves. If a provider has a documented safety reason (for example
        a protective order or a threat), we can <strong>hide the street address</strong> of their
        practice location, their mailing address, or both. Then:
      </p>
      <ul>
        <li>The street lines are not shown, in the site, the API or a PDF. The ZIP code is cut to five digits.</li>
        <li>
          The provider can still be found, by name, NPI, city, ZIP code or distance. The city, state
          and phone number NPPES publishes stay shown.
        </li>
        <li>
          The NPI, name, licenses, exclusions and every other record stay as published. This is not a
          way to remove a provider from the site.
        </li>
        <li>
          The same address stays public at NPPES until the provider changes it there. We recommend
          they do, because a hidden address here is still visible at the source.
        </li>
      </ul>
      <p>
        To ask, write to the contact below with the NPI, which address (practice, mailing or both),
        and a short description of the safety reason. We review each request by hand, may ask for
        documentation, and keep what you send for review only. We will tell you what we decided.
      </p>

      <h2>Contact</h2>
      <ContactLine />
    </article>
  )
}
