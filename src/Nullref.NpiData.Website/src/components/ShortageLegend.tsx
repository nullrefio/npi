import { BUCKETS, bucketLabels, bucketToken, scoreMeaning } from '../lib/shortageMap'
import type { Layer } from '../lib/shortageMap'

/** The colour key. Every step is also text, so colour is never the only way to read the map. */
export function ShortageLegend({ layer }: { layer: Layer }) {
  const labels = bucketLabels(layer)
  return (
    <div className="shortage-legend">
      <ul aria-label="Map legend">
        {BUCKETS.map((bucket, i) => (
          <li key={bucket}>
            <span
              className="shortage-swatch"
              style={{ background: `var(${bucketToken(bucket)})` }}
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
          No designation
        </li>
      </ul>
      <p className="muted">{scoreMeaning(layer)}</p>
    </div>
  )
}
