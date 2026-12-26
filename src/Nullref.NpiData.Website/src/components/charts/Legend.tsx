import { slotClass } from '../../lib/chartScale'

/** Series legend: a swatch plus the name in ink. `primary` colors the swatch with the primary token (single-series charts show no legend). */
export function Legend({ names, formatName }: { names: readonly string[]; formatName?: (name: string, index: number) => string }) {
  return (
    <ul className="chart-legend" aria-label="Legend">
      {names.map((n, i) => (
        <li key={n}>
          <span className={`chart-swatch chart-swatch-${slotClass(i)}`} aria-hidden="true" />
          {formatName ? formatName(n, i) : n}
        </li>
      ))}
    </ul>
  )
}
