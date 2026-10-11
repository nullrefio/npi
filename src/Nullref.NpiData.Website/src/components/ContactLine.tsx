import { CONTACT_EMAIL, CONTACT_URL } from '../lib/legal'
import { ExternalLink } from './ExternalLink'

/** How to reach the operator. The address is shown only when one was configured for this build. */
export function ContactLine() {
  return (
    <p>
      Contact:{' '}
      {CONTACT_EMAIL ? (
        <>
          <a href={`mailto:${CONTACT_EMAIL}`}>{CONTACT_EMAIL}</a>, or{' '}
        </>
      ) : null}
      <ExternalLink href={CONTACT_URL}>Nullref.io</ExternalLink>.
    </p>
  )
}
