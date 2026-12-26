import { useCallback, useMemo, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { PriceBrowse } from '../components/PriceBrowse'
import { ShortageMap } from '../components/ShortageMap'
import type { ViewRequest } from '../components/ShortageMap'
import { SkeletonRows } from '../components/Skeleton'
import { SourceNote } from '../components/SourceNote'
import { ApiError } from '../lib/api'
import { CONUS_BOUNDS } from '../lib/countyGeo'
import {
  DEFAULT_SETTING,
  SETTINGS,
  formatChange,
  formatDollars,
  localityKey,
  localityRows,
  parseCode,
  parseSetting,
  priceBuckets,
  priceIndex,
  priceLabels,
  pricePath,
  priceToken,
  summarize,
} from '../lib/priceMap'
import { useCountyGeo, useFeeSchedule, useFeeScheduleCounties, useStateOutlines } from '../lib/queries'
import { useDocumentMeta } from '../lib/useDocumentMeta'
import { supportsWebGL } from '../lib/webgl'

/** `/price/:hcpcsCode`: what Medicare's Physician Fee Schedule allows for one code in every payment locality, as a county map and a table. */
export default function PricePage() {
  const { hcpcsCode = '' } = useParams<{ hcpcsCode?: string }>()
  const code = parseCode(hcpcsCode)
  const [params, setParams] = useSearchParams()
  const navigate = useNavigate()
  const setting = parseSetting(params.get('setting'))
  const yearParam = Number(params.get('year'))
  const year = Number.isInteger(yearParam) && yearParam > 2000 ? yearParam : null

  const schedule = useFeeSchedule(code ?? '', year)
  const counties = useFeeScheduleCounties(code ?? '', year, !!schedule.data)
  const geo = useCountyGeo()
  const outlines = useStateOutlines()

  const [typed, setTyped] = useState(code ?? '')
  const [typedBad, setTypedBad] = useState(false)
  const [selected, setSelected] = useState<string | null>(null)
  const [hover, setHover] = useState<string | null>(null)
  const [mapBroken, setMapBroken] = useState(false)
  const showMap = useMemo(() => typeof document === 'undefined' || supportsWebGL(), [])
  const [request, setRequest] = useState<ViewRequest | null>(null)
  const requestId = useRef(0)

  const rows = useMemo(() => localityRows(schedule.data, setting), [schedule.data, setting])
  const summary = useMemo(() => summarize(rows), [rows])
  const { index, cuts } = useMemo(
    () => priceIndex(counties.data?.items ?? [], setting),
    [counties.data, setting],
  )
  const labels = priceLabels(cuts)
  const localityOfCounty = useMemo(() => {
    const out = new Map<string, string>()
    for (const c of counties.data?.items ?? [])
      out.set(c.countyFips ?? '', localityKey(c.carrierNumber ?? '', c.localityCode ?? ''))
    return out
  }, [counties.data])
  const nameOf = useCallback(
    (fips: string) => {
      const c = geo.data?.features.find((f) => f.properties.GEOID === fips)?.properties
      return c ? `${c.NAME}, ${c.STUSPS}` : `County ${fips}`
    },
    [geo.data],
  )
  const selectedKey = selected ? (localityOfCounty.get(selected) ?? null) : null
  const selectedRow = rows.find((r) => r.key === selectedKey)
  const hoverEntry = hover ? index.get(hover) : undefined

  const notPriced = schedule.error instanceof ApiError && schedule.error.status === 404
  const settingInfo = SETTINGS.find((s) => s.value === setting) ?? SETTINGS[0]

  useDocumentMeta(
    code
      ? `Medicare price for ${code} by area | NPI Data`
      : 'Medicare fee schedule price by area | NPI Data',
    code
      ? `What Medicare's Physician Fee Schedule allows for ${code} in every payment locality and county, in an office or a facility, next to the previous year.`
      : 'Look up what Medicare allows for a procedure or service code in every payment locality and county.',
  )

  const submit = (e: FormEvent) => {
    e.preventDefault()
    const next = parseCode(typed)
    setTypedBad(!next)
    if (next) navigate(pricePath(next))
  }

  /** Back to the page with no code: clears the typed code, the selected county and the setting and year in the address. */
  const startOver = () => {
    setTyped('')
    setTypedBad(false)
    setSelected(null)
    setHover(null)
    navigate('/price')
  }

  const update = (changes: Record<string, string | null>) => {
    const next = new URLSearchParams(params)
    for (const [k, v] of Object.entries(changes)) {
      if (v === null) next.delete(k)
      else next.set(k, v)
    }
    setParams(next, { replace: true })
  }

  const reset = () => {
    requestId.current += 1
    setRequest({ id: requestId.current, bounds: CONUS_BOUNDS })
  }

  const data = schedule.data
  const mapShown = showMap && !mapBroken && !!geo.data && !!counties.data

  return (
    <div className="shortage-page price-page">
      <h1>{code ? `Medicare price for ${code}` : 'Medicare prices by area'}</h1>
      <p className="section-lead">
        What Medicare&rsquo;s Physician Fee Schedule allows for a service, in each payment
        locality. It is Medicare&rsquo;s allowed amount: not what a provider charges and not what a
        patient owes, which depends on coverage, the deductible and the provider&rsquo;s contract.
      </p>

      <form className="price-form" onSubmit={submit} role="search">
        <div className="field">
          <label htmlFor="price-code">Procedure or service code</label>
          <input
            id="price-code"
            value={typed}
            maxLength={5}
            autoComplete="off"
            spellCheck={false}
            aria-invalid={typedBad}
            aria-describedby={typedBad ? 'price-code-error' : undefined}
            onChange={(e) => setTyped(e.target.value.toUpperCase())}
          />
        </div>
        <button type="submit" className="btn btn-small">
          Show price
        </button>
        {(code || typed) && (
          <button type="button" className="btn btn-quiet btn-small" onClick={startOver}>
            Start over
          </button>
        )}
        {typedBad && (
          <p id="price-code-error" role="alert" className="field-error">
            A code is five letters or digits, such as 99213.
          </p>
        )}
      </form>

      {!code && <PriceBrowse />}

      {code && schedule.isPending && <SkeletonRows rows={4} />}

      {code && notPriced && (
        <div className="card" role="status">
          <p>
            Medicare&rsquo;s Physician Fee Schedule does not set an amount for {code}
            {year ? ` in ${year}` : ''}. Some codes are paid another way or not at all, and a code
            can be new or retired.
          </p>
          <p>
            <Link to={`/search?performsHcpcsFilter=${encodeURIComponent(code)}`}>
              Find providers who bill {code} often
            </Link>
          </p>
        </div>
      )}

      {code && schedule.error && !notPriced && (
        <div className="card" role="alert">
          <p>{schedule.error.message || 'Could not load the fee schedule.'}</p>
          <button type="button" className="btn btn-small" onClick={() => void schedule.refetch()}>
            Try again
          </button>
        </div>
      )}

      {data && (
        <>
          {data.description && <p className="price-description">{data.description}</p>}
          <div className="shortage-controls">
            <fieldset>
              <legend>Where the service is done</legend>
              {SETTINGS.map((s) => (
                <label key={s.value} className="check">
                  <input
                    type="radio"
                    name="setting"
                    checked={setting === s.value}
                    onChange={() => update({ setting: s.value === DEFAULT_SETTING ? null : s.value })}
                  />
                  {s.label}
                </label>
              ))}
            </fieldset>
            {(data.years?.length ?? 0) > 1 && (
              <div className="field">
                <label htmlFor="price-year">Year</label>
                <select
                  id="price-year"
                  value={data.year}
                  onChange={(e) => update({ year: e.target.value })}
                >
                  {data.years?.map((y) => (
                    <option key={y} value={y}>
                      {y}
                    </option>
                  ))}
                </select>
              </div>
            )}
            {showMap && !mapBroken && (
              <div className="shortage-toggles">
                <button type="button" className="btn btn-quiet btn-small" onClick={reset}>
                  Reset view
                </button>
              </div>
            )}
          </div>

          <p role="status" aria-live="polite" className="shortage-status">
            {summary.priced === 0
              ? `Medicare does not pay ${code} ${settingInfo.short}.`
              : `${data.year}: ${summary.priced.toLocaleString()} payment localities. Lowest ${formatDollars(summary.low)}, median ${formatDollars(summary.median)}, highest ${formatDollars(summary.high)} ${settingInfo.short}.`}
          </p>
          {mapBroken && (
            <p className="muted">
              The map could not start in this browser (it needs WebGL). The table has the same
              amounts.
            </p>
          )}

          {summary.priced > 0 && (
            <div className="shortage-main">
              {counties.isPending && !counties.error && <SkeletonRows rows={2} />}
              {counties.error && (
                <p className="muted" role="alert">
                  The county map could not be loaded. The table below has the same amounts.
                </p>
              )}
              {mapShown && geo.data && (
                <>
                  <ShortageMap
                    counties={geo.data}
                    states={outlines.data ?? null}
                    index={index}
                    tokenFor={priceToken}
                    selected={selected}
                    initialView={null}
                    request={request}
                    onSelect={setSelected}
                    onHover={setHover}
                    onViewChange={() => undefined}
                    onUnavailable={() => setMapBroken(true)}
                    label={`Map of United States counties by what Medicare allows for ${code} ${settingInfo.short}`}
                    describedBy="price-map-help"
                  />
                  <p className="shortage-hover muted" aria-hidden="true">
                    {hover
                      ? `${nameOf(hover)}: ${hoverEntry?.score != null ? formatDollars(hoverEntry.score) : 'no amount'}`
                      : 'Point at a county to read it.'}
                  </p>
                  <p id="price-map-help" className="muted">
                    Use the arrow keys to pan and plus and minus to zoom once the map has focus.
                    The table lists every locality without the map.
                  </p>
                </>
              )}
              {counties.data && (
                <div className="shortage-legend">
                  <ul aria-label="Map legend: Medicare allowed amount">
                    {priceBuckets.map((bucket, i) => (
                      <li key={bucket}>
                        <span
                          className="shortage-swatch"
                          style={{ background: `var(${priceToken(bucket)})` }}
                          aria-hidden="true"
                        />
                        {labels[i]}
                      </li>
                    ))}
                    <li>
                      <span
                        className="shortage-swatch"
                        style={{ background: `var(${priceToken(0)})` }}
                        aria-hidden="true"
                      />
                      No amount
                    </li>
                  </ul>
                </div>
              )}
              {selected && (
                <p className="price-selected" role="status">
                  {nameOf(selected)}
                  {selectedRow
                    ? `: ${selectedRow.name}${selectedRow.state ? `, ${selectedRow.state}` : ''} locality, ${formatDollars(selectedRow.amount)}.`
                    : ': no Medicare locality is known for this county.'}{' '}
                  <button type="button" className="btn btn-quiet btn-small" onClick={() => setSelected(null)}>
                    Clear
                  </button>
                </p>
              )}
            </div>
          )}

          <div className="shortage-table price-table">
            <div className="table-scroll">
              <table>
                <caption className="sr-only">
                  Medicare allowed amount for {code} by payment locality, {data.year}
                  {data.previousYear ? `, with ${data.previousYear}` : ''}
                </caption>
                <thead>
                  <tr>
                    <th scope="col">Locality</th>
                    <th scope="col">State</th>
                    <th scope="col">Counties</th>
                    <th scope="col">{data.year}</th>
                    {data.previousYear && <th scope="col">{data.previousYear}</th>}
                    {data.previousYear && <th scope="col">Change</th>}
                  </tr>
                </thead>
                <tbody>
                  {rows.map((r) => (
                    <tr key={r.key} aria-current={r.key === selectedKey ? 'true' : undefined}>
                      <th scope="row">{r.name}</th>
                      <td>{r.state}</td>
                      <td>{r.counties}</td>
                      <td>{formatDollars(r.amount)}</td>
                      {data.previousYear && <td>{formatDollars(r.previous)}</td>}
                      {data.previousYear && <td>{formatChange(r.change)}</td>}
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>

          <section aria-labelledby="price-notes">
            <h2 id="price-notes">About these amounts</h2>
            <ul className="plain-list">
              <li>
                Each amount is computed from CMS&rsquo;s relative values for the code, the
                locality&rsquo;s cost factors and the conversion factor for the year, rounded to
                the cent. The amount is for the whole service. Where a service has separate
                professional and technical parts, those are not shown.
              </li>
              <li>
                A county takes the amount of the payment locality CMS lists it in. A few counties
                the CMS list names in ways we could not match are left uncolored rather than
                guessed.
              </li>
              <li>
                Medicare&rsquo;s amount is a benchmark. Commercial insurers, Medicaid and
                self-pay prices are different, and nothing here says what you will pay.
              </li>
              <li>
                Descriptions of procedure codes (CPT) belong to the American Medical Association
                and are not shown; the line above the controls, when there is one, is how
                CMS describes the code in its Medicare service files.{' '}
                <Link to="/about#sources">See every source.</Link>
              </li>
            </ul>
            <SourceNote kind="CmsPhysicianFeeSchedule" label="CMS Medicare Physician Fee Schedule" />
          </section>
        </>
      )}
    </div>
  )
}
