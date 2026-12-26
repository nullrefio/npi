import { Link } from 'react-router-dom'
import { ContactLine } from '../components/ContactLine'
import { LEGAL_UPDATED } from '../lib/legal'
import { useDocumentMeta } from '../lib/useDocumentMeta'

export default function PrivacyPage() {
  useDocumentMeta(
    'Privacy | NPI Data',
    'What NPI Data collects and keeps: no accounts, Google Analytics, and short-lived request logs.',
  )
  return (
    <article className="prose">
      <h1>Privacy</h1>
      <p className="muted">Last updated {LEGAL_UPDATED}</p>

      <h2>What you give us</h2>
      <p>
        Nothing. There are no accounts, no sign-in and no forms that ask who you are. You can search
        and use the open API without telling us anything.
      </p>

      <h2>Cookies and your browser</h2>
      <p>
        The site uses Google Analytics, which sets cookies (see <em>Analytics</em> below). It also
        remembers your light or dark theme choice in your browser&rsquo;s local storage. That value
        stays on your device and is never sent to us.
      </p>

      <h2>What the server logs</h2>
      <p>
        Like any web server, ours keeps a log of requests. Each entry holds the time, the network
        (IP) address, the page or API path, the status and how long the request took. We use it to
        keep the service running and to deal with abuse, including applying the request limit per
        address. Log files are kept for <strong>30 days</strong> and then deleted.
      </p>
      <p>
        The part of an address after a question mark (the search terms you typed) is{' '}
        <strong>not logged</strong> by our server. The path of a provider page contains the NPI that was opened, so
        that NPI is in the log.
      </p>

      <h2>ZIP code searches</h2>
      <p>
        When you search near a ZIP code, that five-digit ZIP is looked up through a geolocation
        service to find its center point. Nothing else about you or your visit is sent with it.
        Looked-up ZIP centers are stored; who asked is not.
      </p>

      <h2>Files and lists you upload</h2>
      <p>
        Where the site lets you upload a file or paste a list of NPIs, it is processed to answer your
        request and then discarded. <strong>Uploaded files and NPI lists are not stored, and their
        contents are not written to a log.</strong>
      </p>

      <h2>Analytics</h2>
      <p>
        We use <strong>Google Analytics</strong> to see how the site is used. A script from Google
        runs on the pages of this site, sets cookies in your browser (their names start with{' '}
        <code>_ga</code>) and sends Google information about your visit. That includes the address of
        the page you opened, which <strong>can contain your search terms or an NPI</strong>, details
        of your browser and device, and your network (IP) address, from which Google estimates your
        approximate location.
      </p>
      <p>
        Google handles this under its own{' '}
        <a href="https://policies.google.com/privacy" target="_blank" rel="noreferrer">
          privacy policy
        </a>
        . To stop it, block cookies or scripts from Google in your browser, or install Google&rsquo;s{' '}
        <a href="https://tools.google.com/dlpage/gaoptout" target="_blank" rel="noreferrer">
          opt-out add-on
        </a>
        .
      </p>

      <h2>The provider data itself</h2>
      <p>
        The provider records on this site come from public registries. How a provider can get a record
        corrected or an address hidden is on the <Link to="/removal">removal and corrections</Link>{' '}
        page.
      </p>

      <h2>Contact</h2>
      <ContactLine />
    </article>
  )
}
