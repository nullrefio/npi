import type { MapPoint } from './api'

/** The optional marker layers of the shortage map (plan W8). `layer` is the API route value. */
export interface PointLayerInfo {
  key: 'hrsa340b' | 'vafacilities'
  label: string
  /** The CSS variable that colors the marker. */
  token: string
  /** Markers differ in size and outline as well as hue, so color is never the only cue. */
  radius: number
  hollow: boolean
  note: string
}

export const POINT_LAYERS: readonly PointLayerInfo[] = [
  {
    key: 'hrsa340b',
    label: '340B covered entities',
    token: '--color-point-340b',
    radius: 4,
    hollow: false,
    note: 'Placed at the center of the entity’s ZIP code, so a marker is approximate.',
  },
  {
    key: 'vafacilities',
    label: 'VA facilities',
    token: '--color-point-va',
    radius: 7,
    hollow: true,
    note: 'Placed at the coordinates the VA publishes.',
  },
]

export interface PointSet {
  layer: PointLayerInfo
  points: readonly MapPoint[]
}

/** What a selected marker is: its layer and the point itself. */
export interface SelectedPoint {
  layerKey: PointLayerInfo['key']
  point: MapPoint
}

/** Where a marker's name leads: a hospital page when the 340B entity lists a CCN, the VA page for a VA facility, else nowhere. */
export function pointPath(sel: SelectedPoint): string | null {
  if (sel.layerKey === 'vafacilities') return `/va-facility/${encodeURIComponent(sel.point.id)}`
  return sel.point.ccn ? `/facility/${encodeURIComponent(sel.point.ccn)}` : null
}

/** The marker layers a link asks for (`?points=hrsa340b,vafacilities`); anything else is ignored. */
export function parsePointKeys(value: string | null): PointLayerInfo['key'][] {
  if (!value) return []
  const wanted = value.toLowerCase().split(',')
  return POINT_LAYERS.filter((l) => wanted.includes(l.key)).map((l) => l.key)
}

export const serializePointKeys = (keys: readonly string[]): string => keys.join(',')

/** A GeoJSON point collection for one marker layer. */
export function pointFeatures(points: readonly MapPoint[]) {
  return {
    type: 'FeatureCollection' as const,
    features: points.map((p) => ({
      type: 'Feature' as const,
      properties: { id: p.id },
      geometry: { type: 'Point' as const, coordinates: [p.longitude, p.latitude] },
    })),
  }
}
