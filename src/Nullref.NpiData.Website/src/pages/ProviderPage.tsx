import { Link, useParams } from 'react-router-dom'
import { StatusBadge } from '../components/StatusBadge'
import { SkeletonRows } from '../components/Skeleton'
import { ApiError } from '../lib/api'
import type { Provider } from '../lib/api'
import {
  formatAddress,
  formatCredential,
  formatDate,
  formatName,
  formatPhone,
  mapLink,
  nppesUrl,
} from '../lib/format'
import { useProvider } from '../lib/queries'
import { providerJsonLd } from '../lib/structuredData'
import { useDocumentMeta } from '../lib/useDocumentMeta'

function Row({ label, value }: { label: string; value?: string | null }) {
  if (!value) return null
  return (
    <>
      <dt>{label}</dt>
      <dd>{value}</dd>
    </>
  )
}

function Address({
  title,
  lines,
  phone,
}: {
  title: string
  lines: string[]
  phone?: string | null
}) {
  if (lines.length === 0 && !phone) return null
  return (
    <section className="card">
      <h2>{title}</h2>
      {lines.map((l) => (
        <div key={l}>{l}</div>
      ))}
      {phone ? <div>{formatPhone(phone)}</div> : null}
      {lines.length > 0 ? (
        <p>
          <a href={mapLink(lines)} rel="noreferrer">
            View on map
          </a>
        </p>
      ) : null}
    </section>
  )
}

function Detail({ p }: { p: Provider }) {
  const isOrg = p.entityType === 'Organization'
  const name = formatName(isOrg ? p.organizationName : p.displayName)
  const practice = formatAddress({
    line1: p.practiceAddressLine1,
    line2: p.practiceAddressLine2,
    city: p.practiceCity,
    state: p.practiceState,
    postalCode: p.practicePostalCode,
  })
  const mailing = formatAddress({
    line1: p.mailingAddressLine1,
    line2: p.mailingAddressLine2,
    city: p.mailingCity,
    state: p.mailingState,
    postalCode: p.mailingPostalCode,
  })
  const description = `${name}${p.primaryTaxonomy ? `, ${p.primaryTaxonomy}` : ''}. NPI ${p.npi}.`
  useDocumentMeta(`${name || p.npi} (NPI ${p.npi}) | NPI Registry Lookup`, description)
  const hasOfficial = p.authorizedOfficialFirstName || p.authorizedOfficialLastName

  return (
    <article>
      <script
        type="application/ld+json"
        dangerouslySetInnerHTML={{
          __html: JSON.stringify(providerJsonLd(p)).replace(/</g, '\\u003c'),
        }}
      />
      <h1>
        {name || p.npi}
        {!isOrg && formatCredential(p.credential) ? `, ${formatCredential(p.credential)}` : ''}{' '}
        <StatusBadge isActive={p.isActive} date={formatDate(p.deactivationDate)} />
      </h1>
      <p>
        NPI <strong>{p.npi}</strong>{' '}
        <button
          type="button"
          className="btn btn-quiet"
          onClick={() => void navigator.clipboard?.writeText(p.npi)}
        >
          Copy NPI
        </button>{' '}
        <a href={nppesUrl(p.npi)} rel="noreferrer">
          View in the CMS NPPES registry
        </a>
      </p>

      <div className="detail-grid">
        <section className="card">
          <h2>Overview</h2>
          <dl>
            <Row label="Type" value={isOrg ? 'Organization' : 'Individual'} />
            <Row label="Name suffix" value={p.nameSuffix} />
            <Row label="Middle name" value={formatName(p.middleName)} />
            <Row
              label="Sex"
              value={
                p.sex && p.sex !== 'Unknown'
                  ? p.sex === 'NotSpecified'
                    ? 'Not specified'
                    : p.sex
                  : undefined
              }
            />
            <Row
              label="Other / former name"
              value={
                [formatName(p.otherFirstName), formatName(p.otherLastName)]
                  .filter(Boolean)
                  .join(' ') || undefined
              }
            />
            <Row
              label="Other name type"
              value={p.otherNameType && p.otherNameType !== 'Unknown' ? p.otherNameType : undefined}
            />
            <Row label="NPI since" value={formatDate(p.enumerationDate)} />
            <Row label="Record updated" value={formatDate(p.lastUpdateDate)} />
            <Row label="Last certified" value={formatDate(p.certificationDate)} />
            <Row label="Deactivated" value={formatDate(p.deactivationDate)} />
            <Row label="Reactivated" value={formatDate(p.reactivationDate)} />
          </dl>
        </section>
        <Address title="Practice location" lines={practice} phone={p.practicePhone} />
        <Address title="Mailing address" lines={mailing} phone={p.mailingPhone} />
        {hasOfficial ? (
          <section className="card">
            <h2>Authorized official</h2>
            <dl>
              <Row
                label="Name"
                value={[
                  formatName(p.authorizedOfficialFirstName),
                  formatName(p.authorizedOfficialLastName),
                ]
                  .filter(Boolean)
                  .join(' ')}
              />
              <Row label="Title" value={formatName(p.authorizedOfficialTitle)} />
              <Row label="Phone" value={formatPhone(p.authorizedOfficialPhone)} />
            </dl>
          </section>
        ) : null}
      </div>

      {p.taxonomies && p.taxonomies.length > 0 ? (
        <section className="card" style={{ marginTop: '1rem' }}>
          <h2>Specialties and licenses</h2>
          <table className="results-table" style={{ display: 'table' }}>
            <thead>
              <tr>
                <th>Specialty</th>
                <th>Code</th>
                <th>License</th>
              </tr>
            </thead>
            <tbody>
              {p.taxonomies.map((t) => (
                <tr key={`${t.slot}-${t.taxonomyCode}`}>
                  <td>
                    {t.displayName ?? t.classification ?? ''}{' '}
                    {t.isPrimary ? <span className="badge badge-active">Primary</span> : null}
                  </td>
                  <td>{t.taxonomyCode}</td>
                  <td>{[t.licenseStateCode, t.licenseNumber].filter(Boolean).join(' ')}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      ) : null}
    </article>
  )
}

export default function ProviderPage() {
  const { npi = '' } = useParams()
  const valid = /^\d{10}$/.test(npi)
  const query = useProvider(valid ? npi : '')
  useDocumentMeta(valid ? `NPI ${npi} | NPI Registry Lookup` : 'Invalid NPI | NPI Registry Lookup')

  if (!valid) {
    return (
      <section className="card" role="alert">
        <h1>Invalid NPI</h1>
        <p>
          An NPI is exactly 10 digits. <Link to="/search">Search by name instead</Link>.
        </p>
      </section>
    )
  }
  if (query.isPending) return <SkeletonRows rows={4} />
  if (query.error) {
    const e = query.error instanceof ApiError ? query.error : null
    return (
      <section className="card" role="alert">
        <h1>{e?.status === 404 ? 'No provider with that NPI' : 'Could not load this provider'}</h1>
        <p>
          {e?.status === 404
            ? `NPI ${npi} is not in the registry data.`
            : (e?.message ?? 'Please try again.')}
        </p>
        <p>
          <Link to="/search">Search providers</Link>
        </p>
      </section>
    )
  }
  return <Detail p={query.data} />
}
