import { useState } from 'react'
import { Link } from 'react-router-dom'
import { useQueries } from '@tanstack/react-query'
import { fetchFeeSchedule } from '../lib/api'
import { FEATURED_CODES, PRICE_EXAMPLE_GROUPS, searchExamples } from '../lib/priceExamples'
import type { PriceExample } from '../lib/priceExamples'
import { formatDollars, localityRows, pricePath, summarize } from '../lib/priceMap'
import { queryKeys } from '../lib/queries'

const nameOf = (code: string): string => PRICE_EXAMPLE_GROUPS.flatMap((g) => g.items).find((x) => x.code === code)?.name ?? code

/** What the price page shows before a code is chosen: live amounts for a few common services, a search by name and every common service as a link. */
export function PriceBrowse() {
  const [text, setText] = useState('')
  const found = searchExamples(text)
  const searching = text.trim() !== ''

  const featured = useQueries({
    queries: FEATURED_CODES.map((code) => ({
      queryKey: queryKeys.feeSchedule(code, null),
      queryFn: () => fetchFeeSchedule(code),
      staleTime: 60 * 60 * 1000,
      retry: false,
    })),
  })

  return (
    <div className="price-browse">
      <section aria-labelledby="price-featured">
        <h2 id="price-featured">What Medicare allows for common services</h2>
        <p className="muted">
          The middle amount across all payment localities, in an office. Open one to see every area
          on a map.
        </p>
        <ul className="price-featured plain-list">
          {FEATURED_CODES.map((code, i) => {
            const q = featured[i]
            const s = q.data ? summarize(localityRows(q.data, 'NonFacility')) : null
            return (
              <li key={code}>
                <Link to={pricePath(code)} className="card price-featured-card">
                  <span className="price-featured-name">{nameOf(code)}</span>
                  <span className="price-featured-amount">
                    {s?.median != null ? formatDollars(s.median) : q.isPending ? '…' : 'See price'}
                  </span>
                  <span className="muted price-featured-range">
                    {s?.low != null && s.high != null
                      ? `${formatDollars(s.low)} to ${formatDollars(s.high)} by area`
                      : `Code ${code}`}
                  </span>
                </Link>
              </li>
            )
          })}
        </ul>
      </section>

      <section aria-labelledby="price-find">
        <h2 id="price-find">Find a service by name</h2>
        <div className="field">
          <label htmlFor="price-search">Search, for example &ldquo;knee&rdquo;, &ldquo;MRI&rdquo; or &ldquo;therapy&rdquo;</label>
          <input
            id="price-search"
            type="search"
            value={text}
            autoComplete="off"
            onChange={(e) => setText(e.target.value)}
          />
          {searching && (
            <button type="button" className="btn btn-quiet btn-small" onClick={() => setText('')}>
              Clear search
            </button>
          )}
        </div>
        {searching ? (
          found.length === 0 ? (
            <p className="muted" role="status">
              No common service matches. If you have a five character code, type it in the box above.
            </p>
          ) : (
            <Chips items={found} />
          )
        ) : (
          PRICE_EXAMPLE_GROUPS.map((g) => (
            <div key={g.id} className="price-group">
              <h3>{g.title}</h3>
              <Chips items={g.items} />
            </div>
          ))
        )}
      </section>
    </div>
  )
}

function Chips({ items }: { items: readonly PriceExample[] }) {
  return (
    <ul className="chips plain-list price-chips">
      {items.map((x) => (
        <li key={x.code}>
          <Link className="chip" to={pricePath(x.code)}>
            {x.name} <span className="muted">{x.code}</span>
          </Link>
        </li>
      ))}
    </ul>
  )
}
