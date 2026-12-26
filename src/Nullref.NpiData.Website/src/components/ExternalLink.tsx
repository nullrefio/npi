import type { ReactNode } from 'react'

/**
 * A link that opens in a new tab, for pages that are not part of this app (the Swagger page is served by the
 * API). The current page is never replaced. Use this, not a bare anchor, so the attributes cannot be forgotten.
 */
export function ExternalLink({
  href,
  className,
  children,
}: {
  href: string
  className?: string
  children: ReactNode
}) {
  return (
    <a href={href} className={className} target="_blank" rel="noopener noreferrer">
      {children}
      <span className="sr-only"> (opens in a new tab)</span>
    </a>
  )
}
