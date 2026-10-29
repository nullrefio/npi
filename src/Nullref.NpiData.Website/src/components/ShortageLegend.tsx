import { BUCKETS, bucketLabels, bucketToken, scoreMeaning } from '../lib/shortageMap'
import type { Layer } from '../lib/shortageMap'
import { metricInfo, metricLabels } from '../lib/marketMetric'

/** The color key. Every step is also text, so color is never the only way to read the map. */
export function ShortageLegend({
  layer,
  cuts = [],
  supplyGroup,
  metric,
  subject,
}: {
  layer: Layer
  /** The supply layer's quintile cut points, which the step labels are made from. */
  cuts?: readonly number[]
  supplyGroup?: string
  /** The market layer's metric, and the specialty or field it is drawn for. */
  metric?: string
  subject?: string
}) {
  const market = layer === 'Market'
  const labels = market ? metricLabels(metric ?? '', cuts) : bucketLabels(layer, cuts)
  const supply = layer === 'Supply'
  return (
    <div className="shortage-legend">
      <ul
        aria-label={
          market
            ? `Map legend: ${metricInfo(metric ?? '').short}${subject ? `, ${subject}` : ''}`
            : supply
              ? `Map legend: ${supplyGroup ?? 'providers'} per 100,000 people`
              : 'Map legend'
        }
      >
        {BUCKETS.map((bucket, i) => (
          <li key={bucket}>
            <span
              className="shortage-swatch"
              style={{ background: `var(${bucketToken(bucket, layer, metric)})` }}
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
          {market ? 'Not shown: too few people or clinicians' : supply ? 'No population figure' : 'No designation'}
        </li>
      </ul>
      <p className="muted">
        {market ? `${metricInfo(metric ?? '').meaning} ` : ''}
        {scoreMeaning(layer)}
      </p>
    </div>
  )
}
