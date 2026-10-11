import { useEffect, useRef, useState } from 'react'
import type { ExpressionSpecification, Map as MapLibreMap, StyleSpecification } from 'maplibre-gl'
import { CONUS_BOUNDS } from '../lib/countyGeo'
import type { Bounds, CountyGeo, StateOutlines } from '../lib/countyGeo'
import { BUCKETS, bucketToken, fipsByBucket } from '../lib/shortageMap'
import type { Bucket, CountyEntry, Layer } from '../lib/shortageMap'
import { pointFeatures } from '../lib/mapPoints'
import type { PointSet, SelectedPoint } from '../lib/mapPoints'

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
  /** The colored counties of the current layer, keyed by FIPS. */
  index: ReadonlyMap<string, CountyEntry>
  /** Decides which color ramp the steps are read from. */
  layer?: Layer
  /** Names the color token of a step; set by maps whose ramp is not an HRSA or supply layer (the price map). Overrides `layer`. */
  tokenFor?: (bucket: Bucket | 0) => string
  selected: string | null
  /** The view from the URL, if it has one; otherwise the lower 48 are fitted. */
  initialView: MapView | null
  request: ViewRequest | null
  onSelect: (fips: string | null) => void
  /** Optional marker layers drawn over the counties; a layer appears only when its set is passed. */
  points?: readonly PointSet[]
  selectedPoint?: SelectedPoint | null
  /** A click on a marker; a click on a county still goes to `onSelect`. */
  onPointSelect?: (point: SelectedPoint) => void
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

/** MapLibre paints with literal colors, so the theme tokens are read from the page and re-read when the theme changes. */
function token(name: string): string {
  return getComputedStyle(document.documentElement).getPropertyValue(name).trim() || '#888888'
}

function fillExpression(
  index: ReadonlyMap<string, CountyEntry>,
  tokenFor: (bucket: Bucket | 0) => string,
): ExpressionSpecification {
  const groups = fipsByBucket(index)
  const expression: unknown[] = ['match', ['get', 'GEOID']]
  for (const bucket of BUCKETS) {
    if (groups[bucket as Bucket].length > 0)
      expression.push(groups[bucket as Bucket], token(tokenFor(bucket)))
  }
  expression.push(token(tokenFor(0)))
  // A match with no labels is invalid; with nothing colored the whole map is the no-designation color.
  return (expression.length === 3 ? token(tokenFor(0)) : expression) as ExpressionSpecification
}

function buildStyle(
  counties: CountyGeo,
  states: StateOutlines | null,
  noData: string,
): StyleSpecification {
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
      paint: { 'fill-color': token(noData), 'fill-antialias': false },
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
 * The shortage map: county polygons colored by the current layer, no basemap and no network tiles (the counties are the map). It is a
 * visual aid: everything it shows is also in the table view, which is the keyboard and screen reader route to a county.
 */
export function ShortageMap(props: Props) {
  const { counties, states, index, layer, tokenFor, selected, request, label, describedBy } = props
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
          style: buildStyle(counties, states, latest.current.tokenFor?.(0) ?? bucketToken(0)),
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
        const pointAt = (point: { x: number; y: number }): SelectedPoint | null => {
          const layers = (map?.getStyle().layers ?? [])
            .map((l) => l.id)
            .filter((id) => id.startsWith('points-'))
          if (layers.length === 0) return null
          const hit = map?.queryRenderedFeatures([point.x, point.y], { layers })[0]
          if (!hit) return null
          const key = hit.layer.id.slice('points-'.length)
          const set = latest.current.points?.find((x) => x.layer.key === key)
          const found = set?.points.find((p) => p.id === hit.properties?.id)
          return set && found ? { layerKey: set.layer.key, point: found } : null
        }
        map.on('click', (e) => {
          const marker = pointAt(e.point)
          if (marker) latest.current.onPointSelect?.(marker)
          else latest.current.onSelect(countyAt(e.point))
        })
        map.on('mousemove', (e) => {
          const fips = countyAt(e.point)
          if (map) map.getCanvas().style.cursor = fips || pointAt(e.point) ? 'pointer' : ''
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

  // Re-read the color tokens when the theme is switched.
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
    const stepToken = tokenFor ?? ((b: Bucket | 0) => bucketToken(b, layer))
    map.setPaintProperty('county-fill', 'fill-color', fillExpression(index, stepToken))
    map.setPaintProperty('background', 'background-color', token('--color-bg'))
    map.setPaintProperty('county-line', 'line-color', token('--color-bg'))
    map.setPaintProperty('county-selected-halo', 'line-color', token('--color-bg'))
    map.setPaintProperty('county-selected', 'line-color', token('--color-shortage-selected'))
    if (map.getLayer('state-line'))
      map.setPaintProperty('state-line', 'line-color', token('--color-border-strong'))
  }, [index, layer, tokenFor, ready, themeTick])

  // Marker layers: added when switched on, updated when their points change, removed when switched off.
  const { points, selectedPoint } = props
  useEffect(() => {
    const map = mapRef.current
    if (!map || !ready) return
    const wanted = new Set((points ?? []).map((x) => `points-${x.layer.key}`))
    for (const l of map.getStyle().layers) {
      if (l.id.startsWith('points-') && !wanted.has(l.id)) {
        map.removeLayer(l.id)
        if (map.getSource(l.id)) map.removeSource(l.id)
      }
    }
    for (const set of points ?? []) {
      const id = `points-${set.layer.key}`
      const color = token(set.layer.token)
      const selected = selectedPoint?.layerKey === set.layer.key ? selectedPoint.point.id : ''
      const data = pointFeatures(set.points) as never
      const source = map.getSource(id)
      if (source && 'setData' in source) (source as { setData: (d: never) => void }).setData(data)
      else map.addSource(id, { type: 'geojson', data })
      const paint = {
        'circle-radius': ['case', ['==', ['get', 'id'], selected], set.layer.radius + 3, set.layer.radius],
        'circle-color': set.layer.hollow ? token('--color-bg') : color,
        'circle-stroke-color': color,
        'circle-stroke-width': set.layer.hollow ? 3 : 1.5,
      } as never
      if (map.getLayer(id)) {
        for (const [k, v] of Object.entries(paint as Record<string, unknown>))
          map.setPaintProperty(id, k, v)
      } else {
        map.addLayer({ id, type: 'circle', source: id, paint })
      }
    }
  }, [points, selectedPoint, ready, themeTick])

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
