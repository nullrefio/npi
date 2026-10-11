import { Link } from 'react-router-dom'
import { ContactLine } from '../components/ContactLine'
import { LEGAL_UPDATED } from '../lib/legal'
import { useDocumentMeta } from '../lib/useDocumentMeta'

export default function TermsPage() {
  useDocumentMeta(
    'Terms of use | NPI Data',
    'The terms for using NPI Data: public data provided as is, not a credentialing service, and the limits that apply.',
  )
  return (
    <article className="prose">
      <h1>Terms of use</h1>
      <p className="muted">Last updated {LEGAL_UPDATED}</p>

      <h2>What this site is</h2>
      <p>
        NPI Data is a lookup tool. It copies public registries and public data files into one
        searchable place, and it shows each record as the publisher released it. Where the
        publishers disagree with each other, so does this site. See{' '}
        <Link to="/data-disclaimer">the data disclaimer</Link> for each source.
      </p>

      <h2>Not a credentialing or verification service</h2>
      <p>
        This site does not verify anyone&rsquo;s identity, license, certification, exclusion status
        or fitness to practice. Its data can be out of date, incomplete or wrong, because it is
        reported by providers and published on the publishers&rsquo; schedules. A provider who does
        not appear in a file may still be enrolled, licensed or practicing. A provider who does
        appear is shown only as that file states.
      </p>
      <p>
        <strong>Verifying a provider at the primary source is your responsibility.</strong> The
        primary source is the registry or board that holds the record: NPPES for the NPI, the state
        board for a license, the HHS Office of Inspector General for exclusions. Do not rely on this
        site alone for a decision about hiring, credentialing, billing, referral or care.
      </p>

      <h2>Provided as is</h2>
      <p>
        The site and its API are provided &ldquo;as is&rdquo;, without a warranty of any kind. To the
        extent the law allows, Nullref.io is not liable for loss that comes from using the site, its
        data or its API, or from the site being unavailable.
      </p>

      <h2>Acceptable use</h2>
      <ul>
        <li>
          The site and the <Link to="/documentation">open API</Link> need no account. Requests are
          limited per network address. A request over the limit is answered with HTTP 429, and the
          limit applies to everyone alike. Do not try to get around it.
        </li>
        <li>Do not disrupt the service or try to reach anything other than the public data it offers.</li>
        <li>
          Do not use the site to find, follow or harass a person. If a provider has a safety reason
          to hide an address, see <Link to="/removal">removal and corrections</Link>.
        </li>
        <li>
          Follow the law that applies to your use of the data, including any that governs how a
          provider&rsquo;s record may be used in a decision about them.
        </li>
      </ul>

      <h2>Sources and their terms</h2>
      <p>
        The data belongs to its publishers (CMS, HHS-OIG, HRSA, the US Census Bureau and the state
        boards listed on the <Link to="/about#sources">About page</Link>). It is published for public
        use. This site claims no ownership of it. Open Payments data is published so the public can
        see industry payments; a payment on a record is not evidence of wrongdoing.
      </p>

      <h2>Changes</h2>
      <p>
        These terms can change. The date at the top shows the latest version. Using the site after a
        change means you accept the new terms.
      </p>

      <h2>Contact</h2>
      <ContactLine />
    </article>
  )
}
