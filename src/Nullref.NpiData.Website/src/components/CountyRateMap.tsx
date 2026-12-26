import { lazy, Suspense, useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import { ChartFrame } from './charts/ChartFrame'
import type { ViewRequest } from './ShortageMap'
import { formatFull } from '../lib/chartScale'
import { stateBounds } from '../lib/countyGeo'
import { bucketLabels, bucketToken, BUCKETS, shortagePath, supplyIndex } from '../lib/shortageMap'
import type { AreaCountySupply } from '../lib/api'
import { useCountyGeo, useStateOutlines } from '../lib/queries'
import { supportsWebGL } from '../lib/webgl'

const ShortageMap = lazy(() => import('./ShortageMap').then((m) => ({ default: m.ShortageMap })))

const TABLE_HALF = 12

interface Props {
  title: string
  subtitle: string
  /** Clinicians per county with the rate per 100,000 people; a county without a population has no rate and is drawn as no data. */
  counties: readonly AreaCountySupply[]
  /** A two-letter state: the map opens zoomed to it. */
  state?: string | null
  /** What the counts are, for the map label and the table, e.g. "family medicine clinicians". */
  what: string
  sourceKind: string
  sourceLabel: string
}

/**
 * A county choropleth of clinicians per 100,000 people on the existing supply ramp, with the same quintile cut points the shortage map
 * uses (the legend prints them), a hover readout, a link to the full map and a table of the counties with the highest and lowest rates.
 * The county boundary files are fetched after the page content, and a browser without WebGL gets the table.
 */
export function CountyRateMap({ title, subtitle, counties, state, what, sourceKind, sourceLabel }: Props) {
  const geo = useCountyGeo()
  const outlines = useStateOutlines()
  const [hover, setHover] = useState<string | null>(null)
  const [selected, setSelected] = useState<string | null>(null)
  const [unavailable, setUnavailable] = useState(() => !supportsWebGL())
  const { index, cuts } = useMemo(() => supplyIndex(counties), [counties])
  const names = useMemo(() => {
    const m = new Map<string, string>()
    for (const f of geo.data?.features ?? []) m.set(f.properties.GEOID, `${f.properties.NAME}, ${f.properties.STUSPS}`)
    return m
  }, [geo.data])
  const request = useMemo<ViewRequest | null>(() => {
    const bounds = state && geo.data ? stateBounds(geo.data, state) : null
    return bounds ? { id: 1, bounds } : null
  }, [state, geo.data])
  const nameOf = (fips: string) => names.get(fips) ?? `County ${fips}`
  const rated = counties.filter((c) => c.per100k != null)
  const ranked = [...rated].sort((a, b) => (b.per100k ?? 0) - (a.per100k ?? 0) || a.countyFips.localeCompare(b.countyFips, 'en'))
  const shown = ranked.length > TABLE_HALF * 2 ? [...ranked.slice(0, TABLE_HALF), ...ranked.slice(-TABLE_HALF)] : ranked
  const table = {
    columns: ['County', 'Clinicians', 'Per 100,000 people'],
    rows: shown.map((c) => [nameOf(c.countyFips), c.providerCount, (c.per100k ?? 0).toFixed(1)]),
  }
  const labels = bucketLabels('Supply', cuts)
  const hoverEntry = hover ? index.get(hover) : undefined
  const selectedEntry = selected ? index.get(selected) : undefined
  return (
    <ChartFrame
      title={title}
      subtitle={subtitle}
      sourceKind={sourceKind}
      sourceLabel={sourceLabel}
      table={table}
      summary={
        ranked.length === 0
          ? `No county rates to show for ${what}.`
          : `${what} per 100,000 people by county. The table lists the ${shown.length} counties with the highest and lowest rates; ${nameOf(ranked[0].countyFips)} has the highest at ${(ranked[0].per100k ?? 0).toFixed(1)}.`
      }
      empty={rated.length === 0}
      emptyText="The county rates have not been computed yet."
    >
      {unavailable || geo.error ? (
        <p className="muted">The map is not available in this browser. Use the Table view for the same numbers.</p>
      ) : (
        <>
          {geo.isPending ? (
            <p className="muted" role="status">Loading map…</p>
          ) : geo.data ? (
            <Suspense fallback={<p className="muted" role="status">Loading map…</p>}>
              <ShortageMap
                counties={geo.data}
                states={outlines.data ?? null}
                index={index}
                layer="Supply"
                selected={selected}
                initialView={null}
                request={request}
                onSelect={setSelected}
                onHover={setHover}
                onViewChange={() => undefined}
                onUnavailable={() => setUnavailable(true)}
                label={`Map of ${what} per 100,000 people by county`}
              />
            </Suspense>
          ) : null}
          <p className="shortage-hover muted" aria-live="off">
            {hover
              ? `${nameOf(hover)}: ${hoverEntry ? `${formatFull(hoverEntry.count)} clinicians, ${hoverEntry.score?.toFixed(1)} per 100,000` : 'no rate'}`
              : 'Point at a county to read it.'}
          </p>
          <div className="shortage-legend">
            <ul aria-label="Map legend: clinicians per 100,000 people">
              {BUCKETS.map((bucket, i) => (
                <li key={bucket}>
                  <span className="shortage-swatch" style={{ background: `var(${bucketToken(bucket, 'Supply')})` }} aria-hidden="true" />
                  {labels[i]}
                </li>
              ))}
            </ul>
          </div>
          <p className="muted">
            {selected && selectedEntry ? (
              <>
                {nameOf(selected)}: {formatFull(selectedEntry.count)} clinicians.{' '}
                <Link to={shortagePath(selected, new URLSearchParams())}>See this county on the shortage map</Link>.
              </>
            ) : (
              <>
                A darker county has fewer clinicians for its population. This is a count, not a shortage designation.{' '}
                <Link to="/shortage-areas">Open the shortage map</Link>.
              </>
            )}
          </p>
        </>
      )}
    </ChartFrame>
  )
}
