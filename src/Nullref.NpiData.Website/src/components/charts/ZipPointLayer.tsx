import { useEffect, useRef, useState } from 'react'
import type { Map as MapLibreMap, StyleSpecification } from 'maplibre-gl'
import type { StateOutlines } from '../../lib/countyGeo'
import { zipPointBounds, zipPointFeatures } from '../../lib/zipPoints'
import type { ZipPoint } from '../../lib/zipPoints'
import { formatFull } from '../../lib/chartScale'
import { ChartTooltip } from './ChartTooltip'
import { useChartTooltip } from './useChartTooltip'

interface Props {
  points: readonly ZipPoint[]
  /** State outlines for orientation; the map has no basemap and loads no tiles. */
  states: StateOutlines | null
  label: string
  /** Called when WebGL or the map library is unavailable; the page falls back to the chart's Table view. */
  onUnavailable?: () => void
}

const token = (name: string) => getComputedStyle(document.documentElement).getPropertyValue(name).trim() || '#888888'
const reducedMotion = () => typeof window.matchMedia === 'function' && window.matchMedia('(prefers-reduced-motion: reduce)').matches

/**
 * A ZIP point map: circles sized by count (area proportional to the square root), clustered at low zoom so a dense metro stays legible.
 * Colors are read from the theme tokens and re-read when the theme changes. Everything on it is also in the chart frame's Table view.
 */
export function ZipPointLayer({ points, states, label, onUnavailable }: Props) {
  const container = useRef<HTMLDivElement>(null)
  const wrap = useRef<HTMLDivElement>(null)
  const mapRef = useRef<MapLibreMap | null>(null)
  const [ready, setReady] = useState(false)
  const [themeTick, setThemeTick] = useState(0)
  const latest = useRef({ points, onUnavailable })
  const { tip, show, hide } = useChartTooltip()
  useEffect(() => {
    latest.current = { points, onUnavailable }
  })

  useEffect(() => {
    let disposed = false
    let map: MapLibreMap | null = null
    let resizer: ResizeObserver | null = null
    void (async () => {
      try {
        const [maplibre] = await Promise.all([import('maplibre-gl'), import('maplibre-gl/dist/maplibre-gl.css')])
        if (disposed || !container.current) return
        const style: StyleSpecification = {
          version: 8,
          sources: {
            zips: {
              type: 'geojson',
              data: zipPointFeatures(latest.current.points) as never,
              cluster: true,
              clusterRadius: 28,
              clusterMaxZoom: 7,
              clusterProperties: { total: ['+', ['get', 'count']] },
            },
            ...(states ? { states: { type: 'geojson' as const, data: states as never } } : {}),
          },
          layers: [
            { id: 'background', type: 'background', paint: { 'background-color': token('--color-bg') } },
            ...(states ? [{ id: 'state-line', type: 'line' as const, source: 'states', paint: { 'line-color': token('--color-border-strong'), 'line-width': 1 } }] : []),
            {
              id: 'zip-points',
              type: 'circle',
              source: 'zips',
              paint: {
                'circle-color': token('--color-primary'),
                'circle-opacity': 0.75,
                'circle-stroke-color': token('--color-surface'),
                'circle-stroke-width': 1.5,
                'circle-radius': ['interpolate', ['linear'], ['sqrt', ['coalesce', ['get', 'total'], ['get', 'count']]], 1, 4, 10, 8, 100, 20, 400, 32],
              },
            },
          ],
        }
        map = new maplibre.Map({
          container: container.current,
          style,
          renderWorldCopies: false,
          dragRotate: false,
          pitchWithRotate: false,
          touchPitch: false,
          attributionControl: false,
          fadeDuration: 0,
          bounds: zipPointBounds(latest.current.points),
          fitBoundsOptions: { padding: 24, maxZoom: 9 },
        })
        map.touchZoomRotate.disableRotation()
        map.addControl(new maplibre.NavigationControl({ showCompass: false }), 'top-right')
        mapRef.current = map
        const describe = (e: { point: { x: number; y: number } }) => {
          const f = map?.queryRenderedFeatures([e.point.x, e.point.y], { layers: ['zip-points'] })[0]
          if (!f) return null
          const p = f.properties as { label?: string; count?: number; total?: number; point_count?: number }
          return p.point_count ? `${formatFull(p.total ?? 0)} in ${formatFull(p.point_count)} ZIP codes (zoom in for detail)` : `${p.label}: ${formatFull(p.count ?? 0)}`
        }
        const place = (e: { point: { x: number; y: number } }) => {
          const text = describe(e)
          if (!text || !container.current) return hide()
          const box = container.current.getBoundingClientRect()
          show(text, { getBoundingClientRect: () => ({ left: box.left + e.point.x, top: box.top + e.point.y, width: 0, height: 0 }) } as unknown as Element, wrap.current)
        }
        map.on('mousemove', place)
        map.on('click', place)
        map.on('mouseout', hide)
        map.on('error', () => {
          if (!map?.loaded() && !map?.isStyleLoaded()) latest.current.onUnavailable?.()
        })
        map.on('load', () => !disposed && setReady(true))
        resizer = new ResizeObserver(() => map?.resize())
        resizer.observe(container.current)
      } catch {
        if (!disposed) latest.current.onUnavailable?.()
      }
    })()
    return () => {
      disposed = true
      mapRef.current = null
      resizer?.disconnect()
      map?.remove()
    }
    // The map is created once; later changes go through the effects below.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  useEffect(() => {
    const observer = new MutationObserver(() => setThemeTick((n) => n + 1))
    observer.observe(document.documentElement, { attributes: true, attributeFilter: ['data-theme'] })
    return () => observer.disconnect()
  }, [])

  useEffect(() => {
    const map = mapRef.current
    if (!map || !ready) return
    map.setPaintProperty('background', 'background-color', token('--color-bg'))
    map.setPaintProperty('zip-points', 'circle-color', token('--color-primary'))
    map.setPaintProperty('zip-points', 'circle-stroke-color', token('--color-surface'))
    if (map.getLayer('state-line')) map.setPaintProperty('state-line', 'line-color', token('--color-border-strong'))
  }, [ready, themeTick])

  useEffect(() => {
    const map = mapRef.current
    if (!map || !ready) return
    const source = map.getSource('zips')
    if (source && 'setData' in source) (source as { setData: (d: never) => void }).setData(zipPointFeatures(points) as never)
    map.fitBounds(zipPointBounds(points), { padding: 24, maxZoom: 9, animate: !reducedMotion() })
  }, [points, ready])

  return (
    <div className="chart-wrap" ref={wrap}>
      <div ref={container} className="zip-point-map" role="group" aria-label={label} />
      <ChartTooltip tip={tip} />
    </div>
  )
}
