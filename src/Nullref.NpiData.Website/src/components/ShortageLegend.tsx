import { BUCKETS, bucketLabels, bucketToken, scoreMeaning } from '../lib/shortageMap'
import type { Layer } from '../lib/shortageMap'

/** The color key. Every step is also text, so color is never the only way to read the map. */
export function ShortageLegend({
  layer,
  cuts = [],
  supplyGroup,
}: {
  layer: Layer
  /** The supply layer's quintile cut points, which the step labels are made from. */
  cuts?: readonly number[]
  supplyGroup?: string
}) {
  const labels = bucketLabels(layer, cuts)
  const supply = layer === 'Supply'
  return (
    <div className="shortage-legend">
      <ul aria-label={supply ? `Map legend: ${supplyGroup ?? 'providers'} per 100,000 people` : 'Map legend'}>
        {BUCKETS.map((bucket, i) => (
          <li key={bucket}>
            <span
              className="shortage-swatch"
              style={{ background: `var(${bucketToken(bucket, layer)})` }}
              aria-hidden="true"
            />
            {labels[i]}
          </li>
        ))}
        <li>
          <span
            className="shortage-swatch"
            style={{ background: `var(${bucketToken(0)})` }}
            aria-hidden="true"
          />
          {supply ? 'No population figure' : 'No designation'}
        </li>
      </ul>
      <p className="muted">{scoreMeaning(layer)}</p>
    </div>
  )
}
