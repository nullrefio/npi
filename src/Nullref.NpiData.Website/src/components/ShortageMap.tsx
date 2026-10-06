import { useEffect, useRef, useState } from 'react'
import type { ExpressionSpecification, Map as MapLibreMap, StyleSpecification } from 'maplibre-gl'
import { CONUS_BOUNDS } from '../lib/countyGeo'
import type { Bounds, CountyGeo, StateOutlines } from '../lib/countyGeo'
import { BUCKETS, bucketToken, fipsByBucket } from '../lib/shortageMap'
import type { Bucket, CountyEntry } from '../lib/shortageMap'

export interface MapView {
  lng: number
  lat: number
  zoom: number
}

/** Asks the map to fit some bounds. `id` changes for every request so asking for the same place twice still moves the map. */
export interface ViewRequest {
  id: number
  bounds: Bounds
}

interface Props {
  counties: CountyGeo
  states: StateOutlines | null
  /** The coloured counties of the current layer, keyed by FIPS. */
  index: ReadonlyMap<string, CountyEntry>
  selected: string | null
  /** The view from the URL, if it has one; otherwise the lower 48 are fitted. */
  initialView: MapView | null
  request: ViewRequest | null
  onSelect: (fips: string | null) => void
  onHover: (fips: string | null) => void
  onViewChange: (view: MapView) => void
  /** WebGL or the map library is not available: the page falls back to the table. */
  onUnavailable: () => void
  label: string
  describedBy?: string
}

const reducedMotion = () =>
  typeof window.matchMedia === 'function' &&
  window.matchMedia('(prefers-reduced-motion: reduce)').matches

/** MapLibre paints with literal colours, so the theme tokens are read from the page and re-read when the theme changes. */
function token(name: string): string {
  return getComputedStyle(document.documentElement).getPropertyValue(name).trim() || '#888888'
}

function fillExpression(index: ReadonlyMap<string, CountyEntry>): ExpressionSpecification {
  const groups = fipsByBucket(index)
  const expression: unknown[] = ['match', ['get', 'GEOID']]
  for (const bucket of BUCKETS) {
    if (groups[bucket as Bucket].length > 0)
      expression.push(groups[bucket as Bucket], token(bucketToken(bucket)))
  }
  expression.push(token(bucketToken(0)))
  // A match with no labels is invalid; with nothing coloured the whole map is the no-designation colour.
  return (expression.length === 3 ? token(bucketToken(0)) : expression) as ExpressionSpecification
}

function buildStyle(counties: CountyGeo, states: StateOutlines | null): StyleSpecification {
  const sources: StyleSpecification['sources'] = {
    counties: { type: 'geojson', data: counties as never, promoteId: 'GEOID' },
  }
  if (states) sources.states = { type: 'geojson', data: states as never }
  const layers: StyleSpecification['layers'] = [
    { id: 'background', type: 'background', paint: { 'background-color': token('--color-bg') } },
    {
      id: 'county-fill',
      type: 'fill',
      source: 'counties',
      paint: { 'fill-color': token(bucketToken(0)), 'fill-antialias': false },
    },
    {
      id: 'county-line',
      type: 'line',
      source: 'counties',
      paint: {
        'line-color': token('--color-bg'),
        'line-width': ['interpolate', ['linear'], ['zoom'], 3, 0.2, 8, 1],
      },
    },
  ]
  if (states) {
    layers.push({
      id: 'state-line',
      type: 'line',
      source: 'states',
      paint: { 'line-color': token('--color-border-strong'), 'line-width': 1 },
    })
  }
  layers.push(
    {
      id: 'county-selected-halo',
      type: 'line',
      source: 'counties',
      filter: ['==', ['get', 'GEOID'], ''],
      paint: { 'line-color': token('--color-bg'), 'line-width': 6 },
    },
    {
      id: 'county-selected',
      type: 'line',
      source: 'counties',
      filter: ['==', ['get', 'GEOID'], ''],
      paint: { 'line-color': token('--color-shortage-selected'), 'line-width': 3 },
    },
  )
  return { version: 8, sources, layers }
}

/**
 * The shortage map: county polygons coloured by the current layer, no basemap and no network tiles (the counties are the map). It is a
 * visual aid: everything it shows is also in the table view, which is the keyboard and screen reader route to a county.
 */
export function ShortageMap(props: Props) {
  const { counties, states, index, selected, request, label, describedBy } = props
  const container = useRef<HTMLDivElement>(null)
  const mapRef = useRef<MapLibreMap | null>(null)
  const latest = useRef(props)
  useEffect(() => {
    latest.current = props
  })
  const [ready, setReady] = useState(false)
  const [themeTick, setThemeTick] = useState(0)

  useEffect(() => {
    let disposed = false
    let map: MapLibreMap | null = null
    let resizer: ResizeObserver | null = null
    let loaded = false
    void (async () => {
      try {
        const [maplibre] = await Promise.all([
          import('maplibre-gl'),
          import('maplibre-gl/dist/maplibre-gl.css'),
        ])
        if (disposed || !container.current) return
        const first = latest.current.initialView
        map = new maplibre.Map({
          container: container.current,
          style: buildStyle(counties, states),
          center: first
            ? ([first.lng, first.lat] as [number, number])
            : ([-96, 38] as [number, number]),
          zoom: first ? first.zoom : 3,
          renderWorldCopies: false,
          dragRotate: false,
          pitchWithRotate: false,
          touchPitch: false,
          attributionControl: false,
          fadeDuration: 0,
        })
        map.touchZoomRotate.disableRotation()
        map.addControl(new maplibre.NavigationControl({ showCompass: false }), 'top-right')
        mapRef.current = map
        const countyAt = (point: { x: number; y: number }) =>
          (map?.queryRenderedFeatures([point.x, point.y], { layers: ['county-fill'] })[0]
            ?.properties?.GEOID as string | undefined) ?? null
        map.on('click', (e) => latest.current.onSelect(countyAt(e.point)))
        map.on('mousemove', (e) => {
          const fips = countyAt(e.point)
          if (map) map.getCanvas().style.cursor = fips ? 'pointer' : ''
          latest.current.onHover(fips)
        })
        map.on('mouseout', () => latest.current.onHover(null))
        map.on('moveend', () => {
          // The first fit is not a view the visitor chose, so it is not written to the address.
          if (!map || !loaded) return
          const c = map.getCenter()
          latest.current.onViewChange({ lng: c.lng, lat: c.lat, zoom: map.getZoom() })
        })
        map.on('error', () => {
          // A failed style or WebGL context is fatal; a stray tile or source warning is not.
          if (!map?.loaded() && !map?.isStyleLoaded()) latest.current.onUnavailable()
        })
        map.on('load', () => {
          if (disposed || !map) return
          // The first fit waits for the load, when the container has its final size. No maxBounds: MapLibre wraps longitudes past -180, which
          // breaks the shifted Alaska, so Reset view is the way back.
          if (!first) map.fitBounds(CONUS_BOUNDS, { padding: 12, animate: false })
          loaded = true
          setReady(true)
        })
        resizer = new ResizeObserver(() => map?.resize())
        resizer.observe(container.current)
      } catch {
        if (!disposed) latest.current.onUnavailable()
      }
    })()
    return () => {
      disposed = true
      mapRef.current = null
      resizer?.disconnect()
      map?.remove()
    }
    // The boundary data and the map are created once; later changes go through the effects below.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  // Re-read the colour tokens when the theme is switched.
  useEffect(() => {
    const observer = new MutationObserver(() => setThemeTick((n) => n + 1))
    observer.observe(document.documentElement, {
      attributes: true,
      attributeFilter: ['data-theme'],
    })
    return () => observer.disconnect()
  }, [])

  useEffect(() => {
    const map = mapRef.current
    if (!map || !ready) return
    map.setPaintProperty('county-fill', 'fill-color', fillExpression(index))
    map.setPaintProperty('background', 'background-color', token('--color-bg'))
    map.setPaintProperty('county-line', 'line-color', token('--color-bg'))
    map.setPaintProperty('county-selected-halo', 'line-color', token('--color-bg'))
    map.setPaintProperty('county-selected', 'line-color', token('--color-shortage-selected'))
    if (map.getLayer('state-line'))
      map.setPaintProperty('state-line', 'line-color', token('--color-border-strong'))
  }, [index, ready, themeTick])

  useEffect(() => {
    const map = mapRef.current
    if (!map || !ready) return
    const filter: ['==', ['get', string], string] = ['==', ['get', 'GEOID'], selected ?? '']
    map.setFilter('county-selected-halo', filter)
    map.setFilter('county-selected', filter)
  }, [selected, ready])

  useEffect(() => {
    const map = mapRef.current
    if (!map || !ready || !request) return
    map.fitBounds(request.bounds, { padding: 24, animate: !reducedMotion(), maxZoom: 9 })
  }, [request, ready])

  return (
    <div
      ref={container}
      className="shortage-map"
      role="group"
      aria-label={label}
      aria-describedby={describedBy}
    />
  )
}
