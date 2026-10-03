export function StatusBadge({
  isActive,
  date,
  isExcluded = false,
}: {
  isActive: boolean
  date?: string
  /** An HHS-OIG exclusion is in effect (exact NPI match). Shown next to, never instead of, the registry status. */
  isExcluded?: boolean
}) {
  return (
    <>
      <span className={isActive ? 'badge badge-active' : 'badge badge-inactive'}>
        {isActive ? 'Active' : 'Deactivated'}
        {!isActive && date ? ` ${date}` : ''}
      </span>
      {isExcluded ? <span className="badge badge-excluded">Excluded</span> : null}
    </>
  )
}
