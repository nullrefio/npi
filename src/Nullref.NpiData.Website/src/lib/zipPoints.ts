import { CONUS_BOUNDS } from './countyGeo'
import type { Bounds } from './countyGeo'

export interface ZipPoint {
  /** The ZIP code, used as the point id. */
  id: string
  latitude: number
  longitude: number
  /** Clinicians or facilities at this ZIP; sizes the circle. */
  count: number
  /** Shown in the tooltip, e.g. "75201 Dallas, TX". */
  label: string
}

/** GeoJSON for the circles. Points without a positive count or a finite position are dropped. */
export function zipPointFeatures(points: readonly ZipPoint[]) {
  return {
    type: 'FeatureCollection' as const,
    features: points
      .filter((p) => p.count > 0 && Number.isFinite(p.latitude) && Number.isFinite(p.longitude))
      .map((p) => ({
        type: 'Feature' as const,
        properties: { id: p.id, count: p.count, label: p.label },
        geometry: { type: 'Point' as const, coordinates: [p.longitude, p.latitude] },
      })),
  }
}

/** Bounds around the points, or the lower 48 when there are none. */
export function zipPointBounds(points: readonly ZipPoint[]): Bounds {
  const ok = points.filter((p) => p.count > 0 && Number.isFinite(p.latitude) && Number.isFinite(p.longitude))
  if (ok.length === 0) return CONUS_BOUNDS
  const lngs = ok.map((p) => p.longitude)
  const lats = ok.map((p) => p.latitude)
  return [
    [Math.min(...lngs), Math.min(...lats)],
    [Math.max(...lngs), Math.max(...lats)],
  ]
}
