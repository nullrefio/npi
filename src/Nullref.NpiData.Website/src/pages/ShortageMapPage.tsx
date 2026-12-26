import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { CountyPanel } from '../components/CountyPanel'
import type { CountyMarket } from '../components/CountyPanel'
import { ShortageLegend } from '../components/ShortageLegend'
import { ShortageMap } from '../components/ShortageMap'
import type { MapView, ViewRequest } from '../components/ShortageMap'
import { ShortageTable } from '../components/ShortageTable'
import { SkeletonRows } from '../components/Skeleton'
import { SourceNote } from '../components/SourceNote'
import { CONUS_BOUNDS, countyBounds, stateBounds, statesInGeo } from '../lib/countyGeo'
import {
  useFeatures,
  useMapPoints,
  useCountyGeo,
  useCountySummary,
  useCountySupply,
  useMarketMetric,
  useMarketSpecialties,
  useStateOutlines,
  useSupplyGroups,
} from '../lib/queries'
import {
  DEFAULT_SUPPLY_GROUP,
  MAP_LAYERS,
  countyIndex,
  isHpsa,
  parseMapParams,
  serializeMapParams,
  shortagePath,
  supplyIndex,
  tableRows,
} from '../lib/shortageMap'
import type { Layer } from '../lib/shortageMap'
import {
  DEFAULT_METRIC,
  MARKET_METRICS,
  formatMetric,
  metricIndex,
  metricInfo,
} from '../lib/marketMetric'
import type { MetricName } from '../lib/marketMetric'
import { bucketToken } from '../lib/shortageMap'
import { POINT_LAYERS, parsePointKeys, pointPath, serializePointKeys } from '../lib/mapPoints'
import type { PointSet, SelectedPoint } from '../lib/mapPoints'
import { STATES } from '../lib/states'
import { supportsWebGL } from '../lib/webgl'
import { useDocumentMeta } from '../lib/useDocumentMeta'

type Mode = 'map' | 'table'

const VIEW_SAVE_DELAY_MS = 400

/** `/shortage-areas` and `/shortage-areas/:fips`: HRSA shortage and underserved designations by county. */
export default function ShortageMapPage() {
  const { fips: routeFips } = useParams<{ fips?: string }>()
  const [params, setParams] = useSearchParams()
  const navigate = useNavigate()
  const state = useMemo(() => parseMapParams(params, routeFips), [params, routeFips])
  const layerInfo = MAP_LAYERS.find((l) => l.value === state.layer) ?? MAP_LAYERS[0]
  const supplyLayer = state.layer === 'Supply'
  const marketLayer = state.layer === 'Market'

  const summary = useCountySummary()
  const groups = useSupplyGroups()
  // A field from a stale link that is not one of the groups falls back to the default rather than asking the API for it.
  const groupNames = useMemo(() => (groups.data?.items ?? []).map((g) => g.name), [groups.data])
  const supplyGroup =
    groupNames.find((g) => g.toLowerCase() === state.supplyGroup.toLowerCase()) ??
    DEFAULT_SUPPLY_GROUP
  const supply = useCountySupply(supplyGroup, supplyLayer && groups.isSuccess)

  // The opportunity layer: one metric for a specialty or, without one, for a field. The licensed-in-3+-states metric exists only while the recruiter signals are on.
  const features = useFeatures()
  const signalsOn = features.data?.recruiterSignals === true
  const metrics = useMemo(
    () => MARKET_METRICS.filter((m) => m.value !== 'LocumReadyShare' || signalsOn),
    [signalsOn],
  )
  const metric: MetricName = metrics.some((m) => m.value === state.metric)
    ? state.metric
    : DEFAULT_METRIC
  const specialties = useMarketSpecialties()
  const specialtyList = useMemo(() => specialties.data?.items ?? [], [specialties.data])
  // A specialty from a stale link that the picker does not offer falls back to the field.
  const slug =
    state.slug && (!specialties.isSuccess || specialtyList.some((x) => x.slug === state.slug))
      ? state.slug
      : ''
  const subject = slug
    ? (specialtyList.find((x) => x.slug === slug)?.name ?? slug)
    : supplyGroup
  const marketQuery = useMarketMetric(
    metric,
    slug ? { slug } : { group: supplyGroup },
    marketLayer && (slug !== '' ? specialties.isSuccess : groups.isSuccess),
  )
  const geo = useCountyGeo()
  const outlines = useStateOutlines()

  // Marker layers are off until a visitor switches one on; a link can ask for them. They are fetched only then.
  const [pointKeys, setPointKeys] = useState(() => parsePointKeys(params.get('points')))
  const [selectedPoint, setSelectedPoint] = useState<SelectedPoint | null>(null)
  const points340 = useMapPoints('hrsa340b', pointKeys.includes('hrsa340b'))
  const pointsVa = useMapPoints('vafacilities', pointKeys.includes('vafacilities'))
  const pointSets = useMemo<PointSet[]>(() => {
    const sets: PointSet[] = []
    for (const layer of POINT_LAYERS) {
      const data = layer.key === 'hrsa340b' ? points340.data : pointsVa.data
      if (pointKeys.includes(layer.key) && data) sets.push({ layer, points: data.items })
    }
    return sets
  }, [pointKeys, points340.data, pointsVa.data])

  const [mode, setMode] = useState<Mode>(() =>
    typeof document !== 'undefined' && !supportsWebGL() ? 'table' : 'map',
  )
  const [mapBroken, setMapBroken] = useState(false)
  const [hover, setHover] = useState<string | null>(null)
  const [stateFocus, setStateFocus] = useState('')
  const [request, setRequest] = useState<ViewRequest | null>(null)
  const [fromMap, setFromMap] = useState(false)
  const requestId = useRef(0)
  const initialRequest = useRef(false)
  const saveTimer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined)

  const supplyData = useMemo(() => supplyIndex(supply.data?.items ?? []), [supply.data])
  const marketData = useMemo(
    () => metricIndex(marketQuery.data, metric),
    [marketQuery.data, metric],
  )
  const hrsaIndex = useMemo(
    () => countyIndex(summary.data?.items ?? [], state.layer),
    [summary.data, state.layer],
  )
  const index = marketLayer ? marketData.index : supplyLayer ? supplyData.index : hrsaIndex
  const cuts = marketLayer ? marketData.cuts : supplyLayer ? supplyData.cuts : []
  const info = metricInfo(metric)
  const tokenFor = useCallback(
    (b: Parameters<typeof bucketToken>[0]) => bucketToken(b, 'Market', metric),
    [metric],
  )
  const counties = useMemo(() => geo.data?.features.map((f) => f.properties) ?? [], [geo.data])
  const allRows = useMemo(
    () => tableRows(counties, index, state.layer, marketLayer && !info.ascending),
    [counties, index, state.layer, marketLayer, info.ascending],
  )
  const rows = useMemo(
    () => (stateFocus ? allRows.filter((r) => r.state === stateFocus) : allRows),
    [allRows, stateFocus],
  )
  const labelOf = useCallback(
    (fips: string) => {
      const c = counties.find((x) => x.GEOID === fips)
      return c ? `${c.NAME}, ${c.STUSPS}` : `County ${fips}`
    },
    [counties],
  )
  const states = useMemo(() => (geo.data ? statesInGeo(geo.data, STATES) : []), [geo.data])

  const title =
    routeFips && state.fips
      ? `${labelOf(state.fips)}: shortage designations`
      : marketLayer
        ? `${info.label} by county: ${subject}`
        : supplyLayer
        ? 'Providers per 100,000 people by county'
        : 'Health professional shortage areas by county'
  useDocumentMeta(
    `${title} | NPI Data`,
    state.fips
      ? `HRSA shortage and medically underserved designations in ${labelOf(state.fips)}, with the providers the NPI registry lists there.`
      : 'A map of HRSA primary care, mental health and dental health shortage areas and medically underserved areas, county by county, joined to the NPI registry.',
  )

  const ask = useCallback((bounds: ViewRequest['bounds']) => {
    requestId.current += 1
    setRequest({ id: requestId.current, bounds })
  }, [])

  // A link straight to a county, with no view in the URL, opens on that county.
  useEffect(() => {
    if (initialRequest.current || !geo.data) return
    initialRequest.current = true
    if (state.fips && state.lng === null) {
      const bounds = countyBounds(geo.data, state.fips)
      if (bounds) ask(bounds)
    }
  }, [geo.data, state.fips, state.lng, ask])

  const select = (fips: string | null, source: 'map' | 'other') => {
    setFromMap(source === 'map')
    navigate(shortagePath(fips, new URLSearchParams(params)))
  }

  const withPoints = (next: URLSearchParams, keys: readonly string[]) => {
    if (keys.length > 0) next.set('points', serializePointKeys(keys))
    return next
  }

  const setLayer = (layer: Layer) => {
    const next = withPoints(serializeMapParams({ ...state, layer, supplyGroup }), pointKeys)
    setParams(next, { replace: true })
  }

  const togglePoints = (key: (typeof POINT_LAYERS)[number]['key'], on: boolean) => {
    const keys = POINT_LAYERS.map((l) => l.key).filter((k) => (k === key ? on : pointKeys.includes(k)))
    setPointKeys(keys)
    if (!on && selectedPoint?.layerKey === key) setSelectedPoint(null)
    setParams(withPoints(serializeMapParams({ ...state, supplyGroup }), keys), { replace: true })
  }

  const setSupplyGroup = (group: string) => {
    setParams(withPoints(serializeMapParams({ ...state, layer: 'Supply', supplyGroup: group }), pointKeys), {
      replace: true,
    })
  }

  const setMarket = (next: { metric?: MetricName; slug?: string; group?: string }) => {
    const merged = {
      ...state,
      layer: 'Market' as const,
      metric: next.metric ?? metric,
      slug: next.slug ?? slug,
      supplyGroup: next.group ?? supplyGroup,
    }
    setParams(withPoints(serializeMapParams(merged), pointKeys), { replace: true })
  }

  const onViewChange = useCallback(
    (view: MapView) => {
      clearTimeout(saveTimer.current)
      saveTimer.current = setTimeout(() => {
        setParams(
          withPoints(
            serializeMapParams({ ...state, supplyGroup, lng: view.lng, lat: view.lat, zoom: view.zoom }),
            pointKeys,
          ),
          { replace: true },
        )
      }, VIEW_SAVE_DELAY_MS)
    },
    [setParams, state, supplyGroup, pointKeys],
  )
  useEffect(() => () => clearTimeout(saveTimer.current), [])

  const chooseState = (code: string) => {
    setStateFocus(code)
    if (!geo.data) return
    const bounds = code ? stateBounds(geo.data, code) : CONUS_BOUNDS
    if (bounds) ask(bounds)
  }

  const reset = () => {
    setStateFocus('')
    ask(CONUS_BOUNDS)
  }

  const failed =
    summary.error ??
    geo.error ??
    (supplyLayer ? (supply.error ?? groups.error) : null) ??
    (marketLayer ? (marketQuery.error ?? (slug ? specialties.error : groups.error)) : null)
  const loading =
    summary.isPending ||
    geo.isPending ||
    (supplyLayer && supply.isPending) ||
    (marketLayer && marketQuery.isPending)
  const showMap = mode === 'map' && !mapBroken
  const hoverEntry = hover ? index.get(hover) : undefined
  const countyMarket: CountyMarket | undefined =
    marketLayer && state.fips
      ? {
          metricLabel: info.label,
          valueText: index.has(state.fips) ? formatMetric(metric, index.get(state.fips)?.score) : null,
          subject,
          clinicians:
            marketQuery.data?.counties?.find((c) => c.countyFips === state.fips)?.providerCount ?? 0,
          slug: slug || undefined,
        }
      : undefined

  return (
    <div className="shortage-page">
      <h1>Health professional shortage areas</h1>
      <p className="section-lead">
        HRSA designates areas, populations and facilities with too few primary care, mental health
        or dental health providers (HPSAs), and areas and populations that are medically underserved
        (MUA/Ps). The map colors each county by its most severe designation. Select a county to see
        the designations and the providers the NPI registry lists there.
      </p>

      <div className="shortage-controls">
        <fieldset>
          <legend>Layer</legend>
          {MAP_LAYERS.map((l) => (
            <label key={l.value} className="check">
              <input
                type="radio"
                name="layer"
                checked={state.layer === l.value}
                onChange={() => setLayer(l.value)}
              />
              {l.label}
            </label>
          ))}
        </fieldset>
        <fieldset>
          <legend>Also show</legend>
          {POINT_LAYERS.map((l) => (
            <label key={l.key} className="check">
              <input
                type="checkbox"
                checked={pointKeys.includes(l.key)}
                onChange={(e) => togglePoints(l.key, e.target.checked)}
              />
              {l.label}
            </label>
          ))}
        </fieldset>
        {marketLayer && (
          <>
            <div className="field">
              <label htmlFor="market-metric">Metric</label>
              <select
                id="market-metric"
                value={metric}
                onChange={(e) => setMarket({ metric: e.target.value as MetricName })}
              >
                {metrics.map((m) => (
                  <option key={m.value} value={m.value}>
                    {m.label}
                  </option>
                ))}
              </select>
            </div>
            <div className="field">
              <label htmlFor="market-specialty">Specialty</label>
              <select
                id="market-specialty"
                value={slug}
                onChange={(e) => setMarket({ slug: e.target.value })}
                disabled={!specialties.isSuccess}
              >
                <option value="">Whole field (choose below)</option>
                {specialtyList.map((x) => (
                  <option key={x.slug} value={x.slug}>
                    {x.name}
                  </option>
                ))}
              </select>
            </div>
          </>
        )}
        {(supplyLayer || (marketLayer && !slug)) && (
          <div className="field">
            <label htmlFor="shortage-field">Field</label>
            <select
              id="shortage-field"
              value={supplyGroup}
              onChange={(e) =>
                marketLayer ? setMarket({ group: e.target.value }) : setSupplyGroup(e.target.value)
              }
              disabled={groupNames.length === 0}
            >
              {(groupNames.length > 0 ? groupNames : [supplyGroup]).map((g) => (
                <option key={g} value={g}>
                  {g}
                </option>
              ))}
            </select>
          </div>
        )}
        <div className="field">
          <label htmlFor="shortage-state">State</label>
          <select
            id="shortage-state"
            value={stateFocus}
            onChange={(e) => chooseState(e.target.value)}
            disabled={!geo.data}
          >
            <option value="">All states</option>
            {states.map((s) => (
              <option key={s.code} value={s.code}>
                {s.name}
              </option>
            ))}
          </select>
        </div>
        <div className="shortage-toggles">
          <button
            type="button"
            className="btn btn-quiet btn-small"
            onClick={reset}
            disabled={!geo.data || !showMap}
          >
            Reset view
          </button>
          <div role="group" aria-label="View" className="shortage-modes">
            <button
              type="button"
              className="btn btn-quiet btn-small"
              aria-pressed={showMap}
              onClick={() => setMode('map')}
              disabled={mapBroken}
            >
              Map
            </button>
            <button
              type="button"
              className="btn btn-quiet btn-small"
              aria-pressed={!showMap}
              onClick={() => setMode('table')}
            >
              Table
            </button>
          </div>
        </div>
      </div>

      <p role="status" aria-live="polite" className="shortage-status">
        {loading
          ? 'Loading county data…'
          : failed
            ? ''
            : `${allRows.length.toLocaleString()} counties ${marketLayer ? `have a ${info.short} figure for ${subject.toLowerCase()}` : supplyLayer ? `have a ${supplyGroup.toLowerCase()} provider rate` : `have a ${layerInfo.short} designation`}.${state.fips ? ` Selected: ${labelOf(state.fips)}.` : ''}`}
      </p>
      {mapBroken && (
        <p className="muted">
          The map could not start in this browser (it needs WebGL), so the table is shown. It has
          the same information.
        </p>
      )}

      {failed && (
        <div className="card" role="alert">
          <p>{failed.message || 'Could not load the shortage map data.'}</p>
          <button
            type="button"
            className="btn btn-small"
            onClick={() => {
              void summary.refetch()
              void geo.refetch()
            }}
          >
            Try again
          </button>
        </div>
      )}
      {loading && !failed && <SkeletonRows rows={4} />}

      {geo.data && summary.data && (
        <div className={`shortage-layout${state.fips || showMap ? ' has-panel' : ''}`}>
          <div className="shortage-main">
            {showMap ? (
              <>
                <ShortageMap
                  counties={geo.data}
                  states={outlines.data ?? null}
                  index={index}
                  layer={state.layer}
                  tokenFor={marketLayer ? tokenFor : undefined}
                  selected={state.fips}
                  initialView={
                    state.lng !== null && state.lat !== null && state.zoom !== null
                      ? { lng: state.lng, lat: state.lat, zoom: state.zoom }
                      : null
                  }
                  request={request}
                  onSelect={(fips) => {
                    setSelectedPoint(null)
                    select(fips, 'map')
                  }}
                  points={pointSets}
                  selectedPoint={selectedPoint}
                  onPointSelect={setSelectedPoint}
                  onHover={setHover}
                  onViewChange={onViewChange}
                  onUnavailable={() => setMapBroken(true)}
                  label={
                    marketLayer
                      ? `Map of United States counties by ${info.short}, ${subject.toLowerCase()}`
                      : supplyLayer
                      ? `Map of United States counties by ${supplyGroup.toLowerCase()} providers per 100,000 people`
                      : `Map of United States counties by ${layerInfo.short} shortage designation`
                  }
                  describedBy="shortage-map-help"
                />
                <p className="shortage-hover muted" aria-hidden="true">
                  {hover
                    ? marketLayer
                      ? `${labelOf(hover)}: ${hoverEntry ? `${formatMetric(metric, hoverEntry.score)}, ${hoverEntry.count.toLocaleString()} clinician${hoverEntry.count === 1 ? '' : 's'}` : 'not shown'}`
                      : supplyLayer
                      ? `${labelOf(hover)}: ${hoverEntry ? `${hoverEntry.count.toLocaleString()} provider${hoverEntry.count === 1 ? '' : 's'}, ${hoverEntry.score?.toFixed(1)} per 100,000 people` : 'no population figure'}`
                      : `${labelOf(hover)}: ${hoverEntry ? `${hoverEntry.count} designation${hoverEntry.count === 1 ? '' : 's'}${hoverEntry.score === null ? '' : `, ${isHpsa(state.layer) ? 'score' : 'index'} ${hoverEntry.score}`}` : 'no designation'}`
                    : 'Point at a county to read it.'}
                </p>
                <p id="shortage-map-help" className="muted">
                  Use the arrow keys to pan and plus and minus to zoom once the map has focus. The
                  table lists every county without the map.
                </p>
              </>
            ) : (
              <ShortageTable
                rows={rows}
                layer={state.layer}
                cuts={cuts}
                metric={metric}
                selected={state.fips}
                onSelect={(f) => select(f, 'other')}
              />
            )}
            <ShortageLegend
              layer={state.layer}
              cuts={cuts}
              supplyGroup={supplyGroup}
              metric={metric}
              subject={subject}
            />
            {pointKeys.length > 0 && (
              <section className="panel point-panel" aria-label="Markers">
                <h2>Markers</h2>
                <ul className="shortage-legend-points">
                  {POINT_LAYERS.filter((l) => pointKeys.includes(l.key)).map((l) => {
                    const q = l.key === 'hrsa340b' ? points340 : pointsVa
                    return (
                      <li key={l.key}>
                        <span
                          className={`point-swatch${l.hollow ? ' hollow' : ''}`}
                          style={{ borderColor: `var(${l.token})`, background: l.hollow ? 'var(--color-bg)' : `var(${l.token})` }}
                          aria-hidden="true"
                        />
                        {l.label}
                        {q.isPending ? ': loading…' : q.error ? ': could not load' : `: ${q.data.items.length.toLocaleString()} shown`}
                        <span className="muted"> {l.note}</span>
                      </li>
                    )
                  })}
                </ul>
                {selectedPoint && (
                  <p role="status">
                    <strong>{selectedPoint.point.name}</strong>
                    {selectedPoint.point.detail ? ` (${selectedPoint.point.detail})` : ''}
                    {[selectedPoint.point.city, selectedPoint.point.state].filter(Boolean).length > 0
                      ? `, ${[selectedPoint.point.city, selectedPoint.point.state].filter(Boolean).join(', ')}`
                      : ''}
                    {pointPath(selectedPoint) ? (
                      <>
                        {' '}
                        <Link to={pointPath(selectedPoint)!}>Open</Link>
                      </>
                    ) : null}
                  </p>
                )}
                {pointSets.map((set) => (
                  <details key={set.layer.key}>
                    <summary>
                      {set.layer.label} as a list ({set.points.length.toLocaleString()})
                    </summary>
                    <ul className="plain-list">
                      {set.points.map((p) => {
                        const sel = { layerKey: set.layer.key, point: p }
                        const path = pointPath(sel)
                        return (
                          <li key={p.id}>
                            {path ? <Link to={path}>{p.name}</Link> : p.name}{' '}
                            <span className="muted">
                              {[p.city, p.state].filter(Boolean).join(', ')}
                            </span>
                          </li>
                        )
                      })}
                    </ul>
                  </details>
                ))}
              </section>
            )}
          </div>
          {!state.fips && showMap && (
            <aside className="panel shortage-panel shortage-hint" aria-label="County details">
              <p className="muted">
                Select a county on the map to see its designations and the providers the registry
                lists there.
              </p>
            </aside>
          )}
          {state.fips && (
            <CountyPanel
              fips={state.fips}
              fallbackLabel={labelOf(state.fips)}
              focusOnOpen={!fromMap}
              market={countyMarket}
              onClose={() => select(null, 'other')}
            />
          )}
        </div>
      )}

      <section aria-labelledby="shortage-notes">
        <h2 id="shortage-notes">About this data</h2>
        <ul className="plain-list">
          {marketLayer && (
            <>
              <li>
                {info.meaning} The figures describe areas, never a clinician. Counties with fewer
                than {marketQuery.data?.populationFloor?.toLocaleString('en-US') ?? '5,000'} residents
                have no rate, and shares need at least {marketQuery.data?.minimumClinicians ?? 5}{' '}
                clinicians in the county; those counties are left uncolored.
              </li>
              <li>
                Clinicians are active individual providers whose primary NPI taxonomy is in the
                specialty or field, placed by the county of their practice ZIP code. A ZIP code can
                cross a county line. The registry is not a count of working clinicians, and the
                graduation year behind retirement exposure comes from Medicare enrollment, so it
                covers Medicare billers only. This is not a forecast of anyone retiring or leaving.
              </li>
              {metric === 'LocumReadyShare' && (
                <li>
                  Licensed in three or more states counts the state license files we load; a state
                  whose file is not loaded is not counted.
                </li>
              )}
            </>
          )}
          {supplyLayer && (
            <li>
              Providers per 100,000 people counts active individual providers whose primary
              specialty falls in the field, by the county their practice ZIP code lies in (from the
              NPPES registry), over the county population from the Census Bureau&rsquo;s American
              Community Survey. It is a count of registry entries, not of clinicians who are
              working or taking patients, and it is not a shortage designation: it is not combined
              with the HRSA scores. A ZIP code can cross a county line, and people cross county
              lines for care.
            </li>
          )}
          <li>
            A county is colored by its most severe designation. Many designations cover only part
            of a county, so a colored county does not mean every part of it is short of providers.
          </li>
          <li>
            Designations that cover a single facility are not counted or colored. They describe one
            clinic, not an area.
          </li>
          <li>
            Provider counts use each provider&rsquo;s practice ZIP code and the county most of that
            ZIP code lies in. A ZIP code can cross a county line, so the counts are approximate.
          </li>
          <li>
            The registry is not a count of working clinicians: it includes providers who are retired
            or only list a mailing address. <Link to="/about#sources">See every source.</Link>
          </li>
        </ul>
        <SourceNote kind="HrsaHpsa" label="HRSA Health Professional Shortage Areas" />
        <SourceNote kind="HrsaMuaP" label="HRSA Medically Underserved Areas and Populations" />
        {(supplyLayer || marketLayer) && (
          <SourceNote kind="CensusAcs" label="Census Bureau American Community Survey" />
        )}
        {pointKeys.includes('hrsa340b') && (
          <SourceNote kind="Hrsa340B" label="HRSA 340B OPAIS covered entities" />
        )}
        {pointKeys.includes('vafacilities') && (
          <SourceNote kind="VaFacilities" label="VA Lighthouse Facilities API" />
        )}
        <p className="source-note muted">
          Boundaries: US Census Bureau cartographic boundary files (1:20,000,000, 2024; Connecticut
          from 2020, because HRSA still uses its former counties). Territories other than Puerto
          Rico are listed in the table but not drawn.
        </p>
      </section>
    </div>
  )
}
