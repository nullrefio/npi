export function StatusBadge({ isActive, date }: { isActive: boolean; date?: string }) {
  return (
    <span className={isActive ? 'badge badge-active' : 'badge badge-inactive'}>
      {isActive ? 'Active' : 'Deactivated'}
      {!isActive && date ? ` ${date}` : ''}
    </span>
  )
}
