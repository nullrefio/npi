import { formatDate, realDate } from '../lib/format'
import { useSourceRun } from '../lib/queries'

interface Props {
  /** The import source whose last load dates this section, e.g. `CmsClinicians`. */
  kind: string
  /** What the section's data is called, e.g. "CMS Doctors and Clinicians". */
  label: string
}

/**
 * "Source: CMS Doctors and Clinicians, as of Sep 1, 2026". The date is the source's own as-of date when the importer was given one,
 * otherwise the day the file was loaded. While loading, or when the source has never loaded, the line names the source and shows no date
 * (never a guess).
 */
export function SourceNote({ kind, label }: Props) {
  const run = useSourceRun(kind)
  const date = formatDate(
    realDate(run.data?.sourceAsOfDate) ?? realDate(run.data?.finishedTimestamp) ?? realDate(run.data?.startedTimestamp),
  )
  const year = run.data?.sourceDataYear
  const url = run.data?.sourceUrl
  return (
    <p className="source-note muted">
      Source:{' '}
      {url ? (
        <a href={url} target="_blank" rel="noreferrer">
          {label}
        </a>
      ) : (
        label
      )}
      {year ? `, ${year} data` : ''}
      {date ? `, as of ${date}` : ''}.
    </p>
  )
}
