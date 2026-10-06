import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { CountyPanel } from '../components/CountyPanel'
import { ShortageLegend } from '../components/ShortageLegend'
import { ShortageMap } from '../components/ShortageMap'
import type { MapView, ViewRequest } from '../components/ShortageMap'
import { ShortageTable } from '../components/ShortageTable'
import { SkeletonRows } from '../components/Skeleton'
import { SourceNote } from '../components/SourceNote'
import { CONUS_BOUNDS, countyBounds, stateBounds, statesInGeo } from '../lib/countyGeo'
import { useCountyGeo, useCountySummary, useStateOutlines } from '../lib/queries'
import {
  LAYERS,
  countyIndex,
  isHpsa,
  parseMapParams,
  serializeMapParams,
  shortagePath,
  tableRows,
} from '../lib/shortageMap'
import type { Layer } from '../lib/shortageMap'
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
  const layerInfo = LAYERS.find((l) => l.value === state.layer) ?? LAYERS[0]

  const summary = useCountySummary()
  const geo = useCountyGeo()
  const outlines = useStateOutlines()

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

  const index = useMemo(
    () => countyIndex(summary.data?.items ?? [], state.layer),
    [summary.data, state.layer],
  )
  const counties = useMemo(() => geo.data?.features.map((f) => f.properties) ?? [], [geo.data])
  const allRows = useMemo(
    () => tableRows(counties, index, state.layer),
    [counties, index, state.layer],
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
      : 'Health professional shortage areas by county'
  useDocumentMeta(
    `${title} | NPI Registry Lookup`,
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

  const setLayer = (layer: Layer) => {
    const next = serializeMapParams({ ...state, layer })
    setParams(next, { replace: true })
  }

  const onViewChange = useCallback(
    (view: MapView) => {
      clearTimeout(saveTimer.current)
      saveTimer.current = setTimeout(() => {
        setParams(serializeMapParams({ ...state, lng: view.lng, lat: view.lat, zoom: view.zoom }), {
          replace: true,
        })
      }, VIEW_SAVE_DELAY_MS)
    },
    [setParams, state],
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

  const failed = summary.error ?? geo.error
  const loading = summary.isPending || geo.isPending
  const showMap = mode === 'map' && !mapBroken
  const hoverEntry = hover ? index.get(hover) : undefined

  return (
    <div className="shortage-page">
      <h1>Health professional shortage areas</h1>
      <p className="section-lead">
        HRSA designates areas, populations and facilities with too few primary care, mental health
        or dental health providers (HPSAs), and areas and populations that are medically underserved
        (MUA/Ps). The map colours each county by its most severe designation. Select a county to see
        the designations and the providers the NPI registry lists there.
      </p>

      <div className="shortage-controls">
        <fieldset>
          <legend>Layer</legend>
          {LAYERS.map((l) => (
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
            : `${allRows.length.toLocaleString()} counties have a ${layerInfo.short} designation.${state.fips ? ` Selected: ${labelOf(state.fips)}.` : ''}`}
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
                  selected={state.fips}
                  initialView={
                    state.lng !== null && state.lat !== null && state.zoom !== null
                      ? { lng: state.lng, lat: state.lat, zoom: state.zoom }
                      : null
                  }
                  request={request}
                  onSelect={(fips) => select(fips, 'map')}
                  onHover={setHover}
                  onViewChange={onViewChange}
                  onUnavailable={() => setMapBroken(true)}
                  label={`Map of United States counties by ${layerInfo.short} shortage designation`}
                  describedBy="shortage-map-help"
                />
                <p className="shortage-hover muted" aria-hidden="true">
                  {hover
                    ? `${labelOf(hover)}: ${hoverEntry ? `${hoverEntry.count} designation${hoverEntry.count === 1 ? '' : 's'}${hoverEntry.score === null ? '' : `, ${isHpsa(state.layer) ? 'score' : 'index'} ${hoverEntry.score}`}` : 'no designation'}`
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
                selected={state.fips}
                onSelect={(f) => select(f, 'other')}
              />
            )}
            <ShortageLegend layer={state.layer} />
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
              onClose={() => select(null, 'other')}
            />
          )}
        </div>
      )}

      <section aria-labelledby="shortage-notes">
        <h2 id="shortage-notes">About this data</h2>
        <ul className="plain-list">
          <li>
            A county is coloured by its most severe designation. Many designations cover only part
            of a county, so a coloured county does not mean every part of it is short of providers.
          </li>
          <li>
            Designations that cover a single facility are not counted or coloured. They describe one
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
        <p className="source-note muted">
          Boundaries: US Census Bureau cartographic boundary files (1:20,000,000, 2024; Connecticut
          from 2020, because HRSA still uses its former counties). Territories other than Puerto
          Rico are listed in the table but not drawn.
        </p>
      </section>
    </div>
  )
}
